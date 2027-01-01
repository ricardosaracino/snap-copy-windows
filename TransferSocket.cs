using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;

namespace SnapCopy {
    // Revisions belong to a single subscription. Never compare revisions across reconnects.
    internal sealed class EventSubscription {

        private readonly string _sub;
        private readonly string _change;
        private string _epoch;
        private double _revision;

        internal EventSubscription(string sub, EventScope scope) {

            _sub = sub;
            _change = scope == EventScope.Receipt ? "receipt.changed" : "receive.changed";
        }

        internal TransferEvent? ReadFrame(string text) {

            var frame = JsonObject.Parse(text);
            var type = frame.GetNamedString("type");

            if (!frame.GetNamedNumber("v").Equals(1d) || frame.GetNamedString("sub") != _sub) {
                throw new InvalidDataException();
            }

            if (type == "error" && frame.GetNamedString("code") == "DENIED") {
                // A ticket can expire before subscription. Recheck status and reconnect with a fresh ticket.
                return TransferEvent.Offline;
            }

            var revision = frame.GetNamedNumber("rev");
            var epoch = frame.GetNamedString("epoch");

            if (epoch.Length == 0 || !TransferApi.ValidCount(revision)) {
                throw new InvalidDataException();
            }

            if (type == "subscribed" && _epoch == null) {
                _epoch = epoch;
                _revision = revision;

                return TransferEvent.Snapshot;
            }

            if (_epoch != epoch) {
                throw new InvalidDataException();
            }

            if (type == "scope.ended") {
                // An end can share the last change revision, but cannot predate it.
                return revision < _revision ? (TransferEvent?)null : TransferEvent.Ended;
            }

            if (type != _change) {
                throw new InvalidDataException();
            }

            if (revision <= _revision) {
                return null;
            }

            _revision = revision;

            return TransferEvent.Changed;
        }
    }

    // One socket uses one ticket. Dispatch only parsed notifications to the view's context.
    internal static class TransferSocket {

        private static readonly Uri Endpoint = new UriBuilder(TransferApi.Api + "/events") {
            Scheme = TransferApi.Api.StartsWith("https://", StringComparison.Ordinal) ? "wss" : "ws"
        }.Uri;

        internal static async Task<TransferEvent> ListenAsync(EventTicket ticket, Action<TransferEvent> notify,
            CancellationToken cancellation) {

            cancellation.ThrowIfCancellationRequested();

            if (ticket.Deadline <= DateTimeOffset.UtcNow) {
                return TransferEvent.Offline;
            }

            var sub = Guid.NewGuid().ToString("N");
            var subscription = new EventSubscription(sub, ticket.Scope);
            IProgress<TransferEvent> events = new Progress<TransferEvent>(notify);
            var subscribed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var closed = new TaskCompletionSource<TransferEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (var socket = new MessageWebSocket())
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            using (timeout.Token.Register(() => closed.TrySetResult(TransferEvent.Offline))) {
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                socket.Control.MessageType = SocketMessageType.Utf8;
                socket.Control.MaxMessageSize = 4096;
                socket.Closed += (sender, args) => closed.TrySetResult(TransferEvent.Offline);
                socket.MessageReceived += OnMessage;

                await socket.ConnectAsync(Endpoint).AsTask(timeout.Token).ConfigureAwait(false);

                if (closed.Task.IsCompleted || ticket.Deadline <= DateTimeOffset.UtcNow) {
                    return TransferEvent.Offline;
                }

                using (var writer = new DataWriter(socket.OutputStream)) {
                    writer.WriteString($"{{\"v\":1,\"type\":\"subscribe\",\"sub\":\"{sub}\",\"ticket\":\"{ticket.Value}\"}}");
                    await writer.StoreAsync().AsTask(timeout.Token).ConfigureAwait(false);
                    writer.DetachStream();
                }

                // Limit the handshake without leaving a timer running during a healthy subscription.
                await Task.WhenAny(subscribed.Task, closed.Task).ConfigureAwait(false);
                timeout.CancelAfter(Timeout.Infinite);

                return await closed.Task.ConfigureAwait(false);

                void OnMessage(MessageWebSocket sender, MessageWebSocketMessageReceivedEventArgs args) {

                    try {

                        if (closed.Task.IsCompleted) {
                            return;
                        }

                        if (args.MessageType != SocketMessageType.Utf8) {
                            closed.TrySetResult(TransferEvent.Offline);

                            return;
                        }

                        using (var reader = args.GetDataReader()) {
                            var change = subscription.ReadFrame(reader.ReadString(reader.UnconsumedBufferLength));

                            if (change == TransferEvent.Ended || change == TransferEvent.Offline) {
                                closed.TrySetResult(change.Value);
                            } else if (change.HasValue) {
                                // The reader accepts changes only after a valid snapshot.
                                subscribed.TrySetResult(true);
                                events.Report(change.Value);
                            }
                        }

                    } catch (Exception) {

                        closed.TrySetResult(TransferEvent.Offline);
                    }
                }
            }
        }
    }
}
