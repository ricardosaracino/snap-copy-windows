using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;

namespace SnapCopy {
    internal enum ReceiveEvent {
        Snapshot, Changed, Ended, Offline
    }

    // Revisions belong to a single subscription. Never compare revisions across reconnects.
    internal sealed class EventSubscription {

        private readonly string _sub;
        private string _epoch;
        private double _revision;

        internal EventSubscription(string sub) => _sub = sub;

        internal ReceiveEvent? Read(string text) {

            var frame = JsonObject.Parse(text);
            var type = frame.GetNamedString("type");

            if (!frame.GetNamedNumber("v").Equals(1d) || frame.GetNamedString("sub") != _sub) {
                throw new InvalidDataException();
            }

            if (type == "error" && frame.GetNamedString("code") == "DENIED") {
                // A ticket can expire before subscription. Recheck status and reconnect with a fresh ticket.
                return ReceiveEvent.Offline;
            }

            var revision = frame.GetNamedNumber("rev");
            var epoch = frame.GetNamedString("epoch");

            if (epoch.Length == 0 || !TransferApi.ValidCount(revision)) {
                throw new InvalidDataException();
            }

            if (type == "subscribed" && _epoch == null) {
                _epoch = epoch;
                _revision = revision;

                return ReceiveEvent.Snapshot;
            }

            if (_epoch != epoch) {
                throw new InvalidDataException();
            }

            if (type == "scope.ended") {
                return ReceiveEvent.Ended;
            }

            if (type != "receive.changed") {
                throw new InvalidDataException();
            }

            if (revision <= _revision) {
                return null;
            }

            _revision = revision;

            return ReceiveEvent.Changed;
        }
    }

    internal static class TransferEvents {

        private static readonly Uri Endpoint = new Uri(TransferApi.Api.Replace("https://", "wss://")
            .Replace("http://localhost:", "ws://localhost:") + "/events");

        internal static async Task WatchAsync(ReceiveSession session, IProgress<ReceiveEvent> events,
            CancellationToken cancellation) {

            var failures = 0;

            while (!cancellation.IsCancellationRequested && session.Open) {
                try {

                    var wait = session.RetryAfter - DateTimeOffset.UtcNow;

                    if (wait > TimeSpan.Zero) {
                        await Task.Delay(wait, cancellation).ConfigureAwait(false);
                    }

                    var ticket = await session.TicketAsync(cancellation).ConfigureAwait(false);
                    var opened = DateTimeOffset.UtcNow;
                    var ended = await ListenAsync(ticket.Value, ticket.Deadline, events, cancellation).ConfigureAwait(false);

                    if (ended) {
                        events.Report(ReceiveEvent.Ended);

                        return;
                    }

                    if (DateTimeOffset.UtcNow - opened > TimeSpan.FromSeconds(30)) {
                        failures = 0;
                    }

                } catch (Exception error) {

                    if (cancellation.IsCancellationRequested) {
                        return;
                    }

                    if (ReceiveSession.Ended(error)) {
                        events.Report(ReceiveEvent.Ended);

                        return;
                    }
                }

                events.Report(ReceiveEvent.Offline);

                if (failures >= 5) {
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1 << failures++), cancellation).ConfigureAwait(false);
            }
        }

        private static async Task<bool> ListenAsync(string ticket, DateTimeOffset deadline,
            IProgress<ReceiveEvent> events, CancellationToken cancellation) {

            var sub = Guid.NewGuid().ToString("N");
            var subscription = new EventSubscription(sub);
            var subscribed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (var socket = new MessageWebSocket())
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            using (timeout.Token.Register(() => completion.TrySetResult(false))) {
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                socket.Control.MessageType = SocketMessageType.Utf8;
                socket.Control.MaxMessageSize = 4096;
                socket.Closed += (sender, args) => completion.TrySetResult(false);
                socket.MessageReceived += (sender, args) => {
                    try {

                        if (completion.Task.IsCompleted || args.MessageType != SocketMessageType.Utf8) {
                            completion.TrySetResult(false);

                            return;
                        }

                        using (var reader = args.GetDataReader()) {
                            var change = subscription.Read(reader.ReadString(reader.UnconsumedBufferLength));

                            switch (change) {
                                case null:
                                    return;
                                case ReceiveEvent.Ended:
                                case ReceiveEvent.Offline:
                                    completion.TrySetResult(change == ReceiveEvent.Ended);

                                    return;
                                default:
                                    if (change == ReceiveEvent.Snapshot) {
                                        subscribed.TrySetResult(true);
                                    }

                                    events.Report(change.Value);
                                    break;
                            }
                        }

                    } catch (Exception) {

                        completion.TrySetResult(false);
                    }
                };

                await socket.ConnectAsync(Endpoint).AsTask(timeout.Token).ConfigureAwait(false);

                if (deadline <= DateTimeOffset.UtcNow) {
                    return false;
                }

                using (var writer = new DataWriter(socket.OutputStream)) {
                    writer.WriteString($"{{\"v\":1,\"type\":\"subscribe\",\"sub\":\"{sub}\",\"ticket\":\"{ticket}\"}}");
                    await writer.StoreAsync().AsTask(timeout.Token).ConfigureAwait(false);
                    writer.DetachStream();
                }

                if (await Task.WhenAny(subscribed.Task, completion.Task).ConfigureAwait(false) == subscribed.Task) {
                    timeout.CancelAfter(Timeout.Infinite);
                }

                // Closing this single-scope connection also removes its subscription on the server.
                return await completion.Task.ConfigureAwait(false);
            }
        }
    }
}
