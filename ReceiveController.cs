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
        private CancellationTokenSource _watch;
        private CancellationTokenSource _check;
        private bool _pending;
        private bool _debouncing;
        private int _generation;
        private bool _offline;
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

        internal bool IsCurrent(ReceivedFile file) => !Lifetime.IsCancellationRequested &&
            _current.TryGetValue(file.FileId, out var index) && Files[index].Matches(file);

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
                _ = WatchAsync();
            }
        }

        internal void Suspend() {

            _suspended = true;
            StopWatching();
        }

        internal void Resume() {

            if (!_suspended || Lifetime.IsCancellationRequested) {
                return;
            }

            _suspended = false;
            Tick(DateTimeOffset.UtcNow);

            if (Active) {
                _ = WatchAsync();
            } else if (Downloads != null && !Checking) {
                _ = RefreshAsync();
            }
        }

        private async Task WatchAsync() {

            if (!Active || _suspended || _watch != null || Lifetime.IsCancellationRequested) {
                return;
            }

            var watch = new CancellationTokenSource();
            _watch = watch;
            var generation = ++_generation;
            var listener = new Progress<ReceiveEvent>(change => {
                if (generation != _generation || Stopping) {
                    return;
                }

                if (_offline && change == ReceiveEvent.Offline) {
                    return;
                }

                _offline = change == ReceiveEvent.Offline;

                if (change == ReceiveEvent.Ended) {
                    End();
                }

                _ = change == ReceiveEvent.Changed ? QueueRefreshAsync(generation) : RefreshAsync();
            });

            try {

                await TransferEvents.WatchAsync(_session, listener, watch.Token);

            } catch (OperationCanceledException) when (watch.IsCancellationRequested) {
                // A hidden or replaced view no longer needs a subscription.
            } catch (Exception) {

                if (_watch == watch) {
                    _offline = true;
                    _ = RefreshAsync();
                }

            } finally {

                if (_watch == watch) {
                    _watch = null;
                }

                watch.Dispose();
            }
        }

        private void StopWatching() {

            _generation++;
            var watch = _watch;
            _watch = null;
            watch?.Cancel();
        }

        private async Task QueueRefreshAsync(int generation) {

            if (_debouncing) {
                return;
            }

            _debouncing = true;
            try {

                await Task.Delay(200, Lifetime);

            } catch (OperationCanceledException) {

                return;

            } finally {

                _debouncing = false;
            }

            if (generation == _generation) {
                await RefreshAsync();
            }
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
                            _retryAt = _offline || Error != null ? DateTimeOffset.UtcNow.AddSeconds(10) : (DateTimeOffset?)null;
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

            } catch (Exception error) when (ReceiveSession.Ended(error)) {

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

            // A refresh usually repeats the same list or appends new arrivals.
            var first = 0;
            while (first < Files.Count && first < files.Count && Files[first].Matches(files[first])) {
                first++;
            }

            if (first < Files.Count) {
                // A replacement, removal or reorder can also change the earliest expiry.
                first = 0;
                _current.Clear();
                _nextExpiry = DateTimeOffset.MaxValue;
            } else if (first == files.Count) {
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
            CancelCheck();
            Changed?.Invoke();

            try {

                await LoadAsync(Lifetime, stop: true);

                return true;

            } catch (Exception) {

                Error = Active ? "Couldn’t close the invitation. Try again."
                    : "Couldn’t check for the last files. Retrying automatically…";
                _retryAt = DateTimeOffset.UtcNow.AddSeconds(10);

                if (Active) {
                    _ = WatchAsync();
                }

                return false;

            } finally {

                Stopping = false;
                Changed?.Invoke();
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
            StopWatching();
            _offline = false;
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
            StopWatching();
            CancelCheck();

            if (Active && !Stopping) {
                _ = CloseQuietlyAsync(_session);
                _session.Forget();
            }

            _lifetime.Cancel();
        }
    }
}
