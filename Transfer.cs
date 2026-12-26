using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using QRCoder;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Storage;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.Web.Http;
using SelectedFile = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

namespace SnapCopy {
    internal sealed class Transfer {

        private readonly TransferApi _api;
        private readonly SecureTransfer _secure;
        private readonly ShareOperation _operation;
        private readonly UploadQueue _uploads = new UploadQueue();
        private readonly HashSet<string> _saved = new HashSet<string>();
        private readonly List<string> _failures = new List<string>();
        private readonly DispatcherTimer _timer = new DispatcherTimer();
        private Dictionary<string, DateTimeOffset> _expiry = new Dictionary<string, DateTimeOffset>();
        private string _encryptedName;
        private CancellationTokenSource _request;
        private bool _closed;

        internal ShareView View { get; } = new ShareView();

        internal Transfer(ShareOperation operation, SecureTransfer secure) {

            _operation = operation;
            _secure = secure;
            _api = new TransferApi(secure?.Id ?? Guid.NewGuid(), secure != null);
            _timer.Tick += OnDeadline;
            View.StopButton.Click += (s, e) => {
                View.StopButton.IsEnabled = false;
                _uploads.Cancel();
            };
            View.Unloaded += (s, e) => {
                _closed = true;
                _timer.Stop();
                _request?.Cancel();

                if (_request == null) {
                    Release();
                }
            };

            View.DoneButton.Click += async (s, e) => {

                try {

                    if (_operation != null) {
                        _operation.ReportCompleted();
                    } else if (!await ApplicationView.GetForCurrentView().TryConsolidateAsync()) {
                        SetStatus("Close this window to finish.");
                    }

                } catch (Exception error) {

                    ActivationError.Report(error, null, message =>
                        SetStatus("Couldn’t close the transfer. Close this window to finish. " + message));
                }
            };

            View.CopyLinkButton.Click += async (s, e) => {

                try {

                    if (_api.GetAvailability(_saved, _expiry, _api.Now).Count == 0) {
                        await RefreshAsync();

                        return;
                    }

                    var content = new DataPackage();

                    content.SetText(View.ShareLink.Text);
                    Clipboard.SetContent(content);
                    Clipboard.Flush();
                    View.CopyLinkButton.Content = "Copied!";

                } catch (Exception) {

                    View.CopyLinkButton.Content = "Try Again";
                    SetStatus("Couldn’t copy the link. Select the share link to copy it manually.");
                }
            };
        }

        internal async Task UploadAsync(IReadOnlyList<SelectedFile> files, double totalBytes) {

            View.Heading.Text = _api.Secure ? "Secure Copy" : "Uploading files";
            View.StateIcon.Glyph = _api.Secure ? "\uE72E" : "\uE898";
            SetStatus("Preparing transfer…");
            var progress = new TransferProgress(files.Count, totalBytes, value => {
                View.UploadProgress.Value = value;
                View.Percentage.Text = $"{value}%";
            });
            progress.ResetAttempt();

            var canceled = false;

            using (_request = new CancellationTokenSource()) {
                try {

                    canceled = !await _uploads.RunAsync(files.Count,
                        (index, token) => UploadFileAsync(files[index], index + 1, files.Count, progress, token),
                        async () => {
                            progress.ResetAttempt();
                            SetStatus("Upload paused.");
                            var resume = await UploadPrivacy.AskToContinueAsync(progress.Uploaded, files.Count);
                            View.StopButton.IsEnabled = resume;

                            return resume;
                        }, _request.Token);

                } catch (OperationCanceledException) when (_closed) {

                    // The window closed. Release the transfer after clearing the active request.

                } catch (Exception error) {

                    _failures.Add(error.Message);

                    if (error is UploadError apiError && (apiError.Unavailable || apiError.Rejected)) {
                        _api.Forget();
                    }

                } finally {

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
            View.StopButton.Visibility = View.UploadProgress.Visibility = View.Percentage.Visibility = Visibility.Collapsed;
            _secure?.Dispose();
            await RefreshAsync();
        }

        private async Task UploadFileAsync(SelectedFile file, int number, int total, TransferProgress progress,
            CancellationToken cancellation) {

            var rejection = TransferSettings.Rejection(file.Name, file.Size, _api.Secure, TransferSettings.Current);

            if (rejection == null) {
                if (!_api.Ready) {
                    // Keep the original grant if Cancel Upload is clicked while it is being issued.
                    var setup = await UploadRetry.RunAsync(_ => _api.InitializeAsync(_secure, _request.Token),
                        shouldRetry: UploadError.CanRetry);

                    if (setup != null) {
                        throw setup;
                    }
                }

                cancellation.ThrowIfCancellationRequested();
                var error = await SendFileAsync(file, number, total, progress, cancellation);
                _encryptedName = null;

                switch (error) {
                    case null:
                        progress.Confirm(file.Size);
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

            progress.Reject(file.Size);
            ReportFailure(file.Name, rejection);
        }

        private async Task<Exception> SendFileAsync(SelectedFile selected, int number, int total,
            TransferProgress progress, CancellationToken cancellation) {

            var staged = _secure == null ? null : new SecureUpload();

            try {

                if (staged != null) {
                    // Keep the same encrypted filename if this file is interrupted and continued.
                    _encryptedName = _encryptedName ?? _secure.EncryptName(selected.Name);
                    SetStatus($"Encrypting {number} of {total} · {selected.Name}");
                    var folder = ApplicationData.Current.TemporaryFolder;
                    await Task.Run(() => staged.PrepareAsync(_secure, selected.File, _encryptedName, folder, cancellation),
                        cancellation);
                }

                return await UploadWithProgressAsync(selected, number, total, progress, staged, cancellation);

            } catch (Exception error) {

                cancellation.ThrowIfCancellationRequested();

                return error;

            } finally {

                if (staged != null) {
                    await staged.ClearAsync();
                }
            }
        }

        private Task<Exception> UploadWithProgressAsync(SelectedFile selected, int number, int total,
            TransferProgress progress, SecureUpload staged, CancellationToken cancellation) {

            return UploadRetry.RunAsync(async attempt => {

                cancellation.ThrowIfCancellationRequested();
                SetStatus(attempt == 0 ? $"Uploading {number} of {total} · {selected.Name}"
                    : $"Retrying {selected.Name} · retry 1 of 1");

                var updates = new Progress<HttpProgress>();
                updates.ProgressChanged += OnProgress;

                try {

                    var receipt = await _api.UploadAsync(selected.File, staged, cancellation, updates);
                    _saved.Add(receipt);

                } finally {

                    // Ignore queued callbacks once this attempt ends, including on retry or cancellation.
                    updates.ProgressChanged -= OnProgress;
                }

            }, progress.ResetAttempt, UploadError.CanRetry);

            void OnProgress(object sender, HttpProgress update) {

                if (!cancellation.IsCancellationRequested) {
                    progress.Report(selected.Size, update.BytesSent, update.TotalBytesToSend);
                }
            }
        }

        private async Task RefreshAsync() {

            if (_closed || _request != null) {
                return;
            }

            if (!_api.Ready || _saved.Count == 0) {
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
            View.Actions.Visibility = Visibility.Collapsed;
            View.ShareContent.Visibility = Visibility.Collapsed;
        }

        private void SetStatus(string message) {

            View.Status.Text = message ?? "";
            View.StatusRow.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ReportFailure(string name, string reason) {

            // Show the latest warning during upload. Build the full report once when the batch finishes.
            var message = $"{name} · {reason}";
            _failures.Add(message);
            View.FailureDetails.Text = message;
            View.FailureDetails.Visibility = Visibility.Visible;
        }

        private void ShowResult(string issue = null) {

            var now = _api.Now;
            var (count, next) = _api.GetAvailability(_saved, _expiry, now);
            var ready = count > 0;
            var updatingLink = ready && View.ShareContent.Visibility == Visibility.Visible;

            VisualStateManager.GoToState(View, ready ? "ReadyToShare" : "TransferStatus", false);
            View.Heading.Text = ready ? "Ready to share" : issue != null ? "Check transfer" :
                _saved.Count > 0 ? "Files unavailable" : "No files shared";
            View.Subtitle.Text = ready
                ? $"{count} {(count == 1 ? "file" : "files")} available. " +
                    (_api.Secure ? "Send the key separately." : "Scan the QR code to download.")
                : string.Join("\n", issue == null ? _failures : _failures.Prepend(issue));

            if (!ready && View.Subtitle.Text.Length == 0 && _saved.Count > 0) {
                View.Subtitle.Text = "Share the original files again to create a new link.";
            }

            View.Subtitle.Visibility = View.Subtitle.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            View.Subtitle.IsTextSelectionEnabled = !ready;
            View.StateIcon.Glyph = ready ? "\uE73E" : "\uE7BA";
            SetStatus(null);
            View.Actions.Visibility = Visibility.Visible;
            View.CopyLinkButton.Visibility = View.ShareContent.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            View.CopyColumn.Width = ready ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            View.Actions.ColumnSpacing = ready ? 12 : 0;

            if (!ready) {
                View.FailureDetails.Visibility = Visibility.Collapsed;
            } else if (!updatingLink) {
                View.FailureDetails.Text = string.Join("\n", _failures);
                View.FailureDetails.Visibility = _failures.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                View.ShareLink.Text = _api.Link;
                View.CopyLinkButton.Content = "Copy Link";

                try {

                    if (View.QrHost.Child == null) {
                        View.QrHost.Child = CreateQr(_api.Link);
                    }

                } catch (Exception) {

                    View.QrSection.Visibility = Visibility.Collapsed;
                }
            }

            if (ready && View.QrSection.Visibility == Visibility.Collapsed) {
                View.Subtitle.Text = _api.Secure ? "Copy the link and send the key separately." : "Copy the link to share.";
            }

            if (_api.Ready && issue == null && next > now) {
                _timer.Interval = next - now + TimeSpan.FromMilliseconds(50);
                _timer.Start();
            }

            if (!updatingLink) {
                View.DoneButton.Focus(FocusState.Programmatic);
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

                ActivationError.Report(error, null, SetStatus);
            }
        }

        private static Image CreateQr(string link) {

            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M)) {
                const int scale = 6;
                var modules = data.ModuleMatrix;
                var size = modules.Count * scale;
                var bitmap = new WriteableBitmap(size, size);
                var row = new byte[size * 4];

                // Render each module row once and repeat it directly into the bitmap.
                using (var output = bitmap.PixelBuffer.AsStream()) {
                    foreach (var modulesRow in modules) {
                        var offset = 0;

                        for (var x = 0; x < modules.Count; x++) {
                            var shade = modulesRow[x] ? (byte)0 : (byte)255;

                            for (var pixel = 0; pixel < scale; pixel++) {
                                row[offset++] = shade;
                                row[offset++] = shade;
                                row[offset++] = shade;
                                row[offset++] = 255;
                            }
                        }

                        for (var y = 0; y < scale; y++) {
                            output.Write(row, 0, row.Length);
                        }
                    }
                }

                bitmap.Invalidate();

                return new Image {
                    Source = bitmap,
                    Width = size,
                    Height = size,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
            }
        }
    }
}
