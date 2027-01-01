using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SnapCopy;

internal static class EventTests
{
    internal static async Task RunAsync()
    {
        Check(TransferApi.ValidCount(0) && TransferApi.ValidCount(9007199254740991),
            "Allow zero and the largest safe integer for file sizes and event revisions");
        foreach (var value in new[] { -1, 0.5, 9007199254740992, double.NaN, double.PositiveInfinity })
        {
            Check(!TransferApi.ValidCount(value), $"Reject invalid file size or event revision {value}");
        }

        foreach (var scope in new[] { EventScope.Receive, EventScope.Receipt })
        {
            await CheckFramesAsync(scope);
            CheckReconnect(scope);
            await CheckNotificationsAsync(scope);
        }

        await CheckCancellationAsync();
    }

    private static async Task CheckFramesAsync(EventScope scope)
    {
        var subscription = new EventSubscription("view", scope);
        var change = scope == EventScope.Receive ? "receive.changed" : "receipt.changed";
        var other = scope == EventScope.Receive ? "receipt.changed" : "receive.changed";
        string Frame(string type, double rev, string epoch = "first", string sub = "view", int v = 1) =>
            JsonSerializer.Serialize(new { v, type, sub, rev, epoch });
        Task Reject(string frame, string description) => RejectsAsync<InvalidDataException>(
            () => Task.FromResult(subscription.ReadFrame(frame)), $"{scope}: {description}");

        await Reject(Frame(change, 1), "Reject changes before the snapshot");
        await Reject(Frame("subscribed", 1, sub: "other"), "Reject another subscription");
        await Reject(Frame("subscribed", 1, v: 2), "Reject an unsupported protocol");
        await Reject(Frame("subscribed", 1, ""), "Require an epoch");
        Check(subscription.ReadFrame(Frame("subscribed", 4)) == TransferEvent.Snapshot, $"{scope}: Reconcile on subscription");
        await Reject(Frame("subscribed", 5), "Reject a second snapshot");
        await Reject(Frame(other, 5), "Reject changes for another scope");
        await Reject(Frame(change, 5, "next"), "Require the active epoch");
        await Reject(Frame(change, 5.5), "Reject fractional revisions");
        Check(subscription.ReadFrame(Frame(change, 4)) == null && subscription.ReadFrame(Frame(change, 2)) == null,
            $"{scope}: Ignore duplicate and stale revisions");
        Check(subscription.ReadFrame(Frame(change, 9)) == TransferEvent.Changed, $"{scope}: Reconcile revision gaps");
        Check(subscription.ReadFrame(Frame("scope.ended", 8)) == null, $"{scope}: Ignore a stale terminal event");
        Check(subscription.ReadFrame(Frame("scope.ended", 9)) == TransferEvent.Ended, $"{scope}: End at the current revision");

        var reconnect = new EventSubscription("view", scope);
        Check(reconnect.ReadFrame(Frame("subscribed", 0, "next")) == TransferEvent.Snapshot,
            $"{scope}: Treat a new epoch as an independent snapshot");
        Check(reconnect.ReadFrame("""{"v":1,"type":"error","sub":"view","code":"DENIED"}""") == TransferEvent.Offline,
            $"{scope}: Recheck status after a denied ticket");
        var expired = new EventTicket("expired", DateTimeOffset.UtcNow.AddMinutes(-1), scope);
        Check(await TransferSocket.ListenAsync(expired, _ => throw new Exception(), default) == TransferEvent.Offline,
            $"{scope}: Reject an expired ticket before opening a socket");
    }

    private static void CheckReconnect(EventScope scope)
    {
        int issues = 0;
        var delays = new List<double>();
        var tickets = new List<string>();
        var notifications = new List<TransferEvent>();
        Task<EventTicket> Issue(CancellationToken token) => ++issues == 1
            ? Task.FromException<EventTicket>(new UploadError(404))
            : Task.FromResult(Ticket(scope, issues));

        var watcher = new TransferEvents((ticket, notify, token) =>
        {
            tickets.Add(ticket.Value);
            if (tickets.Count < 7) return Task.FromResult(TransferEvent.Offline);
            notify(TransferEvent.Snapshot);
            return Task.FromResult(TransferEvent.Ended);
        }, (delay, token) =>
        {
            delays.Add(delay.TotalSeconds);
            return Task.CompletedTask;
        });

        watcher.Start(Issue, notifications.Add);
        Check(delays.SequenceEqual(new double[] { 1, 2, 4, 8, 16, 30, 30 }),
            $"{scope}: Continue retrying through a long outage with a capped delay");
        Check(issues == 8 && tickets.Distinct().Count() == 7, $"{scope}: Request a fresh ticket on each connection");
        Check(!watcher.Offline && notifications.SequenceEqual(new[] { TransferEvent.Offline, TransferEvent.Snapshot, TransferEvent.Ended }),
            $"{scope}: Report the outage once and recover without closing on a ticket error");
        watcher.Start(_ => Task.FromException<EventTicket>(new UploadError(410)), notifications.Add);
        Check(notifications.Count == 4 && notifications.Last() == TransferEvent.Ended,
            $"{scope}: Release the watcher on termination and stop retrying expired grants");
    }

    private static async Task CheckNotificationsAsync(EventScope scope)
    {
        var connections = new List<(Action<TransferEvent> Notify, CancellationToken Token)>();
        var changes = new List<TaskCompletionSource>();
        var active = new TaskCompletionSource<TransferEvent>();
        var delivered = new TaskCompletionSource();
        var notifications = new List<TransferEvent>();
        var watcher = new TransferEvents((ticket, notify, token) =>
        {
            connections.Add((notify, token));
            notify(TransferEvent.Snapshot);
            notify(TransferEvent.Changed);
            notify(TransferEvent.Changed);
            return connections.Count == 1 ? Task.FromResult(TransferEvent.Offline) : active.Task;
        }, (delay, token) =>
        {
            if (delay != TimeSpan.FromMilliseconds(200)) return Task.CompletedTask;
            var gate = new TaskCompletionSource();
            changes.Add(gate);
            return gate.Task;
        });
        Task<EventTicket> Issue(CancellationToken _) => Task.FromResult(Ticket(scope, connections.Count));

        watcher.Start(Issue, change =>
        {
            notifications.Add(change);
            if (change == TransferEvent.Changed) delivered.TrySetResult();
        });
        watcher.Start(Issue, notifications.Add);
        Check(connections.Count == 2 && connections[0].Token.IsCancellationRequested && !connections[1].Token.IsCancellationRequested,
            $"{scope}: Keep only one active connection per view");
        Check(changes.Count == 2 && !watcher.Offline, $"{scope}: Coalesce changes independently on each connection");

        connections[0].Notify(TransferEvent.Snapshot);
        changes[0].SetResult();
        changes[1].SetResult();
        await delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(notifications.SequenceEqual(new[] { TransferEvent.Snapshot, TransferEvent.Offline, TransferEvent.Snapshot, TransferEvent.Changed }),
            $"{scope}: Drop queued callbacks and delayed changes from the previous connection");

        connections[1].Notify(TransferEvent.Changed);
        watcher.Stop();
        changes[2].SetResult();
        active.SetResult(TransferEvent.Ended);
        Check(connections[1].Token.IsCancellationRequested && notifications.Count == 4,
            $"{scope}: Ignore changes and terminal events after the view stops");
    }

    private static async Task CheckCancellationAsync()
    {
        int connections = 0;
        var late = new TaskCompletionSource<EventTicket>();
        var retry = new TaskCompletionSource();
        CancellationToken waiting = default;
        var watcher = new TransferEvents((ticket, notify, token) =>
        {
            connections++;
            return Task.FromResult(TransferEvent.Offline);
        }, (delay, token) =>
        {
            waiting = token;
            return retry.Task;
        });

        var notifications = new List<TransferEvent>();
        watcher.Start(_ => late.Task, notifications.Add);
        watcher.Stop();
        watcher.Start(_ => Task.FromResult(Ticket(EventScope.Receipt, 1)), notifications.Add);
        late.SetResult(Ticket(EventScope.Receive, 2));
        Check(watcher.Offline && connections == 1 && notifications.SequenceEqual(new[] { TransferEvent.Offline }),
            "Do not connect with a ticket returned after a view switch");
        watcher.Stop();
        retry.SetResult();
        Check(waiting.IsCancellationRequested && connections == 1 && !watcher.Offline, "Cancel a pending retry on stop");
        await RejectsAsync<OperationCanceledException>(() => TransferSocket.ListenAsync(Ticket(EventScope.Receive, 3),
            notifications.Add, new CancellationToken(true)), "Honor cancellation before opening the socket");
    }

    private static EventTicket Ticket(EventScope scope, int id) =>
        new EventTicket(id.ToString(), DateTimeOffset.UtcNow.AddMinutes(1), scope);
}
