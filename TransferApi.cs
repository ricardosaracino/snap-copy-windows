using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Web.Http.Headers;

namespace SnapCopy {
    // One instance per transfer. Only authenticated writes carry the sender token.
    internal sealed partial class TransferApi {

#if SNAPCOPY_LOCAL_SERVER
        // The development API listens directly, without the web proxy's /api/v2 prefix.
        internal const string Site = "http://localhost:4200";
        internal const string Api = "http://localhost:3000";
#else
        internal const string Site = "https://snapcopy.cc";
        internal const string Api = Site + "/api/v2";
#endif
        private const string DeadlineHeader = "Transfer-Expires-At";
        internal static readonly HttpClient Client = CreateClient();
        private readonly string _baseUrl;
        private readonly Guid _id;
        private readonly HttpClient _client;
        private readonly Dictionary<Guid, string> _receipts = new Dictionary<Guid, string>();
        private string _writeToken;
        private TimeSpan _clockOffset;

        internal bool Secure { get; }
        internal bool Authorized => _writeToken != null;
        internal bool Ready { get; private set; }
        internal bool HasUploads => _receipts.Count != 0;
        internal DateTimeOffset Deadline { get; private set; }
        internal DateTimeOffset Now => DateTimeOffset.UtcNow + _clockOffset;
        internal string Link { get; }

        internal TransferApi(Guid id, bool secure, HttpClient client = null) {

            _id = id;
            Secure = secure;
            var prefix = secure ? "/secure" : "";
            _baseUrl = Api + prefix;
            Link = $"{Site}{prefix}/download/{id:D}";
            _client = client ?? Client;
        }

        private static HttpClient CreateClient() {

            var filter = new HttpBaseProtocolFilter {
                AllowAutoRedirect = false,
                AllowUI = false,
                CookieUsageBehavior = HttpCookieUsageBehavior.NoCookies
            };

            filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.NoCache;
            filter.CacheControl.WriteBehavior = HttpCacheWriteBehavior.NoCache;

            return new HttpClient(filter);
        }

        internal static async Task<TransferSettings> GetEnvironmentAsync(HttpClient client = null) {

            try {

                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                using (var response = await (client ?? Client).GetAsync(new Uri(Api + "/environment")).AsTask(timeout.Token)) {
                    response.EnsureSuccessStatusCode();
                    var data = JsonObject.Parse(await response.Content.ReadAsStringAsync());

                    return new TransferSettings(data.GetNamedNumber("maxFileBytes"), data.GetNamedNumber("maxFilesPerTransfer"),
                        data.GetNamedNumber("maxTransferBytes"), data.GetNamedNumber("uploadRetentionMinutes"));
                }

            } catch (Exception) {

                return null;
            }
        }

        internal async Task InitializeAsync(SecureTransfer secure, CancellationToken cancellation) {

            if (Secure != (secure != null) || (secure != null && secure.Id != _id)) {
                throw new InvalidOperationException("Invalid transfer mode or key.");
            }

            if (Ready) {
                return;
            }

            if (!Authorized) {
                Deadline = default;
                using (var request = Request(HttpMethod.Put, "transfer")) {
                    var grant = await SendAsync(request, cancellation, 201);
                    var token = grant.GetNamedString("writeToken", "");

                    if (!ValidGrant(token) || !TryDate(grant.GetNamedString("expiresAt", ""), out var expires)) {
                        throw new InvalidOperationException("Invalid transfer credentials.");
                    }

                    if (Deadline == default) {
                        Deadline = expires;
                    }

                    RequireActive();
                    _writeToken = token;
                }
            }

            // Retry the exact same manifest with the original grant. Never upload plaintext as a fallback.
            if (secure != null) {
                using (var request = Request(HttpMethod.Put, "manifest", write: true)) {
                    request.Content = new HttpStringContent(secure.Manifest, UnicodeEncoding.Utf8, "application/json");
                    await SendAsync(request, cancellation, 201, manifest: true);
                }
            }

            Ready = true;
        }

        internal async Task<Guid> UploadAsync(StorageFile original, SecureUpload encrypted,
            CancellationToken cancellation, IProgress<HttpProgress> progress) {

            if (!Ready || !Authorized || (Secure ? encrypted?.Id != _id || encrypted.File == null : encrypted != null)) {
                throw new InvalidOperationException("The transfer isn’t ready.");
            }

            var file = Secure ? encrypted.File : original;
            var filename = Secure ? encrypted.Name : original.Name;
            var preview = encrypted?.Preview;

            using (var stream = await file.OpenReadAsync().AsTask(cancellation))
            using (var request = Request(HttpMethod.Post, "upload", write: true))
            using (var form = new HttpMultipartFormDataContent()) {
                form.Add(new HttpStreamContent(stream), "file", filename);

                if (preview != null) {
                    form.Add(new HttpBufferContent(preview.AsBuffer()), "thumbnail", filename);
                }

                request.Content = form;
                var receipt = await SendAsync(request, cancellation, 200, progress);
                var fileId = ReadFileId(receipt);

                if (_receipts.ContainsKey(fileId) || (Secure && receipt.GetNamedString("filename", "") != filename)) {
                    throw new InvalidOperationException("Snap Copy returned an invalid upload receipt.");
                }

                // A retry may publish a replacement. Only IDs still in the listing count.
                _receipts.Add(fileId, encrypted?.Name);

                return fileId;
            }
        }

        internal Task<Dictionary<Guid, DateTimeOffset>> ListAsync(CancellationToken cancellation) =>
            ReadListingAsync(cancellation);

        private async Task<Dictionary<Guid, DateTimeOffset>> ReadListingAsync(CancellationToken cancellation,
            List<ReceivedFile> files = null, ReceivedFile reviewed = null) {

            using (var request = Request(HttpMethod.Get, "download")) {
                var data = await SendAsync(request, cancellation, 200);
                var entries = data.GetNamedArray("files");
                var expiries = new Dictionary<Guid, DateTimeOffset>(entries.Count);
                var matched = false;
                if (files != null) {
                    files.Capacity = entries.Count;
                }

                foreach (var item in entries) {
                    var file = item.GetObject();
                    var fileId = ReadFileId(file);
                    var name = file.GetNamedString("filename", "");
                    var size = file.GetNamedNumber("size", -1);

                    if (expiries.ContainsKey(fileId) || string.IsNullOrEmpty(name) || !ValidCount(size) ||
                        !TryDate(file.GetNamedString("expiresAt", ""), out var expires) ||
                        (Secure && (!SecureTransfer.ValidEncryptedName(name) ||
                            (_receipts.TryGetValue(fileId, out var expected) && name != expected)))) {
                        throw new InvalidOperationException("Invalid file listing.");
                    }

                    expiries.Add(fileId, expires);

                    // A final save check still validates the full listing, but only needs one row.
                    if (files == null && reviewed?.FileId != fileId) {
                        continue;
                    }

                    var preview = file.TryGetValue("thumbnailUrl", out var value) &&
                        value.ValueType == JsonValueType.String && value.GetString().Length > 0;
                    var current = new ReceivedFile(_id, Secure, fileId, name, (long)size, expires, preview);
                    files?.Add(current);
                    matched |= reviewed != null && reviewed.Matches(current);
                }

                if (reviewed != null && (!matched || reviewed.Expires <= Now)) {
                    throw new InvalidDataException("The file changed or expired. Review the available files and try again.");
                }

                return expiries;
            }
        }

        internal async Task CheckAsync(CancellationToken cancellation) {

            using (var request = Request(HttpMethod.Head, "transfer")) {
                await SendAsync(request, cancellation, 204);
                RequireActive();
            }
        }

        internal (int Count, DateTimeOffset NextCheck) GetAvailability(
            IReadOnlyDictionary<Guid, DateTimeOffset> listing, DateTimeOffset now) {

            if (!Ready || now >= Deadline) {
                return (0, Deadline);
            }

            var next = Deadline;
            var count = 0;

            foreach (var fileId in _receipts.Keys) {
                if (!listing.TryGetValue(fileId, out var expiry) || expiry <= now) {
                    continue;
                }

                count++;

                if (expiry < next) {
                    next = expiry;
                }
            }

            return (count, next);
        }

        // Only writes need the sender token. Public availability checks continue while the result is open.
        internal void FinishUploads() => _writeToken = null;

        internal void Forget() {

            FinishUploads();
            _receipts.Clear();
            Ready = false;
            Deadline = default;
        }

        private HttpRequestMessage Request(HttpMethod method, string route, bool write = false) {

            var request = new HttpRequestMessage(method, new Uri($"{_baseUrl}/{route}/{_id:D}"));

            if (write) {
                request.Headers.Authorization = new HttpCredentialsHeaderValue("Bearer",
                    _writeToken ?? throw new InvalidOperationException("Missing sender credentials."));
            }

            return request;
        }

        private async Task<JsonObject> SendAsync(HttpRequestMessage request, CancellationToken cancellation,
            int expectedStatus, IProgress<HttpProgress> progress = null, bool manifest = false) {

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation)) {
                timeout.CancelAfter(TimeSpan.FromSeconds(request.Method.Method == "POST" ? 600 : 10));

                HttpResponseMessage response;

                try {

                    response = await _client.SendRequestAsync(request).AsTask(timeout.Token, progress);

                } catch (Exception) {

                    cancellation.ThrowIfCancellationRequested();

                    throw new UploadError(timeout.IsCancellationRequested ? 408 : 0);
                }

                using (response) {
                    var status = (int)response.StatusCode;

                    if (!response.IsSuccessStatusCode) {
                        string code = null;

                        try {

                            if (JsonObject.TryParse(await response.Content.ReadAsStringAsync(), out var body)) {
                                code = body.GetNamedString("code", "");
                            }

                        } catch (Exception) {
                            // An empty or non-JSON error must preserve the HTTP retry policy.
                        }

                        throw new UploadError(status, code);
                    }

                    var now = DateTimeOffset.UtcNow;
                    var offset = (response.Headers.Date ?? now) - now;
                    _clockOffset = Math.Abs(offset.TotalSeconds) >= 1 ? offset : TimeSpan.Zero;

                    if (response.Headers.TryGetValue(DeadlineHeader, out var header)) {
                        if (!TryDate(header, out var expires)) {
                            throw new InvalidOperationException("Invalid transfer deadline.");
                        }

                        Deadline = expires;
                    } else if (request.Method.Method == "HEAD") {
                        throw new InvalidOperationException("Missing transfer deadline.");
                    }

                    if (status != expectedStatus && !(manifest && status == 204)) {
                        throw new InvalidOperationException("Unexpected response from Snap Copy.");
                    }

                    if (status == 204 || manifest) {
                        return null;
                    }

                    return JsonObject.TryParse(await response.Content.ReadAsStringAsync(), out var result)
                        ? result : throw new InvalidOperationException("Snap Copy returned an invalid response.");
                }
            }
        }

        private void RequireActive() {

            if (Deadline <= Now) {
                throw new InvalidOperationException("Transfer expired. Start a new transfer.");
            }
        }

        // Windows.Data.Json represents numbers as doubles. Accept only nonnegative safe integers.
        internal static bool ValidCount(double value) =>
            value >= 0 && value <= 9007199254740991 && value.Equals(Math.Truncate(value));

        internal static bool ValidGrant(string value) => Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{43}\z");

        private static Guid ReadFileId(JsonObject file) {

            var value = file.GetNamedString("uuid", "");
            if (!Guid.TryParseExact(value, "D", out var id) || id == Guid.Empty || value != id.ToString("D")) {
                throw new InvalidOperationException("Snap Copy returned an invalid file UUID.");
            }

            return id;
        }

        internal static bool TryDate(string value, out DateTimeOffset date) =>
            DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date);
    }
}
