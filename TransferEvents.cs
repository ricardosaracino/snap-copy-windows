using System;
using System.Threading;
using System.Threading.Tasks;

namespace SnapCopy {
    internal enum EventScope {
        Receive, Receipt
    }

    internal readonly struct EventTicket {

        internal string Value { get; }
        internal DateTimeOffset Deadline { get; }
        internal EventScope Scope { get; }

        internal EventTicket(string value, DateTimeOffset deadline, EventScope scope) {

            Value = value;
            Deadline = deadline;
            Scope = scope;
        }
    }

    internal enum TransferEvent {
        Snapshot, Changed, Ended, Offline
    }

    // Start, stop and deliver changes on the owning view's context.
    internal sealed class TransferEvents {

        internal delegate Task<TransferEvent> Listen(EventTicket ticket, Action<TransferEvent> notify,
            CancellationToken cancellation);

        private static readonly TimeSpan ChangeWindow = TimeSpan.FromMilliseconds(200);
        private const int MaxRetrySeconds = 30;
        private readonly Listen _listen;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private CancellationTokenSource _watch;
        internal bool Offline { get; private set; }

        internal TransferEvents() : this(TransferSocket.ListenAsync, Task.Delay) {
        }

        internal TransferEvents(Listen listen, Func<TimeSpan, CancellationToken, Task> delay) {

            _listen = listen;
            _delay = delay;
        }

        internal void Start(Func<CancellationToken, Task<EventTicket>> issue, Action<TransferEvent> refresh) {

            if (_watch != null) {
                return;
            }

            _watch = new CancellationTokenSource();
            _ = WatchAsync(issue, refresh, _watch.Token);
        }

        internal void Stop() {

            var watch = _watch;
            _watch = null;
            Offline = false;
            watch?.Cancel();
            watch?.Dispose();
        }

        private async Task WatchAsync(Func<CancellationToken, Task<EventTicket>> issue,
            Action<TransferEvent> refresh, CancellationToken cancellation) {

            var retrySeconds = 1;

            while (!cancellation.IsCancellationRequested) {
                TransferEvent outcome;

                try {

                    var ticket = await issue(cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    var opened = DateTimeOffset.UtcNow;
                    outcome = await ListenOnceAsync(ticket, refresh, cancellation);

                    if (DateTimeOffset.UtcNow - opened >= TimeSpan.FromSeconds(MaxRetrySeconds)) {
                        retrySeconds = 1;
                    }

                } catch (Exception error) {

                    // A rejected ticket alone cannot close a working HTTP invitation.
                    outcome = error is UploadError api && api.Status == 410 ? TransferEvent.Ended : TransferEvent.Offline;
                }

                if (cancellation.IsCancellationRequested) {
                    return;
                }

                if (outcome == TransferEvent.Ended) {
                    Stop();
                    refresh(TransferEvent.Ended);

                    return;
                }

                if (!Offline) {
                    Offline = true;
                    refresh(TransferEvent.Offline);
                }

                try {

                    await _delay(TimeSpan.FromSeconds(retrySeconds), cancellation);

                } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {

                    return;
                }

                retrySeconds = Math.Min(MaxRetrySeconds, retrySeconds * 2);
            }
        }

        private async Task<TransferEvent> ListenOnceAsync(EventTicket ticket, Action<TransferEvent> refresh,
            CancellationToken cancellation) {

            // A queued change belongs to one connection, even if the same view reconnects.
            using (var connection = CancellationTokenSource.CreateLinkedTokenSource(cancellation)) {
                var token = connection.Token;
                var pending = false;

                try {

                    return await _listen(ticket, Notify, token);

                } finally {

                    connection.Cancel();
                }

                void Notify(TransferEvent change) {

                    if (token.IsCancellationRequested || (pending && change == TransferEvent.Changed)) {
                        return;
                    }

                    if (change == TransferEvent.Snapshot) {
                        Offline = false;
                        refresh(change);
                    } else {
                        pending = true;
                        _ = FlushAsync();
                    }
                }

                async Task FlushAsync() {

                    try {

                        await _delay(ChangeWindow, token);

                    } catch (OperationCanceledException) when (token.IsCancellationRequested) {

                        return;
                    }

                    pending = false;

                    if (!token.IsCancellationRequested) {
                        refresh(TransferEvent.Changed);
                    }
                }
            }
        }
    }
}
