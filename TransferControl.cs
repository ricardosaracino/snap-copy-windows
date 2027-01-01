using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Headers;

namespace SnapCopy {
    // Shared HTTP control requests. The socket receives only a single-use ticket and its scope.
    internal sealed class TransferControl {

        private readonly HttpClient _client;
        internal DateTimeOffset RetryAfter { get; private set; }

        internal TransferControl(HttpClient client) => _client = client;

        internal async Task<EventTicket> TicketAsync(EventScope scope, Guid id, bool secure, Func<string> grant,
            CancellationToken cancellation) {

            var wait = RetryAfter - DateTimeOffset.UtcNow;

            if (wait > TimeSpan.Zero) {
                await Task.Delay(wait, cancellation).ConfigureAwait(false);
            }

            var token = grant() ?? throw new UploadError(410);
            var kind = scope == EventScope.Receipt ? "receipt" : "receive";
            var body = $"{{\"kind\":\"{kind}\",\"id\":\"{id:D}\",\"mode\":\"{Mode(secure)}\"}}";
            var result = await SendAsync(HttpMethod.Post, "/event-tickets", cancellation, body, token);

            return new EventTicket(Grant(result.Data, "ticket"), ReadDeadline(result.Data, result.Date), scope);
        }

        internal async Task<(JsonObject Data, DateTimeOffset Date)> SendAsync(HttpMethod method,
            string path, CancellationToken cancellation, string body = null, string bearer = null) {

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            using (var request = new HttpRequestMessage(method, new Uri(TransferApi.Api + path))) {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));

                if (bearer != null) {
                    request.Headers.Authorization = new HttpCredentialsHeaderValue("Bearer", bearer);
                }

                if (body != null) {
                    request.Content = new HttpStringContent(body, UnicodeEncoding.Utf8, "application/json");
                }

                using (var response = await _client.SendRequestAsync(request).AsTask(timeout.Token)) {
                    if (response.Headers.TryGetValue("Retry-After", out var delay)) {
                        if (int.TryParse(delay, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)) {
                            RetryAfter = DateTimeOffset.UtcNow.AddSeconds(seconds);
                        } else if (TransferApi.TryDate(delay, out var date)) {
                            RetryAfter = date;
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

        internal static bool Ended(Exception error) => error is UploadError e &&
            (e.Status == 401 || e.Status == 403 || e.Status == 404 || e.Status == 410);

        internal static string Mode(bool secure) => secure ? "secure" : "standard";

        internal static string Grant(JsonObject data, string name) {

            var grant = data.GetNamedString(name);

            return TransferApi.ValidGrant(grant)
                ? grant : throw new InvalidOperationException("Invalid transfer credentials.");
        }

        internal static DateTimeOffset ReadDeadline(JsonObject data, DateTimeOffset? server = null) {

            var start = server ?? default;

            if ((!server.HasValue && !TransferApi.TryDate(data.GetNamedString("serverTime"), out start)) ||
                !TransferApi.TryDate(data.GetNamedString("expiresAt"), out var end) ||
                end <= start || end - start > TimeSpan.FromMinutes(10)) {
                throw new InvalidOperationException("Invalid transfer deadline.");
            }

            return DateTimeOffset.UtcNow + (end - start);
        }
    }
}
