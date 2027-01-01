using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Web.Http;

namespace SnapCopy {
    // The upload link is a temporary write grant. The independent reader never receives it.
    internal sealed class ReceiveSession {

        private readonly TransferControl _control;
        private readonly string _mode;
        private readonly Guid _id;
        private string _token;

        internal TransferApi Downloads { get; }
        internal DateTimeOffset Deadline { get; private set; }
        internal DateTimeOffset RetryAfter => _control.RetryAfter;
        internal bool HasGrant => _token != null;
        internal bool Open => HasGrant && Deadline > DateTimeOffset.UtcNow;
        internal string Link => Open ? TransferApi.Site + (Downloads.Secure ? "/secure" : "") + $"/send/{_id:D}#{_token}" : null;
        private string StatusPath => $"/receive/{_id:D}?mode={_mode}";

        private ReceiveSession(bool secure, HttpClient client, TransferControl control, JsonObject data) {

            _control = control;
            _mode = TransferControl.Mode(secure);
            var id = data.GetNamedString("uuid");

            if (!Guid.TryParseExact(id, "D", out _id) || id.Length != 36 || id[14] != '4' || "89abAB".IndexOf(id[19]) < 0) {
                throw new InvalidOperationException("Invalid receiving ID.");
            }

            Downloads = new TransferApi(_id, secure, client);
            Deadline = TransferControl.ReadDeadline(data);
            _token = TransferControl.Grant(data, "writeToken");
        }

        internal static async Task<ReceiveSession> CreateAsync(bool secure, CancellationToken cancellation, HttpClient client = null) {

            client = client ?? TransferApi.Client;
            var control = new TransferControl(client);
            var result = await control.SendAsync(HttpMethod.Post, "/receive", cancellation, $"{{\"mode\":\"{TransferControl.Mode(secure)}\"}}");

            return new ReceiveSession(secure, client, control, result.Data);
        }

        internal async Task<bool> CheckAsync(CancellationToken cancellation) {

            var result = await _control.SendAsync(HttpMethod.Get, StatusPath, cancellation, bearer: RequireGrant());
            if (TransferControl.Grant(result.Data, "receiptToken") == _token) {
                throw new InvalidOperationException("Invalid receipt token.");
            }

            var deadline = TransferControl.ReadDeadline(result.Data);

            if (deadline < Deadline) {
                Deadline = deadline;
            }

            return result.Data.GetNamedBoolean("readable");
        }

        internal async Task<bool> StopAsync(CancellationToken cancellation) {

            var result = await _control.SendAsync(HttpMethod.Delete, StatusPath, cancellation, bearer: RequireGrant());
            Forget();

            return result.Data.GetNamedBoolean("readable");
        }

        private string RequireGrant() => Open ? _token : throw new UploadError(410);

        internal Task<EventTicket> TicketAsync(CancellationToken cancellation) =>
            _control.TicketAsync(EventScope.Receive, _id, Downloads.Secure, RequireGrant, cancellation);

        internal void Forget() => _token = null;
    }
}
