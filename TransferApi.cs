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
        private readonly TransferControl _control;
        private string _writeToken;
        private string _receiptToken;
        private TimeSpan _clockOffset;

        internal bool Secure { get; }
        internal bool CanUpload { get; private set; }
        internal bool Ready { get; private set; }
        internal bool HasUploads => _published.Count != 0;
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
            _control = new TransferControl(_client);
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

            if (_writeToken == null) {
                Deadline = default;
                using (var request = Request(HttpMethod.Put, "transfer")) {
                    var grant = await SendAsync(request, cancellation, 201);
                    var token = grant.GetNamedString("writeToken", "");
                    var receiptToken = grant.GetNamedString("receiptToken", "");

                    if (!ValidGrant(token) || !ValidGrant(receiptToken) || token == receiptToken ||
                        !TryDate(grant.GetNamedString("expiresAt", ""), out var expires)) {
                        throw new InvalidOperationException("Invalid transfer credentials.");
                    }

                    if (Deadline == default) {
                        Deadline = expires;
                    }

                    RequireActive();
                    // Only the open window owns these grants. Ignore the browser recovery credential.
                    _writeToken = token;
                    _receiptToken = receiptToken;
                }
            }

            // Retry the exact same manifest with the original grant. Never upload plaintext as a fallback.
            if (secure != null) {
                using (var request = Request(HttpMethod.Put, "manifest", write: true)) {
                    request.Content = new HttpStringContent(secure.Manifest, UnicodeEncoding.Utf8, "application/json");
                    await SendAsync(request, cancellation, 201, allowEmpty: true);
                }
            }

            Ready = CanUpload = true;
        }

        internal async Task<Guid> UploadAsync(StorageFile original, SecureUpload encrypted,
            CancellationToken cancellation, IProgress<HttpProgress> progress, bool burn = false) {

            if (!CanUpload || (Secure ? encrypted?.Id != _id || encrypted.File == null : encrypted != null)) {
                throw new InvalidOperationException("The transfer isn’t ready.");
            }

            var file = Secure ? encrypted.File : original;
            var filename = Secure ? encrypted.Name : original.Name;
            var preview = encrypted?.Preview;

            using (var stream = await file.OpenReadAsync().AsTask(cancellation))
            using (var request = Request(HttpMethod.Post, "upload", write: true))
            using (var form = new HttpMultipartFormDataContent()) {
                if (burn) {
                    request.Headers.Append("X-Snap-Copy-Burn", "1");
                }

                var size = (long)stream.Size;
                var originalSize = Secure ? SecureTransfer.OriginalSize(size) : size;
                form.Add(new HttpStreamContent(stream), "file", filename);

                if (preview != null) {
                    form.Add(new HttpBufferContent(preview.AsBuffer()), "thumbnail", filename);
                }

                request.Content = form;
                var receipt = await SendAsync(request, cancellation, 200, progress);
                var fileId = ReadFileId(receipt);

                if (_published.ContainsKey(fileId) || ReadFlag(receipt, "burn") != burn ||
                    (Secure && receipt.GetNamedString("filename", "") != filename)) {
                    throw new InvalidOperationException("Snap Copy returned an invalid upload receipt.");
                }

                // A retry may publish a replacement. Only IDs still in the listing count.
                _published.Add(fileId, new SharedFile(fileId, original.Name, encrypted?.Name, originalSize, burn));

                return fileId;
            }
        }

        private async Task ReadListingAsync(CancellationToken cancellation,
            List<ReceivedFile> files = null, ReceivedFile reviewed = null) {

            using (var request = Request(HttpMethod.Get, "download")) {
                var data = await SendAsync(request, cancellation, 200);

                ParseListing(data, null, files, reviewed);
            }
        }

        private static bool ReadFlag(JsonObject data, string name) {

            if (!data.TryGetValue(name, out var value) || value.ValueType != JsonValueType.Boolean) {
                throw new InvalidOperationException("Missing or invalid transfer setting.");
            }

            return value.GetBoolean();
        }

        private Dictionary<Guid, DateTimeOffset> ParseListing(JsonObject data, Dictionary<Guid, bool> policies,
            List<ReceivedFile> files = null, ReceivedFile reviewed = null) {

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

                var burn = ReadFlag(file, "burn");

                if (expiries.ContainsKey(fileId) || string.IsNullOrEmpty(name) || !ValidCount(size) ||
                    !TryDate(file.GetNamedString("expiresAt", ""), out var expires) ||
                    (Secure && (!SecureTransfer.ValidEncryptedName(name) ||
                        (_published.TryGetValue(fileId, out var expected) && name != expected.EncryptedName)))) {
                    throw new InvalidOperationException("Invalid file listing.");
                }

                expiries.Add(fileId, expires);
                policies?.Add(fileId, burn);

                // A final save check still validates the full listing, but only needs one row.
                if (files == null && reviewed?.FileId != fileId) {
                    continue;
                }

                var preview = file.TryGetValue("thumbnailUrl", out var value) &&
                    value.ValueType == JsonValueType.String && value.GetString().Length > 0;
                var current = new ReceivedFile(_id, Secure, fileId, name, (long)size, expires, preview, burn);
                files?.Add(current);
                matched |= reviewed != null && reviewed.Matches(current);
            }

            if (reviewed != null && (!matched || reviewed.Expires <= Now)) {
                throw new InvalidDataException("The file changed or expired. Review the available files and try again.");
            }

            return expiries;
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

            foreach (var fileId in _published.Keys) {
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

        // Each additional batch uses the same grant and, for Secure Copy, the same manifest.
        internal void BeginUploads() {

            RequireActive();
            if (!Ready || _writeToken == null) {
                throw new InvalidOperationException("The transfer isn’t ready.");
            }

            CanUpload = true;
        }

        internal void FinishUploads() => CanUpload = false;

        internal void Forget() {

            _writeToken = _receiptToken = null;
            _published.Clear();
            _transferred.Clear();
            _burned.Clear();
            Ready = CanUpload = false;
            Deadline = default;
        }

        private HttpRequestMessage Request(HttpMethod method, string route, bool write = false, Guid? fileId = null) {

            var suffix = fileId.HasValue ? $"/{fileId.Value:D}" : "";
            var request = new HttpRequestMessage(method, new Uri($"{_baseUrl}/{route}/{_id:D}{suffix}"));

            if (write) {
                request.Headers.Authorization = new HttpCredentialsHeaderValue("Bearer",
                    _writeToken ?? throw new InvalidOperationException("Missing sender credentials."));
            }

            return request;
        }

        private async Task<JsonObject> SendAsync(HttpRequestMessage request, CancellationToken cancellation,
            int expectedStatus, IProgress<HttpProgress> progress = null, bool allowEmpty = false) {

            var response = await ReadResponseAsync(request, cancellation, expectedStatus, progress, allowEmpty);
            ApplyTiming(response.Deadline, response.Offset);

            return response.Data;
        }

        private void ApplyTiming(DateTimeOffset? deadline, TimeSpan offset) {

            Deadline = deadline ?? Deadline;
            _clockOffset = Math.Abs(offset.TotalSeconds) >= 1 ? offset : TimeSpan.Zero;
        }

        private async Task<(JsonObject Data, DateTimeOffset? Deadline, TimeSpan Offset)> ReadResponseAsync(
            HttpRequestMessage request, CancellationToken cancellation, int expectedStatus,
            IProgress<HttpProgress> progress = null, bool allowEmpty = false) {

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

                    if (status != expectedStatus && !(allowEmpty && status == 204)) {
                        throw new InvalidOperationException("Unexpected response from Snap Copy.");
                    }

                    var now = DateTimeOffset.UtcNow;
                    var offset = (response.Headers.Date ?? now) - now;
                    DateTimeOffset? deadline = null;
                    if (response.Headers.TryGetValue(DeadlineHeader, out var header)) {
                        if (!TryDate(header, out var expires)) {
                            throw new InvalidOperationException("Invalid transfer deadline.");
                        }

                        deadline = expires;
                    } else if (request.Method.Method == "HEAD") {
                        throw new InvalidOperationException("Missing transfer deadline.");
                    }

                    JsonObject data = null;
                    if (status != 204 && !allowEmpty && !JsonObject.TryParse(await response.Content.ReadAsStringAsync(), out data)) {
                        throw new InvalidOperationException("Snap Copy returned an invalid response.");
                    }

                    return (data, deadline, offset);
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
