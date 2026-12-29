using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace SnapCopy {
    public sealed partial class ReceiveView {

        private readonly ReceiveController _receive;
        private readonly CopyLinkFeedback _copyLink;
        private readonly Thickness _actionMargin;
        private readonly Thickness _compactMargin = (Thickness)Application.Current.Resources["TransferSectionMargin"];
        private readonly ObservableCollection<ReceiveItem> _rows = new ObservableCollection<ReceiveItem>();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly SemaphoreSlim _previewSlots = new SemaphoreSlim(3);
        private readonly ApplicationView _view = ApplicationView.GetForCurrentView();
        private readonly Window _window = Window.Current;
        private readonly bool _previousCapture;
        private readonly TaskCompletionSource<bool> _unloaded =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private SecureTransfer _key;
        private IReadOnlyList<ReceivedFile> _displayed;
        private CancellationTokenSource _previews = new CancellationTokenSource();
        private DownloadQueue<ReceiveItem> _batch;
        private Task<StorageFolder> _batchFolder;
        private Task<bool> _confirmation;
        private string _message;
        private bool _unlocking;
        private bool _leaving;
        private bool _closed;

        internal event Action Closed;
        internal StorageFolder Destination { get; }
        internal bool Secure => _receive.Secure;
        private bool HasFiles => _receive.Files.Count > 0;
        private bool Locked => HasFiles && _receive.Secure && _key == null;
        private bool Reviewing => HasFiles && !Locked;
        private bool Busy => _unlocking || _batch != null;
        private bool CanLeave => !_closed && !_receive.Stopping && !_leaving && !_unlocking && _batch?.Sequential != true;
        private bool Available => CanLeave && !_receive.Creating && _batch?.Token.IsCancellationRequested != true;

        internal ReceiveView(bool secure, StorageFolder destination) {

            InitializeComponent();
            _copyLink = new CopyLinkFeedback(Primary);
            _actionMargin = Actions.Margin;
            Destination = destination;
            _receive = new ReceiveController(secure);
            Files.ItemsSource = _rows;
            Header.SetMode(secure ? TransferMode.ReceiveSecure : TransferMode.ReceiveStandard);
            if (secure) {
                ModeIcon.Template = (ControlTemplate)Application.Current.Resources["SecureDownloadIcon"];
            }

            _previousCapture = _view.IsScreenCaptureEnabled;
            _receive.Changed += Render;
            _timer.Tick += (sender, args) => _receive.Tick(DateTimeOffset.UtcNow);
            Loaded += OnLoaded;
            Unloaded += OnClosed;
        }

        private async void OnLoaded(object sender, RoutedEventArgs args) {

            try {

                Loaded -= OnLoaded;
                _window.VisibilityChanged += OnVisibility;
                Application.Current.Suspending += OnSuspending;
                Application.Current.Resuming += OnResuming;
                _timer.Start();
                await _receive.StartAsync();

                if (!_closed && !Locked) {
                    Primary.Focus(FocusState.Programmatic);
                }

            } catch (Exception) {

                ShowActionError();
            }
        }

        private void OnVisibility(object sender, VisibilityChangedEventArgs args) {

            if (args.Visible) {
                _receive.Resume();
            } else {
                _receive.Suspend();
            }
        }

        private void OnSuspending(object sender, SuspendingEventArgs args) => _receive.Suspend();

        private void OnResuming(object sender, object args) {

            if (_window.Visible) {
                _receive.Resume();
            }
        }

        private void OnClosed(object sender, RoutedEventArgs args) {

            if (_closed) {
                return;
            }

            _closed = true;
            _window.VisibilityChanged -= OnVisibility;
            Application.Current.Suspending -= OnSuspending;
            Application.Current.Resuming -= OnResuming;
            _timer.Stop();
            _copyLink.Stop();
            _batch?.Cancel();
            ReleasePreviewsAndKey();
            _receive.Dispose();
            Key.Password = "";
            QrHost.Child = null;
            _view.IsScreenCaptureEnabled = _previousCapture;
            Closed = null;
            _unloaded.TrySetResult(true);
        }

        private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        private void OnPageSizeChanged(object sender, SizeChangedEventArgs args) {

            if (sender == Page) {
                SizeReview();
            }

            if (QrSection.Visibility != Visibility.Visible || QrSection.ActualHeight <= 0) {
                return;
            }

            // Keep the normal action gap until it would make the code too small to scan.
            const double minCode = 220;
            var available = Math.Floor(Page.ActualHeight - Layout.ActualHeight + QrSection.ActualHeight + Actions.Margin.Top);
            var gap = Math.Max(_compactMargin.Top, Math.Min(_actionMargin.Top, available - minCode));
            Actions.Margin = new Thickness(0, gap, 0, 0);
            QrSection.MaxHeight = Math.Max(minCode, available - gap);
        }

        private void SizeReview() {

            // Let the file list scroll independently, keeping the actions reachable in short windows.
            Layout.Height = Review.Visibility == Visibility.Visible ? Math.Max(360, Page.ActualHeight) : double.NaN;
        }

        private void Render() {

            if (_closed) {
                return;
            }

            var active = _receive.Active;
            var link = !HasFiles && active ? _receive.Link : null;
            var focusKey = Locked && KeyPanel.Visibility != Visibility.Visible;
            var capture = _previousCapture && link == null && !Locked;

            if (_view.IsScreenCaptureEnabled != capture) {
                _view.IsScreenCaptureEnabled = capture;
            }
            Invitation.Visibility = Show(!HasFiles);
            KeyPanel.Visibility = Show(Locked);
            ProgressRow.Visibility = Review.Visibility = Show(Reviewing);
            SizeReview();
            Deadline.Visibility = Show(!Reviewing && (active || Locked));
            Deadline.TextAlignment = Locked ? TextAlignment.Left : TextAlignment.Center;

            if (active) {
                // Keep the time and AM/PM together in narrow windows.
                var time = _receive.Deadline.ToLocalTime().ToString("T", CultureInfo.CurrentCulture);
                Deadline.Text = $"The sender can add files until {time.Replace(' ', '\u202F')}.";
            } else {
                Deadline.Text = "Receiving has ended.";
            }

            Header.ModeButton.IsEnabled = Files.IsEnabled = Available;
            Header.HomeButton.IsEnabled = CanLeave;
            Key.IsEnabled = ShowKey.IsEnabled = !_unlocking;
            var cancelOnly = !HasFiles && active && link == null;
            Primary.Visibility = Show(!cancelOnly);
            Grid.SetColumnSpan(Secondary, cancelOnly ? 2 : 1);

            UpdateInvitationCode(link);

            if (!Locked) {
                ShowKey.IsChecked = false;
                Key.PasswordRevealMode = PasswordRevealMode.Hidden;
                Key.Password = "";
            }

            if (!Busy && !ReferenceEquals(Reviewing ? _receive.Files : null, _displayed)) {
                Reconcile();
            }

            var sequential = Reviewing && _batch == null;
            Secondary.Content = sequential ? "Sequential" : "Cancel";
            Secondary.Style = (Style)Application.Current.Resources[sequential ? "PrimaryButton" : "ShareButton"];
            if (Reviewing) {
                Primary.Content = "Download";
                UpdateSummary();
            } else {
                Secondary.IsEnabled = CanLeave;
                Primary.Content = Locked ? "Continue" : active || _receive.Creating ? _copyLink.Label : "Start again";
                Primary.IsEnabled = Available && (Locked ? SecureTransfer.NormalizeKey(Key.Password) != null : active || !_receive.Checking);
                Instructions.Text = _receive.Creating ? "Creating your private upload link…"
                    : link != null ? "Scan on sending device.\nKeep this page open until all files arrive."
                    : active ? "Waiting for files…"
                    : _receive.Checking ? "Checking for files…" : "No files received.";
            }

            var message = _message ?? _receive.Error;
            Feedback.Visibility = Show(!string.IsNullOrEmpty(message));
            Feedback.Text = message ?? "";

            if (focusKey) {
                Key.Focus(FocusState.Programmatic);
            }
        }

        private void UpdateInvitationCode(string link) {

            if (link == null) {
                _copyLink.Stop();
                QrHost.Child = null;
            } else if (QrHost.Child == null) {
                try {

                    QrHost.Child = TransferQr.Create(link);

                } catch (Exception) {

                    _message = "Couldn’t display the QR code. Copy the private link instead.";
                }
            }

            QrSection.Visibility = Show(QrHost.Child != null);
            if (QrHost.Child == null) {
                Actions.Margin = HasFiles ? _compactMargin : _actionMargin;
            }
        }

        private void Reconcile() {

            if (!Reviewing) {
                _displayed = null;
                _rows.Clear();

                return;
            }

            // Keep selections, previews and completed downloads for unchanged versions only.
            _displayed = _receive.Files;
            var previous = _rows.ToDictionary(item => item.File.Slug);
            var i = 0;

            foreach (var file in _receive.Files) {
                if (previous.TryGetValue(file.Slug, out var row) && row.File.Matches(file)) {
                    if (_rows[i] != row) {
                        _rows.Move(_rows.IndexOf(row), i);
                    }
                } else {
                    row = new ReceiveItem(file, _key, _receive.Downloads.Now, UpdateSummary);
                    _rows.Insert(i, row);

                    if (file.HasPreview) {
                        _ = LoadPreviewAsync(row, _previews.Token);
                    }
                }

                i++;
            }

            while (_rows.Count > i) {
                _rows.RemoveAt(_rows.Count - 1);
            }
        }

        private async Task LoadPreviewAsync(ReceiveItem item, CancellationToken token) {

            try {

                await _previewSlots.WaitAsync(token);

            } catch (OperationCanceledException) {

                return;
            }

            try {

                if (!token.IsCancellationRequested && _rows.Contains(item)) {
                    await item.LoadPreviewAsync(_receive.Downloads, _key, token);
                }

            } finally {

                _previewSlots.Release();
            }
        }

        private void UpdateSummary() {

            var saved = 0;
            var failed = 0;
            var selected = false;
            double total = 0, done = 0;

            foreach (var item in _rows) {
                selected |= item.Selected && _batch?.Contains(item) != true;
                saved += item.Saved ? 1 : 0;
                failed += item.Status == DownloadStatus.Failed ? 1 : 0;
                var size = Math.Max(1, item.Size);
                total += size;
                done += item.Saved ? size : item.Bytes;
            }

            Progress.Value = total == 0 ? 0 : 100 * done / total;
            Summary.Text = $"{saved} of {_rows.Count} saved" + (failed > 0 ? $" · {failed} failed" : "");
            Primary.IsEnabled = Available && selected;
            Secondary.IsEnabled = Primary.IsEnabled || _batch != null;
        }

        private void OnReveal(object sender, RoutedEventArgs args) {

            Key.PasswordRevealMode = ShowKey.IsChecked == true ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;
        }

        private void OnWindowKeyDown(object sender, KeyRoutedEventArgs args) {

            if (args.Key != VirtualKey.Escape || args.Handled) {
                return;
            }

            args.Handled = true;
            OnAction(this, args);
        }

        private void OnKeyChanged(object sender, RoutedEventArgs args) {

            if (_closed || _receive == null || !Locked) {
                return;
            }

            Primary.IsEnabled = Available && SecureTransfer.NormalizeKey(Key.Password) != null;
        }

        private void OnKeyDown(object sender, KeyRoutedEventArgs args) {

            if (args.Key != VirtualKey.Enter || !Primary.IsEnabled) {
                return;
            }

            args.Handled = true;
            OnAction(Primary, args);
        }

        private async Task UnlockAsync() {

            _unlocking = true;
            _message = null;
            Render();

            try {

                var key = await _receive.Downloads.UnlockAsync(Key.Password, _receive.Lifetime);

                if (_closed || !HasFiles) {
                    key.Dispose();

                    return;
                }

                _key = key;

            } catch (Exception) {

                _message = "Couldn’t unlock these files. Check the key and try again.";

            } finally {

                _unlocking = false;
                Render();
            }
        }

        private void ReleasePreviewsAndKey() {

            _previews.Cancel();
            _previews.Dispose();
            _key?.Dispose();
            _key = null;
        }

        private async void OnAction(object sender, RoutedEventArgs args) {

            try {

                if (_batch != null && (sender == this || sender == Secondary)) {
                    _batch.Cancel();

                    return;
                }

                // Outside a download, Escape leaves the screen and the review button starts Sequential.
                if (sender == this || sender == Secondary && !Reviewing) {
                    if (CanLeave) {
                        await LeaveAsync();
                    }

                    return;
                }

                if (!Available) {
                    return;
                }

                if (sender == Primary && !Reviewing) {
                    await ContinueAsync();
                } else if (sender == Primary || sender == Secondary) {
                    await DownloadAsync(null, sequential: sender == Secondary);
                } else if (sender is FrameworkElement element && element.DataContext is ReceiveItem item && item.CanDownload) {
                    await DownloadAsync(item, sequential: false);
                }

            } catch (Exception) {

                ShowActionError();
            }
        }

        private async Task ContinueAsync() {

            _message = null;
            if (Locked) {
                await UnlockAsync();
            } else if (_receive.Link is string link) {
                if (UploadPrivacy.TryCopyPrivateText(link)) {
                    Feedback.Visibility = Visibility.Collapsed;
                    _copyLink.Show();
                } else {
                    _copyLink.Stop();
                    _message = "Couldn’t copy the upload link. Try again.";
                    Render();
                }
            } else if (!_receive.Active) {
                ReleasePreviewsAndKey();
                _previews = new CancellationTokenSource();
                await _receive.StartAsync();
            }
        }

        private void ShowActionError() {

            if (_closed) {
                return;
            }

            _leaving = false;
            Feedback.Text = "Couldn’t finish that action. Please try again.";
            Feedback.Visibility = Visibility.Visible;
        }

        private async Task DownloadAsync(ReceiveItem single, bool sequential) {

            var selected = single == null
                ? _rows.Where(item => item.Selected && item.CanDownload).ToArray()
                : new[] { single };

            if (selected.Length == 0) {
                return;
            }

            if (_batch == null) {
                // Freeze incoming changes until the last overlapping request finishes.
                _receive.BeginBatch();
                _message = null;
                _batch = new DownloadQueue<ReceiveItem>(sequential);
                _batchFolder = GetBatchFolderAsync(_batch.Token);
                Render();
            }

            var batch = _batch;

            try {

                var requests = new List<Task>(selected.Length);
                foreach (var item in selected) {
                    requests.Add(batch.SaveAsync(item, single != null, row => row.Selected, SaveFileAsync));
                }

                await Task.WhenAll(requests);

            } finally {

                if (_batch == batch && batch.Empty) {
                    _batch = null;
                    _batchFolder = null;
                    batch.Dispose();
                    await _receive.EndBatchAsync();
                    Render();
                }
            }
        }

        private async Task<StorageFolder> GetBatchFolderAsync(CancellationToken token) {

            try {

                return Destination ?? await DownloadDestination.GetDownloadsAsync(token);

            } catch (Exception) {

                if (!token.IsCancellationRequested) {
                    _message = "Select your Windows Downloads folder and choose Use Downloads.";
                }

                return null;
            }
        }

        private async Task SaveFileAsync(ReceiveItem item) {

            var token = _batch.Token;
            var folder = await _batchFolder;
            if (folder == null || token.IsCancellationRequested) {
                return;
            }

            item.Downloading = true;
            item.Status = DownloadStatus.Pending;
            UpdateSummary();

            var progress = new Progress<long>(bytes => {
                if (_batch?.Token != token || token.IsCancellationRequested || !item.Downloading) {
                    return;
                }

                item.Bytes = bytes;
                UpdateSummary();
            });

            try {

                await _receive.Downloads.SaveAsync(item.File, _key, folder, token, progress);
                item.Status = DownloadStatus.Saved;
                item.Selected = false;

            } catch (Exception) {

                if (!token.IsCancellationRequested) {
                    item.Status = DownloadStatus.Failed;
                    _message = "Check the folder, free space and connection, then try again.";
                }
            } finally {

                item.Bytes = 0;
                item.Downloading = false;
                UpdateSummary();
            }
        }

        private async Task LeaveAsync() {

            if (_leaving || _closed) {
                return;
            }

            _leaving = true;
            _message = null;
            if ((Locked || _rows.Any(row => !row.Saved)) && !await UploadPrivacy.AskToLeaveReceiveAsync(true)) {
                _leaving = false;
                Render();

                return;
            }

            var before = _receive.Files.ToDictionary(file => file.Slug);

            if (!await _receive.StopAsync() ||
                _receive.Files.Any(file => !before.TryGetValue(file.Slug, out var prior) || !file.Matches(prior))) {
                _leaving = false;
                Render();

                return;
            }

            Closed?.Invoke();
        }

        internal async Task<bool> ConfirmNewTransferAsync(bool home = false) {

            try {

                if (_receive.Active || _receive.Creating || HasFiles || _batch != null) {
                    if (_confirmation == null || _confirmation.IsCompleted) {
                        _confirmation = UploadPrivacy.AskToLeaveReceiveAsync(home);
                    }

                    if (!await _confirmation) {
                        return false;
                    }
                }

                if (!_closed && !await _receive.StopAsync()) {
                    return false;
                }

                var wasLoaded = IsLoaded;
                Closed?.Invoke();

                // A replacement receive or key screen must inherit the original window capture setting.
                if (wasLoaded) {
                    await _unloaded.Task;
                }

                return true;

            } catch (Exception) {

                return false;
            }
        }
    }
}
