using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Headers;

namespace SnapCopy {
    internal enum UploadPhase {
        Pending, Encrypting, Uploading, Retrying, Paused, Failed, Uploaded
    }

    // The same row owns the local preview before and after the server assigns a UUID.
    internal sealed partial class SelectedFile<T> {

        private string _failure;
        internal UploadPhase Phase { get; private set; }
        internal SharedFile Remote { get; private set; }
        public string Details => Remote?.Details ?? DisplaySize;
        public string Status => Remote?.Status ?? Phase.ToString();
        public string Error => Remote?.Error ?? _failure;
        public string RemoveLabel => Remote?.DeleteLabel ?? $"Remove {Name}";
        public bool CanChange => Remote?.CanChange ?? true;
        public bool CanRemove => Remote?.CanDelete ?? (Phase == UploadPhase.Pending || Phase == UploadPhase.Failed);

        internal void SetPhase(UploadPhase phase, string failure = null) {

            Phase = phase;
            _failure = failure;
            Changed();
        }

        internal void Publish(SharedFile file) {

            Remote = file;
            Remote.PropertyChanged += OnReceiptChanged;
            SetPhase(UploadPhase.Uploaded);
        }

        private void OnReceiptChanged(object sender, PropertyChangedEventArgs args) {

            if (!Remote.Busy && Burn != Remote.Burn) {
                Burn = Remote.Burn;
            } else {
                Changed();
            }
        }
    }

    // Keep display names locally. A private snapshot can only update a UUID this window uploaded.
    internal sealed class SharedFile : BurnOption {

        private readonly string _displaySize;
        private DateTimeOffset? _expires;

        internal Guid Id { get; }
        internal string EncryptedName { get; }
        internal bool Transferred { get; private set; }
        internal bool Burned { get; private set; }
        internal bool Busy { get; private set; }
        public bool CanChange => !Transferred && !Busy;
        public bool CanDelete => !Burned && !Busy;
        public string DeleteLabel => $"Delete shared copy of {Name}";
        public string Error { get; private set; }
        public string Status => Burned ? "Burned" : Transferred ? "Transferred" : "Uploaded";
        public string Details => _expires is DateTimeOffset expires
            ? $"{_displaySize} · Expires {expires:MMM d}, {expires:t}" : _displaySize;

        internal SharedFile(Guid id, string name, string encryptedName, long size, bool burn) {

            Id = id;
            Name = name;
            EncryptedName = encryptedName;
            _displaySize = SelectedFile<StorageFile>.FormatSize(size);
            Burn = burn;
        }

        internal void SetBusy(bool value, string error = null) {

            Busy = value;
            Error = error;
            Changed();
        }

        internal void Update(bool burn, bool transferred, bool burned, DateTimeOffset? expires = null) {

            // Burn edits and final receipts can arrive without a listing entry.
            expires = expires ?? _expires;
            if (burn == Burn && transferred == Transferred && burned == Burned && expires == _expires) {
                return;
            }

            _expires = expires;
            Transferred = transferred;
            Burned = burned;
            if (Burn != burn) {
                Burn = burn;
            } else {
                Changed();
            }
        }
    }

    internal sealed partial class TransferApi {

        private readonly Dictionary<Guid, SharedFile> _published = new Dictionary<Guid, SharedFile>();
        private readonly HashSet<Guid> _transferred = new HashSet<Guid>();
        private readonly HashSet<Guid> _burned = new HashSet<Guid>();

        internal IEnumerable<SharedFile> Published => _published.Values;
        internal SharedFile PublishedFile(Guid id) => _published[id];
        internal int Transferred => _transferred.Count;
        internal int Burned => _burned.Count;

        internal Task<EventTicket> ReceiptTicketAsync(CancellationToken cancellation) =>
            _control.TicketAsync(EventScope.Receipt, _id, Secure,
                () => Ready && Now < Deadline ? _receiptToken : null, cancellation);

        private HttpRequestMessage SenderRequest(HttpMethod method, string action, string token) {

            if (token == null || !Ready) {
                throw new InvalidOperationException("The transfer has ended.");
            }

            var request = new HttpRequestMessage(method, new Uri($"{_baseUrl}/transfer/{_id:D}/{action}"));
            request.Headers.Authorization = new HttpCredentialsHeaderValue("Bearer", token);

            return request;
        }

        internal async Task DeleteFileAsync(SharedFile file, CancellationToken cancellation) {

            RequireActive();
            if (CanUpload || file == null || !_published.TryGetValue(file.Id, out var current) || current != file) {
                throw new InvalidOperationException("This file is no longer available.");
            }

            using (var request = Request(HttpMethod.Delete, "upload", write: true, fileId: file.Id)) {
                await SendAsync(request, cancellation, 204);
                cancellation.ThrowIfCancellationRequested();
                _published.Remove(file.Id);
            }
        }

        internal async Task DeleteTransferAsync(CancellationToken cancellation) {

            RequireActive();
            if (CanUpload) {
                throw new InvalidOperationException("The upload is still in progress.");
            }

            using (var request = Request(HttpMethod.Delete, "transfer", write: true)) {
                await SendAsync(request, cancellation, 204);
                cancellation.ThrowIfCancellationRequested();
                Forget();
            }
        }

        internal async Task SetBurnAsync(IReadOnlyList<SharedFile> files, bool enabled, CancellationToken cancellation) {

            RequireActive();
            var ids = new JsonArray();

            foreach (var file in files) {
                if (!_published.TryGetValue(file.Id, out var current) || current != file || file.Transferred) {
                    throw new InvalidOperationException("This file is no longer editable.");
                }

                ids.Add(JsonValue.CreateStringValue(file.Id.ToString("D")));
            }

            if (ids.Count == 0) {
                return;
            }

            using (var request = SenderRequest(HttpMethod.Put, "burn", _writeToken)) {
                var body = new JsonObject {
                    ["fileUuids"] = ids,
                    ["enabled"] = JsonValue.CreateBooleanValue(enabled)
                };
                request.Content = new HttpStringContent(body.Stringify(), UnicodeEncoding.Utf8, "application/json");
                await SendAsync(request, cancellation, 200, allowEmpty: true);
                cancellation.ThrowIfCancellationRequested();

                foreach (var file in files) {
                    file.Update(enabled, false, false);
                }
            }
        }

        internal async Task<Dictionary<Guid, DateTimeOffset>> ReadStatusAsync(CancellationToken cancellation) {

            using (var request = SenderRequest(HttpMethod.Get, "status", _receiptToken)) {
                var (data, headerDeadline, offset) = await ReadResponseAsync(request, cancellation, 200);
                cancellation.ThrowIfCancellationRequested();
                var policies = new Dictionary<Guid, bool>();
                var expiries = ParseListing(data, policies);
                var receipts = new HashSet<Guid>();
                var consumed = new HashSet<Guid>();

                if (!TryDate(data.GetNamedString("expiresAt", ""), out var deadline)) {
                    throw new InvalidOperationException("Invalid sender deadline.");
                }

                foreach (var item in data.GetNamedArray("receipts")) {
                    var receipt = item.GetObject();
                    var id = ReadFileId(receipt);
                    var burned = ReadFlag(receipt, "burned");

                    if (!TryDate(receipt.GetNamedString("savedAt", ""), out _) || !receipts.Add(id) ||
                        (burned && expiries.ContainsKey(id))) {
                        throw new InvalidOperationException("Invalid transfer receipt.");
                    }

                    if (burned) {
                        consumed.Add(id);
                    }
                }

                // Apply the response timing and rows together, only after validating the entire snapshot.
                var limit = headerDeadline ?? Deadline;
                ApplyTiming(deadline < limit ? deadline : limit, offset);

                foreach (var file in _published.Values) {
                    if (receipts.Contains(file.Id)) {
                        _transferred.Add(file.Id);
                    }

                    if (consumed.Contains(file.Id)) {
                        _burned.Add(file.Id);
                    }

                    var burned = _burned.Contains(file.Id);
                    var burn = policies.TryGetValue(file.Id, out var policy) ? policy : file.Burn;
                    var expires = expiries.TryGetValue(file.Id, out var end) ? end.ToLocalTime() : (DateTimeOffset?)null;
                    file.Update(burned || burn, _transferred.Contains(file.Id), burned, expires);
                }

                foreach (var id in consumed) {
                    _published.Remove(id);
                }

                return expiries;
            }
        }
    }
}
