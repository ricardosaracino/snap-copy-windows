using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Storage;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.Web.Http;
using SelectedFile = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

namespace SnapCopy {
    internal sealed class Transfer {

        private readonly TransferApi _api;
        private readonly SecureTransfer _secure;
        private readonly ShareOperation _operation;
        private readonly UploadQueue _uploads = new UploadQueue();
        private readonly ObservableCollection<FileError> _failures = new ObservableCollection<FileError>();
        private readonly DispatcherTimer _timer = new DispatcherTimer();
        private readonly CopyLinkFeedback _copyLink;
        private Dictionary<Guid, DateTimeOffset> _expiry = new Dictionary<Guid, DateTimeOffset>();
        private string _encryptedName;
        private string _transferError;
        private CancellationTokenSource _request;
        private TransferProgress _progress;
        private bool _closed;

        internal ShareView View { get; } = new ShareView();

        internal Transfer(ShareOperation operation, SecureTransfer secure) {

            _operation = operation;
            _secure = secure;
            _api = new TransferApi(secure?.Id ?? Guid.NewGuid(), secure != null);
            _copyLink = new CopyLinkFeedback(View.CopyLinkButton);
            _timer.Tick += OnDeadline;
            View.PauseButton.Click += OnPauseClicked;
            View.CancelUploadButton.Click += OnCancelUpload;
            View.Unloaded += (s, e) => {
                _closed = true;
                _timer.Stop();
                _copyLink.Stop();
                _request?.Cancel();

                if (_request == null) {
                    Release();
                }
            };

            View.CancelButton.Click += OnDismiss;
            View.DoneButton.Click += OnDismiss;
            View.Header.SetMode(secure == null ? TransferMode.SendStandard : TransferMode.SendSecure);
            View.Header.IsEnabled = operation == null;
            View.Header.Requested += OnNavigate;
            View.CopyLinkButton.Click += async (s, e) => {

                try {

                    if (_api.GetAvailability(_expiry, _api.Now).Count == 0) {
                        await RefreshAsync();

                        return;
                    }

                    var content = new DataPackage();

                    content.SetText(_api.Link);
                    Clipboard.SetContent(content);
                    Clipboard.Flush();
                    _copyLink.Show();
                    SetError(null);

                } catch (Exception) {

                    _copyLink.Stop();
                    View.CopyLinkButton.Content = "Try again";
                    SetError("Couldn’t copy the link. Please try again.");
                }
            };
        }

        private async void OnNavigate(TransferMode target) {

            try {

                var uploading = View.UploadActions.Visibility == Visibility.Visible;
                if ((uploading || View.ShareContent.Visibility == Visibility.Visible) &&
                    !await UploadPrivacy.ConfirmLeaveTransferAsync(uploading)) {
                    return;
                }

                if (_closed || _operation != null) {
                    return;
                }

                var preview = App.CreatePreview();
                if (target != TransferMode.Home) {
                    await preview.SwitchAsync(target);
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, SetError);
            }
        }

        private async void OnDismiss(object sender, RoutedEventArgs args) {

            try {

                if (_operation != null) {
                    _operation.ReportCompleted();
                } else if (!await ApplicationView.GetForCurrentView().TryConsolidateAsync()) {
                    SetError("Close this window to finish.");
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, message =>
                    SetError("Couldn’t close the transfer. Close this window to finish. " + message));
            }
        }

        private void OnPauseClicked(object sender, RoutedEventArgs args) {

            SetError(null);
            if (_uploads.Paused) {
                _uploads.Resume();
                VisualStateManager.GoToState(View, "TransferStatus", false);
                SetStatus("Resuming upload…");
            } else {
                _uploads.Pause();
                VisualStateManager.GoToState(View, "UploadPaused", false);
                SetStatus(_progress.Summary);
            }
        }

        private async void OnCancelUpload(object sender, RoutedEventArgs args) {

            try {

                if (_closed || _request == null || !View.CancelUploadButton.IsEnabled) {
                    return;
                }

                var finished = _request.Token;
                View.CancelUploadButton.IsEnabled = false;
                var close = await UploadPrivacy.ConfirmCancelUploadAsync(_progress, finished);

                if (finished.IsCancellationRequested) {
                    return;
                }

                if (!close) {
                    View.CancelUploadButton.IsEnabled = true;

                    return;
                }

                View.PauseButton.IsEnabled = false;
                _request.Cancel();

            } catch (Exception error) {

                View.CancelUploadButton.IsEnabled = true;
                ActivationError.Report(error, null, SetError);
            }
        }

        internal async Task UploadAsync(IReadOnlyList<SelectedFile> files, double totalBytes) {

            if (_api.Secure) {
                View.UploadIcon.Template = (ControlTemplate)Application.Current.Resources["SecureUploadIcon"];
            }

            SetStatus("Preparing transfer…");
            _progress = new TransferProgress(files.Count, totalBytes, value => {
                View.UploadProgress.Value = value;
                View.Percentage.Text = $"{value}%";
            });
            _progress.ResetAttempt();

            bool canceled;

            using (_request = new CancellationTokenSource()) {
                try {

                    await _uploads.RunAsync(files.Count,
                        (index, token) => UploadFileAsync(files[index], index + 1, token),
                        _progress.ResetAttempt, _request.Token);

                } catch (OperationCanceledException) when (_request.IsCancellationRequested) {

                    // The window closed. Release the transfer after clearing the active request.

                } catch (Exception error) {

                    _transferError = error.Message;

                    if (error is UploadError apiError && (apiError.Unavailable || apiError.Rejected)) {
                        _api.Forget();
                    }

                } finally {

                    canceled = _request.IsCancellationRequested;

                    // Dismiss any open confirmation before reusing _request for the results.
                    _request.Cancel();
                    _request = null;
                }
            }

            if (_closed || canceled) {
                Release();

                if (_closed) {
                    return;
                }

                _closed = true;

                if (_operation != null) {
                    _operation.ReportCompleted();
                } else {
                    Application.Current.Exit();
                }

                return;
            }

            _api.FinishUploads();
            View.UploadActions.Visibility = View.UploadProgress.Visibility = View.Percentage.Visibility = Visibility.Collapsed;
            _secure?.Dispose();
            await RefreshAsync();
        }

        private async Task UploadFileAsync(SelectedFile file, int number, CancellationToken cancellation) {

            var rejection = TransferSettings.Rejection(file.Name, file.Size, _api.Secure, TransferSettings.Current);

            if (rejection == null) {
                if (!_api.Ready) {
                    // Pausing must not interrupt issuance of the original transfer grant.
                    var setup = await UploadRetry.RunAsync(_ => _api.InitializeAsync(_secure, _request.Token),
                        shouldRetry: UploadError.CanRetry);

                    if (setup != null) {
                        throw setup;
                    }
                }

                cancellation.ThrowIfCancellationRequested();
                var error = await SendFileAsync(file, number, cancellation);
                _encryptedName = null;

                switch (error) {
                    case null:
                        _progress.Confirm(file.Size);

                        if (_uploads.Paused) {
                            SetStatus(_progress.Summary);
                        }

                        return;
                    case UploadError upload when upload.Rejected:
                        rejection = upload.Message;
                        break;
                    case UploadError unavailable when unavailable.Unavailable:
                        throw unavailable;
                    default:
                        ReportFailure(file.Name, error.Message);

                        return;
                }
            }

            _progress.Reject(file.Size);
            ReportFailure(file.Name, rejection);
        }

        private async Task<Exception> SendFileAsync(SelectedFile selected, int number, CancellationToken cancellation) {

            var staged = _secure == null ? null : new SecureUpload();

            try {

                if (staged != null) {
                    await PrepareUploadAsync(selected, number, cancellation, staged);
                }

                return await UploadWithProgressAsync(selected, number, staged, cancellation);

            } catch (Exception error) {

                cancellation.ThrowIfCancellationRequested();

                return error;

            } finally {

                if (staged != null) {
                    await staged.ClearAsync();
                }
            }
        }

        private Task PrepareUploadAsync(SelectedFile selected, int number, CancellationToken cancellation,
            SecureUpload staged) {

            // An interrupted upload must keep the same encrypted filename when it resumes.
            _encryptedName = _encryptedName ?? _secure.EncryptName(selected.Name);
            SetStatus($"Encrypting {number} of {_progress.Total} · {selected.Name}");
            var folder = ApplicationData.Current.TemporaryFolder;

            return Task.Run(() => staged.PrepareAsync(_secure, selected.File, _encryptedName, folder, cancellation),
                cancellation);
        }

        private Task<Exception> UploadWithProgressAsync(SelectedFile selected, int number, SecureUpload staged,
            CancellationToken cancellation) {

            return UploadRetry.RunAsync(async attempt => {

                cancellation.ThrowIfCancellationRequested();
                SetStatus(attempt == 0 ? $"Uploading {number} of {_progress.Total} · {selected.Name}"
                    : $"Retrying {selected.Name} · retry 1 of 1");

                var updates = new Progress<HttpProgress>();
                updates.ProgressChanged += OnProgress;

                try {

                    await _api.UploadAsync(selected.File, staged, cancellation, updates);

                } finally {

                    // Ignore queued callbacks once this attempt ends, including on retry or cancellation.
                    updates.ProgressChanged -= OnProgress;
                }

            }, _progress.ResetAttempt, UploadError.CanRetry);

            void OnProgress(object sender, HttpProgress update) {

                if (!cancellation.IsCancellationRequested) {
                    _progress.Report(selected.Size, update.BytesSent, update.TotalBytesToSend);
                }
            }
        }

        private async Task RefreshAsync() {

            if (_closed || _request != null) {
                return;
            }

            if (!_api.Ready || !_api.HasUploads) {
                Release();
                ShowResult();

                return;
            }

            HideResult();
            string issue = null;

            using (_request = new CancellationTokenSource()) {
                try {

                    if (_api.Deadline <= _api.Now) {
                        await _api.CheckAsync(_request.Token);
                    }

                    SetStatus("Checking file availability…");
                    var error = await UploadRetry.RunAsync(async _ => {
                        _expiry = await _api.ListAsync(_request.Token);
                    }, shouldRetry: UploadError.CanRetry);

                    if (error != null) {
                        throw error;
                    }

                } catch (Exception error) {

                    _expiry.Clear();

                    if (error is UploadError api && api.Unavailable) {
                        _api.Forget();
                        issue = error.Message;
                    } else {
                        issue = "Couldn’t verify available files. " + error.Message;
                    }

                } finally {

                    _request = null;
                }
            }

            if (_closed) {
                Release();

                return;
            }

            ShowResult(issue);
        }

        private void Release() {

            _timer.Stop();
            _secure?.Dispose();
            _api.Forget();
        }

        private void HideResult() {

            _timer.Stop();
            _copyLink.Stop();
            View.Header.IsEnabled = false;
            View.DoneButton.Visibility = Visibility.Collapsed;
            View.ShareContent.Visibility = Visibility.Collapsed;
        }

        private void SetError(string message) {

            View.Errors.Show(message ?? _transferError, _failures.Count > 0 ? _failures : null);
            var error = View.Errors.Visibility == Visibility.Visible;
            var resources = Application.Current.Resources;
            View.UploadActions.Margin = View.LinkActions.Margin = error
                ? ErrorSection.ActionMargin : (Thickness)resources["ScreenActionMargin"];
            View.Subtitle.Margin = (Thickness)resources[error ? "TransferSectionMargin" : "ScreenSubtitleMargin"];
        }

        private void SetStatus(string message) {

            View.Status.Text = message ?? "";
            View.StatusRow.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ReportFailure(string name, string reason) {

            _failures.Add(new FileError(name, reason));
            SetError(null);
        }

        private void ShowResult(string issue = null) {

            var now = _api.Now;
            var (count, next) = _api.GetAvailability(_expiry, now);
            var ready = count > 0;
            var uploaded = _progress.Uploaded > 0;
            var updatingLink = ready && View.ShareContent.Visibility == Visibility.Visible;

            VisualStateManager.GoToState(View, ready ? "ReadyToShare" : "TransferFailed", false);
            View.Heading.Text = ready ? "Ready to share" : issue != null ? "Check transfer" :
                uploaded ? "Files unavailable" : "No files shared";
            View.Subtitle.Text = ready
                ? $"{count} {(count == 1 ? "file" : "files")} available. " +
                    (_api.Secure ? "Send the key separately." : "Scan the QR code to download.")
                : "";

            if (!ready && issue == null && _transferError == null && _failures.Count == 0) {
                issue = uploaded ? "Share the original files again to create a new link." : "Choose files and try again.";
            }

            SetError(issue);
            View.Subtitle.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            View.UploadIcon.Visibility = Visibility.Collapsed;
            View.StateIcon.Glyph = ready ? "\uE73E" : "\uE7BA";
            View.StateIcon.Visibility = Visibility.Visible;
            SetStatus(null);
            View.ShareContent.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            View.Header.IsEnabled = _operation == null;
            View.DoneButton.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;

            if (!ready) {
                _copyLink.Stop();
            } else if (!updatingLink) {
                View.CopyLinkButton.Content = _copyLink.Label;

                try {

                    if (View.QrHost.Child == null) {
                        View.QrHost.Child = TransferQr.Create(_api.Link);
                    }

                } catch (Exception) {

                    View.QrSection.Visibility = Visibility.Collapsed;
                }
            }

            if (ready && View.QrSection.Visibility == Visibility.Collapsed) {
                SetError("Couldn’t display the QR code.");
                View.Subtitle.Text = _api.Secure ? "Copy the link and send the key separately." : "Copy the link to share.";
            }

            if (_api.Ready && issue == null && next > now) {
                _timer.Interval = next - now + TimeSpan.FromMilliseconds(50);
                _timer.Start();
            }

            if (!updatingLink) {
                (ready ? View.CopyLinkButton : View.DoneButton).Focus(FocusState.Programmatic);
            }
        }

        private async void OnDeadline(object sender, object args) {

            try {

                _timer.Stop();

                if (_closed || _request != null) {
                    return;
                }

                if (_api.Now >= _api.Deadline) {
                    await RefreshAsync();
                } else {
                    ShowResult();
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, SetError);
            }
        }
    }
}
