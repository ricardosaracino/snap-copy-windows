using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Headers;

namespace SnapCopy {
    // The upload link is a temporary write grant. The independent reader never receives it.
    internal sealed class ReceiveSession {

        private readonly HttpClient _client;
        private readonly string _mode;
        private readonly Guid _id;
        private string _token;

        internal TransferApi Downloads { get; }
        internal DateTimeOffset Deadline { get; private set; }
        internal DateTimeOffset RetryAfter { get; private set; }
        internal bool HasGrant => _token != null;
        internal bool Open => HasGrant && Deadline > DateTimeOffset.UtcNow;
        internal string Link => Open ? TransferApi.Site + (Downloads.Secure ? "/secure" : "") + $"/send/{_id:D}#{_token}" : null;
        private string StatusPath => $"/receive/{_id:D}?mode={_mode}";

        private ReceiveSession(bool secure, HttpClient client, JsonObject data) {

            _client = client;
            _mode = Mode(secure);
            var id = data.GetNamedString("uuid");

            if (!Guid.TryParseExact(id, "D", out _id) || id.Length != 36 || id[14] != '4' || "89abAB".IndexOf(id[19]) < 0) {
                throw new InvalidOperationException("Invalid receiving ID.");
            }

            Downloads = new TransferApi(_id, secure, client);
            Deadline = ReadDeadline(data);
            _token = Grant(data, "writeToken");
        }

        internal static async Task<ReceiveSession> CreateAsync(bool secure, CancellationToken cancellation, HttpClient client = null) {

            client = client ?? TransferApi.Client;
            var result = await SendAsync(client, HttpMethod.Post, "/receive", cancellation, $"{{\"mode\":\"{Mode(secure)}\"}}");

            return new ReceiveSession(secure, client, result.Data);
        }

        internal async Task<bool> CheckAsync(CancellationToken cancellation) {

            var result = await SendAsync(_client, HttpMethod.Get, StatusPath, cancellation, session: this);
            var deadline = ReadDeadline(result.Data);

            if (deadline < Deadline) {
                Deadline = deadline;
            }

            return result.Data.GetNamedBoolean("readable");
        }

        internal async Task<bool> StopAsync(CancellationToken cancellation) {

            var result = await SendAsync(_client, HttpMethod.Delete, StatusPath, cancellation, session: this);
            Forget();

            return result.Data.GetNamedBoolean("readable");
        }

        internal async Task<(string Value, DateTimeOffset Deadline)> TicketAsync(CancellationToken cancellation) {

            var body = $"{{\"kind\":\"receive\",\"id\":\"{_id:D}\",\"mode\":\"{_mode}\"}}";
            var result = await SendAsync(_client, HttpMethod.Post, "/event-tickets", cancellation, body, this);

            return (Grant(result.Data, "ticket"), ReadDeadline(result.Data, result.Date));
        }

        private static async Task<(JsonObject Data, DateTimeOffset Date)> SendAsync(HttpClient client, HttpMethod method,
            string path, CancellationToken cancellation, string body = null, ReceiveSession session = null) {

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            using (var request = new HttpRequestMessage(method, new Uri(TransferApi.Api + path))) {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));

                if (session != null) {
                    if (!session.Open) {
                        throw new UploadError(410);
                    }

                    request.Headers.Authorization = new HttpCredentialsHeaderValue("Bearer", session._token);
                }

                if (body != null) {
                    request.Content = new HttpStringContent(body, UnicodeEncoding.Utf8, "application/json");
                }

                using (var response = await client.SendRequestAsync(request).AsTask(timeout.Token)) {
                    if (session != null && response.Headers.TryGetValue("Retry-After", out var delay)) {
                        if (int.TryParse(delay, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)) {
                            session.RetryAfter = DateTimeOffset.UtcNow.AddSeconds(seconds);
                        } else if (TransferApi.TryDate(delay, out var date)) {
                            session.RetryAfter = date;
                        }
                    }

                    if (response.StatusCode != (body == null ? HttpStatusCode.Ok : HttpStatusCode.Created)) {
                        throw new UploadError((int)response.StatusCode);
                    }

                    var data = JsonObject.Parse(await response.Content.ReadAsStringAsync());

                    return (data, response.Headers.Date ?? DateTimeOffset.UtcNow);
                }
            }
        }

        internal void Forget() => _token = null;

        internal static bool Ended(Exception error) => error is UploadError e &&
            (e.Status == 401 || e.Status == 403 || e.Status == 404 || e.Status == 410);

        private static string Mode(bool secure) => secure ? "secure" : "standard";

        private static string Grant(JsonObject data, string name) {

            var grant = data.GetNamedString(name);

            return TransferApi.ValidGrant(grant)
                ? grant : throw new InvalidOperationException("Invalid receiving credentials.");
        }

        private static DateTimeOffset ReadDeadline(JsonObject data, DateTimeOffset? server = null) {

            var start = server ?? default;

            if ((!server.HasValue && !TransferApi.TryDate(data.GetNamedString("serverTime"), out start)) ||
                !TransferApi.TryDate(data.GetNamedString("expiresAt"), out var end) ||
                end <= start || end - start > TimeSpan.FromMinutes(10)) {
                throw new InvalidOperationException("Invalid receiving deadline.");
            }

            return DateTimeOffset.UtcNow + (end - start);
        }
    }
}
