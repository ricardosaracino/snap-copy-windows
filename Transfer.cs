using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Web.Http;
using SelectedFile = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

namespace SnapCopy {
    // A sender session owns one link, one key and the same rows for every approved batch.
    internal sealed class Transfer {

        private enum FileEdit {
            EnableBurn,
            DisableBurn,
            DeleteFile,
            DeleteAll
        }

        private readonly TransferApi _api;
        private readonly SecureTransfer _secure;
        private readonly StorageFolder _stagingFolder;
        private readonly FileSelection<StorageFile> _selection;
        private readonly TransferEvents _events = new TransferEvents();
        private readonly UploadQueue _uploads = new UploadQueue();
        private readonly Queue<(SharedFile[] Files, FileEdit Action)> _edits = new Queue<(SharedFile[], FileEdit)>();
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly Dictionary<Guid, SelectedFile> _uploaded = new Dictionary<Guid, SelectedFile>();
        private Dictionary<Guid, DateTimeOffset> _expiry = new Dictionary<Guid, DateTimeOffset>();
        private CancellationTokenSource _batch;
        private CancellationTokenSource _timer;
        private Task _work = Task.CompletedTask;
        private SelectedFile _current;
        private string _encryptedName;
        private bool _refreshPending;
        private bool _visible;
        private bool _closed;

        internal event Action Changed;
        internal event Action<int> ProgressChanged;
        internal TransferProgress Progress { get; private set; }
        internal bool Uploading => _batch != null;
        internal bool Paused => _uploads.Paused;
        internal bool DeletingAll { get; private set; }
        internal bool Editing => DeletingAll || _uploaded.Values.Any(file => file.Remote.Busy);
        internal bool Ended { get; private set; }
        internal string Error { get; private set; }
        internal CancellationToken BatchFinished => _batch?.Token ?? new CancellationToken(true);
        internal bool CanShare => !_closed && !DeletingAll && _api.GetAvailability(_expiry, _api.Now).Count > 0;
        internal string Link => CanShare ? _api.Link : null;
        internal bool HasLink => _api.Ready;
        internal int Failed => _selection.Files.Count(file => file.Phase == UploadPhase.Failed);

        internal (string Uploads, string Failures, string Receipts) Summary {
            get {
                var burned = _api.Burned;
                var transferred = _uploaded.Values.Count(file => file.Remote.Transferred) + burned;
                return TransferProgress.ResultSummary(_uploaded.Count + burned, _selection.Count + burned, Failed, transferred, burned);
            }
        }

        internal Transfer(FileSelection<StorageFile> selection, SecureTransfer secure, StorageFolder stagingFolder,
            HttpClient client = null) {

            _selection = selection;
            _secure = secure;
            _stagingFolder = stagingFolder;
            _api = new TransferApi(secure?.Id ?? Guid.NewGuid(), secure != null, client);
        }

        internal Task AddAsync(IReadOnlyList<SelectedFile> files) {

            if (_closed || Ended || DeletingAll) {
                throw new InvalidOperationException("Start a new transfer before adding files.");
            }

            foreach (var file in files) {
                _selection.TryAdd(file);
            }

            return ScheduleAsync();
        }

        internal void TogglePause() {

            if (!Uploading || _batch.IsCancellationRequested) {
                return;
            }

            if (Paused) {
                _uploads.Resume();
            } else {
                _uploads.Pause();
                if (_current?.Remote == null) {
                    _current?.SetPhase(UploadPhase.Paused);
                }
            }

            Notify();
        }

        internal void CancelUpload() => _batch?.Cancel();

        internal Task SetBurnAsync(IEnumerable<SelectedFile> files, bool enabled) {

            var published = new List<SharedFile>();
            foreach (var file in files) {
                if (!file.CanChange || file.Burn == enabled) {
                    continue;
                }

                if (file.Remote == null) {
                    file.Burn = enabled;
                } else {
                    published.Add(file.Remote);
                }
            }

            return QueueEditAsync(published.ToArray(), enabled ? FileEdit.EnableBurn : FileEdit.DisableBurn);
        }

        internal Task RemoveAsync(SelectedFile file) {

            if (!file.CanRemove || !_selection.Contains(file)) {
                return Task.CompletedTask;
            }

            if (file.Remote != null) {
                return QueueEditAsync(new[] { file.Remote }, FileEdit.DeleteFile);
            }

            _selection.Remove(file);
            Notify();

            return Task.CompletedTask;
        }

        internal Task DeleteAllAsync() {

            if (!HasLink || Uploading || Editing) {
                return Task.CompletedTask;
            }

            DeletingAll = true;

            return QueueEditAsync(_uploaded.Values.Select(file => file.Remote).ToArray(), FileEdit.DeleteAll);
        }

        private Task QueueEditAsync(SharedFile[] files, FileEdit action) {

            if (_closed || Ended || (files.Length == 0 && action != FileEdit.DeleteAll)) {
                Notify();

                return Task.CompletedTask;
            }

            foreach (var file in files) {
                file.SetBusy(true);
            }

            _edits.Enqueue((files, action));
            Notify();

            return ScheduleAsync();
        }

        internal Task RefreshAsync() {

            _refreshPending = true;

            return ScheduleAsync();
        }

        // Serialize uploads, edits and snapshots. An event during a request needs only one follow-up read.
        private Task ScheduleAsync() {

            if (!_closed && !Ended && _work.IsCompleted) {
                _work = RunAsync();
            } else if (_edits.Count > 0 || _refreshPending) {
                _uploads.SignalWhilePaused();
            }

            return _work;
        }

        private async Task RunAsync() {

            await Task.Yield();
            StopTimer();

            try {

                while (!_closed && !Ended) {
                    if (_edits.Count > 0 || _refreshPending) {
                        await ApplyChangesAsync();
                    } else {
                        var pending = _selection.Files.Where(file => file.Phase == UploadPhase.Pending).ToArray();
                        if (pending.Length == 0) {
                            break;
                        }

                        await UploadAsync(pending);
                    }

                    Notify();
                }

            } catch (OperationCanceledException) when (_closed) {

                // Closing a view cancels its work before the key is released.

            } catch (Exception error) {

                Error = error.Message;

            } finally {

                if (!_closed) {
                    WatchReceipts();
                    Notify();
                }
            }
        }

        private async Task ApplyChangesAsync() {

            while (!_closed && !Ended && _edits.Count > 0) {
                var edit = _edits.Dequeue();
                await ApplyEditAsync(edit.Files, edit.Action, _lifetime.Token);
            }

            if (!_closed && !Ended && _refreshPending) {
                _refreshPending = false;
                await ReadStatusAsync(_lifetime.Token);
            }
        }

        private async Task UploadAsync(SelectedFile[] files) {

            Error = null;
            Progress = new TransferProgress(files.Length, files.Sum(file => (double)file.Size), value => ProgressChanged?.Invoke(value));

            using (_batch = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token)) {
                Notify();
                Progress.ResetAttempt();

                try {

                    if (_api.Ready) {
                        _api.BeginUploads();
                    } else {
                        // Pausing a file must not interrupt issuance of the original grant.
                        var setup = await UploadRetry.RunAsync(_ => _api.InitializeAsync(_secure, _batch.Token),
                            shouldRetry: UploadError.CanRetry);
                        if (setup != null) {
                            throw setup;
                        }
                    }

                    await _uploads.RunAsync(files.Length, (index, token) => UploadFileAsync(files[index], index < files.Length - 1, token),
                        Progress.ResetAttempt, _batch.Token, ProcessSenderChangesAsync);

                } catch (OperationCanceledException) when (_batch.IsCancellationRequested) {

                    if (!_closed) {
                        foreach (var file in _selection.Snapshot().Where(file => file.Remote == null && file.Phase != UploadPhase.Failed)) {
                            _selection.Remove(file);
                        }
                    }

                } catch (Exception error) {

                    foreach (var file in files.Where(file => file.Remote == null && file.Phase != UploadPhase.Failed)) {
                        file.SetPhase(UploadPhase.Failed, error.Message);
                    }

                    if (TransferControl.Ended(error) || _api.Ready && _api.Now >= _api.Deadline) {
                        End("This transfer has ended.");
                    }

                } finally {

                    _current = null;
                    _encryptedName = null;
                    _uploads.Resume();
                    _api.FinishUploads();
                    _batch.Cancel();
                    _batch = null;
                    _refreshPending = _api.HasUploads;
                }
            }
        }

        private async Task UploadFileAsync(SelectedFile file, bool moreFiles, CancellationToken cancellation) {

            // A queued file may have been removed while the previous one was uploading.
            if (!_selection.Contains(file)) {
                Progress.Reject(file.Size);

                return;
            }

            _current = file;
            var rejection = TransferSettings.Rejection(file.Name, file.Size, _api.Secure, TransferSettings.Current);
            if (rejection == null) {
                var error = await SendFileAsync(file, cancellation);
                _encryptedName = null;

                switch (error) {
                    case null:
                        Progress.Confirm(file.Size);
                        break;
                    case UploadError upload when upload.Unavailable:
                        throw upload;
                    default:
                        rejection = error.Message;
                        break;
                }
            }

            if (rejection != null) {
                file.SetPhase(UploadPhase.Failed, rejection);
                Progress.Reject(file.Size);
            }

            _current = null;
            Notify();

            // Let the sender share the first available file while the rest of a long batch uploads.
            if (moreFiles && file.Remote != null && _uploaded.Count == 1) {
                _refreshPending = true;
            }

            await ProcessSenderChangesAsync();
        }

        private async Task ProcessSenderChangesAsync() {

            // Wait for the active file to finish or pause before changing a shared copy.
            var processing = _edits.Count > 0 || _refreshPending;
            if (processing) {
                _api.FinishUploads();
                await ApplyChangesAsync();
                if (Ended || _closed) {
                    _batch.Cancel();

                    return;
                }

                _api.BeginUploads();
                Notify();
            }

            if ((processing || Paused) && !_closed) {
                WatchReceipts();
            }
        }

        private async Task<Exception> SendFileAsync(SelectedFile selected, CancellationToken cancellation) {

            var staged = _secure == null ? null : new SecureUpload();

            try {

                if (staged != null) {
                    await PrepareUploadAsync(selected, cancellation, staged);
                }

                return await UploadWithProgressAsync(selected, staged, cancellation);

            } catch (Exception error) {

                cancellation.ThrowIfCancellationRequested();

                return error;

            } finally {

                if (staged != null) {
                    await staged.ClearAsync();
                }
            }
        }

        private Task PrepareUploadAsync(SelectedFile selected, CancellationToken cancellation,
            SecureUpload staged) {

            // An interrupted upload must keep the same encrypted filename when it resumes.
            _encryptedName = _encryptedName ?? _secure.EncryptName(selected.Name);
            selected.SetPhase(UploadPhase.Encrypting);
            Notify();

            return Task.Run(() => staged.PrepareAsync(_secure, selected.File, _encryptedName, _stagingFolder, cancellation),
                cancellation);
        }

        private Task<Exception> UploadWithProgressAsync(SelectedFile selected, SecureUpload staged,
            CancellationToken cancellation) {

            return UploadRetry.RunAsync(async attempt => {

                cancellation.ThrowIfCancellationRequested();
                selected.SetPhase(attempt == 0 ? UploadPhase.Uploading : UploadPhase.Retrying);
                Notify();

                var updates = new Progress<HttpProgress>();
                updates.ProgressChanged += OnProgress;

                try {

                    var id = await _api.UploadAsync(selected.File, staged, cancellation, updates, selected.Burn);
                    _uploaded.Add(id, selected);
                    selected.Publish(_api.PublishedFile(id));
                    // A flame can change after the request headers have already been sent.
                    if (selected.Burn != selected.Remote.Burn) {
                        _ = QueueEditAsync(new[] { selected.Remote }, selected.Burn ? FileEdit.EnableBurn : FileEdit.DisableBurn);
                    }

                } finally {

                    // Ignore queued callbacks once this attempt ends, including on retry or cancellation.
                    updates.ProgressChanged -= OnProgress;
                }

            }, Progress.ResetAttempt, UploadError.CanRetry);

            void OnProgress(object sender, HttpProgress update) {

                if (!cancellation.IsCancellationRequested) {
                    Progress.Report(selected.Size, update.BytesSent, update.TotalBytesToSend);
                }
            }
        }

        private async Task ApplyEditAsync(SharedFile[] files, FileEdit action, CancellationToken cancellation) {

            string error = null;

            try {

                switch (action) {
                    case FileEdit.DeleteAll:
                        await _api.DeleteTransferAsync(cancellation);
                        End(null);
                        break;
                    case FileEdit.DeleteFile:
                        var file = files[0];
                        await _api.DeleteFileAsync(file, cancellation);
                        RemovePublished(file.Id);
                        break;
                    case FileEdit.EnableBurn:
                    case FileEdit.DisableBurn:
                        await _api.SetBurnAsync(files, action == FileEdit.EnableBurn, cancellation);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(action));
                }

            } catch (Exception) when (!cancellation.IsCancellationRequested) {

                error = action == FileEdit.DeleteAll ? "Couldn’t delete all shared files. Try again."
                    : action == FileEdit.DeleteFile ? "Couldn’t delete the shared copy. Try again."
                    : "Couldn’t change the burn setting. The file may already be downloading.";

            } finally {

                var perFile = files.Length == 1 && action != FileEdit.DeleteAll;
                Error = perFile ? null : error;
                foreach (var file in files) {
                    file.SetBusy(false, perFile ? error : null);
                }

                DeletingAll = false;
                _refreshPending = _api.HasUploads;
            }
        }

        private void RemovePublished(Guid id) {

            if (!_uploaded.Remove(id, out var row)) {
                return;
            }

            _expiry.Remove(id);
            _selection.Remove(row);
        }

        private async Task ReadStatusAsync(CancellationToken cancellation) {

            if (!_api.Ready) {
                return;
            }

            if (_api.Now >= _api.Deadline) {
                End("This transfer has ended.");

                return;
            }

            if (!_api.HasUploads) {
                return;
            }

            var error = await UploadRetry.RunAsync(async _ => {
                _expiry = await _api.ReadStatusAsync(cancellation);
            }, shouldRetry: UploadError.CanRetry);

            if (error != null) {
                if (TransferControl.Ended(error) || _api.Now >= _api.Deadline) {
                    End("This transfer has ended.");
                } else {
                    Error = StatusUnavailable;
                }

                return;
            }

            if (Error == StatusUnavailable) {
                Error = null;
            }

            var now = _api.Now;
            foreach (var id in _uploaded.Keys.ToArray()) {
                if (!_expiry.TryGetValue(id, out var end) || end <= now) {
                    RemovePublished(id);
                }
            }
        }

        private const string StatusUnavailable = "Couldn’t verify transfer status. Retrying automatically…";

        internal void SetVisible(bool visible) {

            _visible = visible;
            if (!visible) {
                _events.Stop();
                StopTimer();
            } else if (HasLink) {
                _ = RefreshAsync();
            }
        }

        private void WatchReceipts() {

            StopTimer();
            if (!_visible || !_api.Ready || Ended) {
                return;
            }

            if (_api.HasUploads) {
                _events.Start(_api.ReceiptTicketAsync, change => _ = RefreshAsync());
            } else {
                _events.Stop();
            }

            var now = _api.Now;
            var interval = _api.GetAvailability(_expiry, now).NextCheck - now;
            if ((_events.Offline || Error == StatusUnavailable) && interval > TimeSpan.FromSeconds(10)) {
                interval = TimeSpan.FromSeconds(10);
            }

            _timer = new CancellationTokenSource();
            _ = RefreshAfterAsync(interval, _timer.Token);
        }

        private async Task RefreshAfterAsync(TimeSpan interval, CancellationToken cancellation) {

            try {

                await Task.Delay(interval < TimeSpan.FromMilliseconds(50) ? TimeSpan.FromMilliseconds(50) : interval, cancellation);
                if (!cancellation.IsCancellationRequested) {
                    await RefreshAsync();
                }

            } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                // A new request, minimizing or closing supersedes the scheduled refresh.
            }
        }

        private void StopTimer() {

            _timer?.Cancel();
            _timer?.Dispose();
            _timer = null;
        }

        private void Notify() {

            if (!_closed) {
                Changed?.Invoke();
            }
        }

        private void End(string error) {

            Ended = true;
            Error = error;
            _events.Stop();
            StopTimer();
            _edits.Clear();
            _expiry.Clear();
            _uploaded.Clear();
            _selection.Clear();
            _api.Forget();
        }

        internal async Task CloseAsync() {

            if (_closed) {
                return;
            }

            _closed = true;
            _events.Stop();
            StopTimer();
            _lifetime.Cancel();

            try {

                await _work;

            } finally {

                _api.Forget();
                _secure?.Dispose();
                _lifetime.Dispose();
            }
        }
    }
}
