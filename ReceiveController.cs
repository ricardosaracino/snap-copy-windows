using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Web.Http;

namespace SnapCopy {
    // One controller per receive screen. Only HTTP snapshots change the reviewed files.
    internal sealed class ReceiveController : IDisposable {

        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly Dictionary<Guid, int> _current = new Dictionary<Guid, int>();
        private DateTimeOffset _nextExpiry = DateTimeOffset.MaxValue;
        private readonly TransferEvents _events = new TransferEvents();
        private CancellationTokenSource _check;
        private bool _pending;
        private DateTimeOffset? _retryAt;
        private bool _suspended;
        private bool _received;
        private ReceiveSession _session;

        internal bool Secure { get; }
        internal bool Creating { get; private set; }
        internal bool Stopping { get; private set; }
        internal bool Checking => _check != null;
        internal bool Active => _session?.Open == true;
        private bool Paused { get; set; }
        internal string Error { get; private set; }
        internal string Link => _received ? null : _session?.Link;
        internal DateTimeOffset Deadline => _session?.Deadline ?? default;
        internal TransferApi Downloads => _session?.Downloads;
        internal IReadOnlyList<ReceivedFile> Files { get; private set; } = Array.Empty<ReceivedFile>();
        internal CancellationToken Lifetime => _lifetime.Token;
        internal event Action Changed;

        internal ReceiveController(bool secure) => Secure = secure;

        internal ReceivedFile FindFile(Guid id) => !Lifetime.IsCancellationRequested &&
            _current.TryGetValue(id, out var index) ? Files[index] : null;

        internal bool IsCurrent(ReceivedFile file) => FindFile(file.FileId)?.Matches(file) == true;

        internal async Task StartAsync(HttpClient client = null) {

            if (Creating || Active || Checking || Stopping || Files.Count > 0 || Lifetime.IsCancellationRequested) {
                return;
            }

            EndWrites();
            _session = null;
            _received = false;
            Creating = true;
            Error = null;
            Changed?.Invoke();

            try {

                var session = await ReceiveSession.CreateAsync(Secure, Lifetime, client);

                if (Lifetime.IsCancellationRequested) {
                    await CloseQuietlyAsync(session);

                    return;
                }

                _session = session;

            } catch (UploadError error) when (error.Status == 404) {

                Error = "Receiving isn’t available on this server.";

            } catch (Exception) {

                Error = "Couldn’t create an upload link. Try again.";

            } finally {

                Creating = false;
                Changed?.Invoke();
                Watch();
            }
        }

        internal void Suspend() {

            _suspended = true;
            _events.Stop();
        }

        internal void Resume() {

            if (!_suspended || Lifetime.IsCancellationRequested) {
                return;
            }

            _suspended = false;
            Tick(DateTimeOffset.UtcNow);

            if (Active) {
                Watch();
            } else if (Downloads != null && !Checking) {
                _ = RefreshAsync();
            }
        }

        private void Watch() {

            if (!Active || Stopping || _suspended || Lifetime.IsCancellationRequested) {
                return;
            }

            _events.Start(_session.TicketAsync, change => {
                if (Stopping) {
                    return;
                }

                if (change == TransferEvent.Ended) {
                    End();
                }

                _ = RefreshAsync();
            });
        }

        internal void BeginBatch() {

            Paused = true;
            CancelCheck();
        }

        internal Task EndBatchAsync() {

            Paused = false;

            return RefreshAsync();
        }

        internal async Task RefreshAsync() {

            if (Lifetime.IsCancellationRequested || Downloads == null || Stopping || Creating || _suspended) {
                return;
            }

            if (Checking || Paused) {
                _pending = true;

                return;
            }

            do {
                _pending = false;
                using (var check = CancellationTokenSource.CreateLinkedTokenSource(Lifetime)) {
                    _check = check;
                    Changed?.Invoke();

                    try {

                        await LoadAsync(check.Token, stop: false);

                    } catch (Exception) when (check.IsCancellationRequested) {

                        return;

                    } catch (Exception) {

                        Error = "Couldn’t check for files. Retrying automatically…";

                    } finally {

                        if (_check == check) {
                            _check = null;
                            _retryAt = _events.Offline || Error != null ? DateTimeOffset.UtcNow.AddSeconds(10) : (DateTimeOffset?)null;
                            Changed?.Invoke();
                        }
                    }
                }
            } while (_pending && !Paused && !Stopping && !_suspended && !Lifetime.IsCancellationRequested);
        }

        private async Task LoadAsync(CancellationToken token, bool stop) {

            var readable = true;

            try {

                if (stop) {
                    readable = await _session.StopAsync(token);
                    EndWrites();
                } else if (Active) {
                    readable = await _session.CheckAsync(token);
                }

            } catch (Exception error) when (TransferControl.Ended(error)) {

                // The invitation may close before either request arrives. Still check for a final upload.
                token.ThrowIfCancellationRequested();
                EndWrites();
            }

            IReadOnlyList<ReceivedFile> files = Array.Empty<ReceivedFile>();
            if (readable) {
                try {

                    var listing = await Downloads.FilesAsync(token);
                    var now = Downloads.Now;
                    listing.RemoveAll(file => file.Expires <= now);
                    files = listing;

                } catch (UploadError error) when (error.Status == 404) {
                    // A transfer can disappear between the status and the listing.
                }
            }

            token.ThrowIfCancellationRequested();
            Error = null;
            _received |= files.Count > 0;
            ReplaceFiles(files);
        }

        private void ReplaceFiles(IReadOnlyList<ReceivedFile> files) {

            // Burn changes need a new snapshot but leave the index and expiry schedule intact.
            var burnChanged = false;
            var first = 0;
            while (first < Files.Count && first < files.Count && Files[first].SameVersion(files[first])) {
                burnChanged |= Files[first].Burn != files[first].Burn;
                first++;
            }

            if (first < Files.Count) {
                // A replacement, removal or reorder can also change the earliest expiry.
                first = 0;
                _current.Clear();
                _nextExpiry = DateTimeOffset.MaxValue;
            } else if (first == files.Count && !burnChanged) {
                return;
            }

            for (var i = first; i < files.Count; i++) {
                var file = files[i];
                _current.Add(file.FileId, i);
                if (file.Expires < _nextExpiry) {
                    _nextExpiry = file.Expires;
                }
            }

            Files = files;
        }

        internal async Task<bool> StopAsync() {

            if (Stopping || Checking && !Active || Lifetime.IsCancellationRequested) {
                return false;
            }

            if (!Active) {
                return true;
            }

            Stopping = true;
            _events.Stop();
            CancelCheck();
            Changed?.Invoke();

            try {

                await LoadAsync(Lifetime, stop: true);

                return true;

            } catch (Exception) {

                Error = Active ? "Couldn’t close the invitation. Try again."
                    : "Couldn’t check for the last files. Retrying automatically…";
                _retryAt = DateTimeOffset.UtcNow.AddSeconds(10);

                return false;

            } finally {

                Stopping = false;
                Changed?.Invoke();
                Watch();
            }
        }

        internal void Tick(DateTimeOffset utcNow) {

            if (Lifetime.IsCancellationRequested || Downloads == null || Stopping) {
                return;
            }

            if (_session.HasGrant && !Active) {
                End();
                _ = RefreshAsync();
            } else if (!_suspended && !Paused && !Checking && utcNow >= _retryAt && utcNow >= _session.RetryAfter) {
                // HTTP checks keep the list current if live updates cannot reconnect.
                _retryAt = null;
                _ = RefreshAsync();
            }

            var now = Downloads.Now;

            if (Paused || now < _nextExpiry) {
                return;
            }

            ReplaceFiles(Files.Where(file => file.Expires > now).ToList());
            Changed?.Invoke();
        }

        private void CancelCheck() {

            _pending = false;
            var check = _check;
            _check = null;
            check?.Cancel();
        }

        private void End() {

            CancelCheck();
            EndWrites();
            Changed?.Invoke();
        }

        private void EndWrites() {

            _session?.Forget();
            _events.Stop();
            _retryAt = null;
        }

        private static async Task CloseQuietlyAsync(ReceiveSession session) {

            try {

                await session.StopAsync(CancellationToken.None);

            } catch (Exception) {
                // The server also expires the invitation independently of the app.
            } finally {

                session.Forget();
            }
        }

        public void Dispose() {

            if (Lifetime.IsCancellationRequested) {
                return;
            }

            Changed = null;
            _events.Stop();
            CancelCheck();

            if (Active && !Stopping) {
                _ = CloseQuietlyAsync(_session);
                _session.Forget();
            }

            _lifetime.Cancel();
        }
    }
}
