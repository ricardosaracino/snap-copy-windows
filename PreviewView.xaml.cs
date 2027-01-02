using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
using Brush = Windows.UI.Xaml.Media.Brush;
using CompositionTarget = Windows.UI.Xaml.Media.CompositionTarget;
using SelectedFile = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

namespace SnapCopy {
    internal abstract partial class BurnOption {

        public Brush FlameBrush => (Brush)Application.Current.Resources[Burn ? "DownloadPendingBrush" : "SnapCopyMutedBrush"];
    }

    internal sealed partial class SelectedFile<T> {

        public Brush StatusBrush => (Brush)Application.Current.Resources[
            Phase == UploadPhase.Failed || Remote?.Burned == true ? "SnapCopyErrorBrush" :
            Remote != null ? "DownloadSavedBrush" : "DownloadPendingBrush"];
        public Visibility ErrorVisibility => Error == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public sealed partial class PreviewView {

        private readonly ShareOperation _operation;
        private readonly FileSelection<StorageFile> _selection = new FileSelection<StorageFile>();
        private readonly SemaphoreSlim _addLock = new SemaphoreSlim(1, 1);
        private readonly List<FrameworkElement> _coveredLabels = new List<FrameworkElement>();
        private readonly Thickness _reviewActionMargin;
        private Border _hoveredThumbnail;
        private CancellationTokenSource _previewRequest;
        private int _pendingAdds;
        private Transfer _transfer;
        private ShareView _share;
        private Task _showingLink;
        private bool _reportedStart;
        private bool _needsKey;
        private string _message;
        private IReadOnlyList<FileError> _skipped;
        private SecureTransfer _secure;
        private Task _choosingKey;
        private Task _switching;

        internal PreviewView(ShareOperation operation) {

            InitializeComponent();
            _operation = operation;
            _reviewActionMargin = Actions.Margin;
            Header.Requested += Navigate;
            Files.ItemsSource = _selection.Files;
            Loaded += (sender, args) => FocusPrimaryButton();
            Window.Current.VisibilityChanged += OnVisibility;
            Unloaded += (sender, args) => {
                Window.Current.VisibilityChanged -= OnVisibility;
                _ = ResetSenderAsync();
            };
            TransferSettings.Load();

            if (operation == null) {
                UpdateControls();

                return;
            }

            // Windows hosts the Share target separately and doesn't allow a file picker there.
            DropSurface.AllowDrop = false;
            Header.RestrictToSending();
            AddButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Visible;
            EmptyState.Visibility = Visibility.Collapsed;
            ReadingProgress.Visibility = Visibility.Visible;
        }

        private async void Navigate(TransferMode mode) {

            try {

                await SwitchAsync(mode);

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        internal async Task ReceiveHereAsync(StorageFolder folder) {

            if (_switching != null) {
                await _switching;
            }

            await DismissShareAsync();
            await SwitchAsync(TransferMode.ReceiveStandard, folder);
        }

        internal async Task SwitchAsync(TransferMode target, StorageFolder folder = null) {

            if (_switching != null || _pendingAdds != 0 || _transfer?.DeletingAll == true || _choosingKey != null) {
                return;
            }

            try {

                _switching = ChangeModeAsync(target, folder);
                await _switching;

            } finally {

                _switching = null;
            }
        }

        private async Task ChangeModeAsync(TransferMode target, StorageFolder folder) {

            var receive = target == TransferMode.ReceiveStandard || target == TransferMode.ReceiveSecure;
            var secure = target == TransferMode.SendSecure || target == TransferMode.ReceiveSecure;
            var home = target == TransferMode.Home;

            if (_operation != null && (receive || home)) {
                return;
            }

            if (Content is ReceiveView current) {
                if (receive && folder == null && current.Secure == secure) {
                    return;
                }

                folder = folder ?? current.Destination;

                if (!await current.ConfirmNewTransferAsync(home) || !IsLoaded) {
                    return;
                }
            } else {
                if (!receive && !home && secure == (_secure != null || _needsKey)) {
                    return;
                }

                if (_transfer != null) {
                    if (!await UploadPrivacy.ConfirmLeaveTransferAsync(_transfer.Uploading) || !IsLoaded) {
                        return;
                    }

                    await ResetSenderAsync();
                } else if (_secure != null && (!await UploadPrivacy.ConfirmModeChangeAsync(home, false, true) || !IsLoaded)) {
                    return;
                }
            }

            if (target == TransferMode.SendSecure) {
                _choosingKey = ShowKeyScreenAsync();
                await _choosingKey;

                return;
            }

            ApplyMode(target, folder);
        }

        private void ApplyMode(TransferMode target, StorageFolder folder) {

            var receive = target == TransferMode.ReceiveStandard || target == TransferMode.ReceiveSecure;
            _secure?.Dispose();
            _secure = null;
            _needsKey = false;
            if (receive || target == TransferMode.Home) {
                _selection.Clear();
                ShowNotice(null);
            }

            UpdateMode();

            if (!receive) {
                return;
            }

            var view = new ReceiveView(target == TransferMode.ReceiveSecure, folder);
            view.Header.Requested += Navigate;
            view.Closed += () => {
                Content = DropSurface;
                Header.ModeButton.Focus(FocusState.Programmatic);
            };
            Content = view;
        }

        private async Task ShowKeyScreenAsync() {

            HideFilePreview();
            var screen = new SecureKeyView(_operation == null, _selection.Count > 0);
            var view = ApplicationView.GetForCurrentView();
            var captureWasEnabled = view.IsScreenCaptureEnabled;

            try {

                view.IsScreenCaptureEnabled = false;
                Content = screen;
                _secure = await screen.Result;

            } finally {

                Content = DropSurface;

                if (captureWasEnabled && IsLoaded) {
                    await WaitForPreviewFrameAsync();
                }

                view.IsScreenCaptureEnabled = captureWasEnabled;
                _choosingKey = null;
                UpdateMode();
            }

            if (screen.NextMode != TransferMode.SendStandard && IsLoaded) {
                ApplyMode(screen.NextMode, null);
            }
        }

        private Task WaitForPreviewFrameAsync() {

            // Rendering runs before drawing. Keep the last key frame protected through the first preview draw.
            var drawn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstFrame = true;

            CompositionTarget.Rendering += OnRendering;
            Unloaded += OnUnloaded;

            return drawn.Task;

            void OnRendering(object sender, object args) {

                if (firstFrame) {
                    firstFrame = false;

                    return;
                }

                Complete();
            }

            void OnUnloaded(object sender, RoutedEventArgs args) => Complete();

            void Complete() {

                CompositionTarget.Rendering -= OnRendering;
                Unloaded -= OnUnloaded;
                drawn.TrySetResult(true);
            }
        }

        private void UpdateMode() {

            var secure = _secure != null || _needsKey;
            Header.SetMode(secure ? TransferMode.SendSecure : TransferMode.SendStandard);
            ShareLabel.Text = secure ? "Secure share" : "Standard share";
            RefreshSelection();
        }

        private async void OnAddFilesClicked(object sender, RoutedEventArgs args) {

            try {

                await ReadFilesAsync(async () => {

                    var picker = new FileOpenPicker { FileTypeFilter = { "*" } };

                    return await picker.PickMultipleFilesAsync();
                });

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private void OnDragOver(object sender, DragEventArgs args) {

            HideFilePreview();
            args.Handled = true;

            if (!CanAdd || !args.DataView.Contains(StandardDataFormats.StorageItems)) {
                args.AcceptedOperation = DataPackageOperation.None;
                DragHighlight.Visibility = Visibility.Collapsed;

                return;
            }

            args.AcceptedOperation = DataPackageOperation.Copy;
            args.DragUIOverride.IsCaptionVisible = false;
            args.DragUIOverride.IsGlyphVisible = false;
            DragHighlight.Visibility = Visibility.Visible;
        }

        private void OnDragLeave(object sender, DragEventArgs args) {

            DragHighlight.Visibility = Visibility.Collapsed;
        }

        private async void OnDrop(object sender, DragEventArgs args) {

            try {

                args.Handled = true;
                DragHighlight.Visibility = Visibility.Collapsed;

                if (!CanAdd || !args.DataView.Contains(StandardDataFormats.StorageItems)) {
                    return;
                }

                IReadOnlyList<IStorageItem> items;
                var session = _transfer;
                var key = _secure;
                var needsKey = _needsKey;
                var deferral = args.GetDeferral();

                try {

                    items = await args.DataView.GetStorageItemsAsync();

                } finally {

                    deferral.Complete();
                }

                // A slow drop must never cross into another link or a different sharing mode.
                if (session == _transfer && key == _secure && needsKey == _needsKey && CanAdd) {
                    await ReadFilesAsync(() => Task.FromResult(items));
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        internal async Task AddFilesAsync(IReadOnlyList<IStorageItem> items) {

            // A new Explorer selection must not be cleared by an earlier switch confirmation.
            if (_switching != null && _choosingKey == null) {
                await _switching;
            }

            if (Content is ReceiveView receiving && !await receiving.ConfirmNewTransferAsync()) {
                return;
            }

            if (_choosingKey != null) {
                await _choosingKey;

                // Don't add files from Explorer to a standard transfer if key setup was canceled.
                if (_secure == null) {
                    return;
                }
            }

            await ReadFilesAsync(() => Task.FromResult(items), external: true);
        }

        private bool CanAdd => _transfer?.DeletingAll != true && _choosingKey == null && _switching == null;

        private async Task ReadFilesAsync(Func<Task<IReadOnlyList<IStorageItem>>> getItems, bool external = false) {

            // Serialize repeated Explorer activations, including the first mode and approval dialogs.
            _pendingAdds++;
            try {

                UpdateControls();
                await _addLock.WaitAsync();

                try {

                    if (!CanAdd || Content != DropSurface) {
                        return;
                    }

                    await DismissShareAsync();

                    if (external && !IsLoaded) {
                        await WaitForPreviewFrameAsync();
                    }

                    if (external && _transfer == null && _secure == null && !_needsKey) {
                        var mode = await UploadPrivacy.ChooseSendModeAsync();
                        if (mode == null) {
                            return;
                        }

                        _needsKey = mode == TransferMode.SendSecure;
                    }

                    if (_needsKey) {
                        _needsKey = false;
                        _choosingKey = ShowKeyScreenAsync();
                        await _choosingKey;
                        if (_secure == null) {
                            return;
                        }
                    }

                    var session = _transfer;
                    var items = await getItems();
                    if (items.Count > 0 && IsLoaded && session == _transfer) {
                        await AddSelectionAsync(items);
                    }

                } finally {

                    _addLock.Release();
                }

            } finally {

                _pendingAdds--;
                RefreshSelection();
                if (_operation != null && _selection.Count == 0 && _pendingAdds == 0 && Notice.Visibility != Visibility.Visible) {
                    _operation.ReportCompleted();
                }
            }
        }

        private async Task AddSelectionAsync(IReadOnlyList<IStorageItem> items) {

            var session = _transfer;
            var additions = new FileSelection<StorageFile>();
            var skipped = new List<FileError>();

            foreach (var item in items) {
                if (!(item is StorageFile file)) {
                    skipped.Add(new FileError(item.Name, "Choose individual files or a ZIP archive instead of a folder."));

                    continue;
                }

                try {

                    var name = file.Name;
                    if (_selection.ContainsName(name) || additions.ContainsName(name)) {
                        continue;
                    }

                    var info = await file.GetBasicPropertiesAsync();
                    var reasonToSkip = TransferSettings.Rejection(name, info.Size, _secure != null, TransferSettings.Current);

                    if (reasonToSkip != null) {
                        skipped.Add(new FileError(name, reasonToSkip));

                        continue;
                    }

                    additions.TryAdd(new SelectedFile(file, name, info.Size, info.DateModified));

                } catch (Exception) {

                    skipped.Add(new FileError(file.Name, "Couldn’t read this file. Check that it’s available and try again."));
                }
            }

            ShowSelectionErrors(skipped.Count > 1 ? $"{skipped.Count} items skipped." : null, skipped.Count > 0 ? skipped : null);
            if (additions.Count == 0 || !IsLoaded || session != _transfer ||
                !await UploadPrivacy.EnsureConsentAsync(_secure != null) || !IsLoaded || session != _transfer) {
                return;
            }

            if (_operation != null && !_reportedStart) {
                _operation.ReportStarted();
                _reportedStart = true;
            }

            if (_transfer == null) {
                _transfer = new Transfer(_selection, _secure, _secure == null ? null : ApplicationData.Current.TemporaryFolder);
                _transfer.Changed += OnTransferChanged;
                _transfer.ProgressChanged += OnProgress;
                _transfer.SetVisible(Window.Current.Visible);
            }

            // Release the picker, drag deferral or Explorer activation as soon as the batch is queued.
            _ = _transfer.AddAsync(additions.Files);
        }

        private void OnVisibility(object sender, Windows.UI.Core.VisibilityChangedEventArgs args) =>
            _transfer?.SetVisible(args.Visible);

        private void OnProgress(int value) => Progress.Value = value;

        private Task ResetSenderAsync() {

            HideFilePreview();
            _share?.Hide();
            var transfer = _transfer;
            _transfer = null;
            if (transfer == null) {
                _secure?.Dispose();
            }

            _secure = null;
            _needsKey = false;
            _selection.Clear();
            if (transfer == null) {
                return Task.CompletedTask;
            }

            transfer.Changed -= OnTransferChanged;
            transfer.ProgressChanged -= OnProgress;

            return transfer.CloseAsync();
        }

        private void OnTransferChanged() {

            if (_transfer.Ended) {
                var secure = _secure != null;
                var error = _transfer.Error;
                _ = ResetSenderAsync();
                _needsKey = secure;
                ShowNotice(error);
                UpdateMode();

                return;
            }

            if (!_transfer.CanShare) {
                _share?.Hide();
            }

            RefreshSelection();
        }

        private void OnBurnFile(object sender, RoutedEventArgs args) {

            if (sender is Button button && button.DataContext is SelectedFile file && _transfer != null) {
                _ = _transfer.SetBurnAsync(new[] { file }, !file.Burn);
            }
        }

        private void OnBurnAll(object sender, RoutedEventArgs args) {

            if (_transfer != null) {
                _ = _transfer.SetBurnAsync(_selection.Files, BurnAll.IsChecked == true);
            }
        }

        private async void OnRemoveClicked(object sender, RoutedEventArgs args) {

            try {

                var transfer = _transfer;
                if (transfer == null || !(sender is Button button) || !(button.DataContext is SelectedFile file) || !file.CanRemove) {
                    return;
                }

                if (file.Remote != null && !await UploadPrivacy.ConfirmDeleteFileAsync(file.Name)) {
                    return;
                }

                HideFilePreview();
                await transfer.RemoveAsync(file);

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private async void OnDeleteAll(object sender, RoutedEventArgs args) {

            try {

                var transfer = _transfer;
                if (transfer != null && await UploadPrivacy.ConfirmDeleteAllAsync() && transfer == _transfer) {
                    await transfer.DeleteAllAsync();
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private void OnPauseClicked(object sender, RoutedEventArgs args) => _transfer?.TogglePause();

        private async void OnCancelUpload(object sender, RoutedEventArgs args) {

            try {

                var transfer = _transfer;
                if (transfer?.Uploading != true) {
                    return;
                }

                var finished = transfer.BatchFinished;
                if (await UploadPrivacy.ConfirmCancelUploadAsync(transfer.Progress, finished) && !finished.IsCancellationRequested) {
                    transfer.CancelUpload();
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private void RefreshSelection() {

            RefreshErrors();
            var showList = _selection.Count > 0 || Notice.Visibility == Visibility.Visible || _transfer?.HasLink == true;
            var empty = !showList && _operation == null && _pendingAdds == 0;
            SelectionStatus.Text = _pendingAdds > 0 ? "Reading files…" : "No files selected.";
            SelectionStatus.Visibility = Show(!empty && !showList);
            EmptyState.Visibility = Show(empty);
            Actions.Visibility = Show(!empty);
            Files.Visibility = Show(showList);
            TransferActions.Visibility = Show(_transfer != null && showList);
            if (_transfer != null) {
                var summary = _transfer.Summary;
                UploadCount.Text = summary.Uploads;
                FailedCount.Text = summary.Failures;
                FailedCount.Foreground = (Brush)Application.Current.Resources[_transfer.Failed > 0 ? "SnapCopyErrorBrush" : "SnapCopyBodyBrush"];
                ReceiptCount.Text = summary.Receipts;
            }

            UpdateControls();
        }

        private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        private void UpdateControls() {

            var uploading = _transfer?.Uploading == true;
            var editing = _transfer?.Editing == true;
            var editable = _pendingAdds == 0 && _transfer?.DeletingAll != true && _choosingKey == null;
            if (!editable) {
                HideFilePreview();
            }

            Progress.IsIndeterminate = editing;
            Progress.Visibility = Show(uploading || editing);
            ReadingProgress.Visibility = Show(_pendingAdds > 0 && !uploading && !editing);
            Header.HomeButton.IsEnabled = editable && _operation == null && (_transfer != null || _secure != null || _needsKey);
            Header.ModeButton.IsEnabled = editable && (_operation == null || _transfer == null);
            Files.IsEnabled = ChooseButton.IsEnabled = AddButton.IsEnabled = PrivacyButton.IsEnabled = editable;
            CancelButton.IsEnabled = editable && !uploading;
            CancelButton.Content = _transfer?.HasLink == true ? "Done" : "Cancel";
            ShareButton.IsEnabled = editable && _transfer?.CanShare == true;
            UploadActions.Visibility = Show(uploading);
            PauseButton.Content = _transfer?.Paused == true ? "Resume" : "Pause";
            var candidates = _selection.Files.Where(file => file.CanChange).ToArray();
            BurnAll.IsEnabled = editable && !editing && candidates.Length > 0;
            BurnAll.IsChecked = candidates.Length > 0 && candidates.All(file => file.Burn);
            DeleteAll.Visibility = Show(!uploading && _transfer?.HasLink == true);
            DeleteAll.IsEnabled = editable && !editing;
        }

        private void FocusPrimaryButton() {

            var primary = _operation == null ? ChooseButton : CancelButton;
            if (primary.IsEnabled) {
                primary.Focus(FocusState.Programmatic);
            }
        }

        private Task DismissShareAsync() {

            // Explorer can activate a new command while the QR dialog is open. UWP permits one dialog at a time.
            var closing = _showingLink ?? Task.CompletedTask;
            _share?.Hide();

            return closing;
        }

        private async void OnShareClicked(object sender, RoutedEventArgs args) {

            try {

                if (_transfer?.CanShare != true || _share != null) {
                    return;
                }

                HideFilePreview();
                _share = new ShareView(_transfer);
                try {

                    _showingLink = _share.ShowAsync().AsTask();
                    await _showingLink;

                } finally {

                    _share = null;
                    _showingLink = null;
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private void OnCancelClicked(object sender, RoutedEventArgs args) {

            try {

                _operation.ReportCompleted();

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private void OnPrivacyFocusChanged(object sender, RoutedEventArgs args) {

            var color = PrivacyButton.FocusState == FocusState.Unfocused ? "SnapCopyMutedBrush" : "SnapCopyAccentBrush";
            PrivacyButton.Foreground = (Brush)Application.Current.Resources[color];
        }

        private async void OnPrivacyClicked(object sender, RoutedEventArgs args) {

            try {

                await UploadPrivacy.ShowSettingsAsync();

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        internal void ShowNotice(string message) {

            switch (Content) {
                case ReceiveView receive:
                    receive.ShowPageError(message);
                    break;
                case SecureKeyView setup:
                    setup.ShowError(message);
                    break;
                default:
                    ShowSelectionErrors(message, null);
                    break;
            }
        }

        private void ShowSelectionErrors(string message, IReadOnlyList<FileError> skipped) {

            _message = message;
            _skipped = skipped;
            RefreshErrors();
        }

        private void RefreshErrors() {

            var home = _operation == null && _selection.Count == 0 && _transfer?.HasLink != true;
            var message = _message ?? _transfer?.Error;
            var skipped = _skipped;
            EmptyNotice.Show(home ? message : null, home ? skipped : null);
            Notice.Show(home ? null : message, home ? null : skipped);
            var resources = Application.Current.Resources;
            var error = EmptyNotice.Visibility == Visibility.Visible;
            Instructions.Margin = (Thickness)resources[error ? "TransferSectionMargin" : "ScreenSubtitleMargin"];
            ChooseButton.Margin = error ? ErrorSection.ActionMargin : (Thickness)resources["ScreenActionMargin"];

            var reviewError = Notice.Visibility == Visibility.Visible;
            Actions.Margin = reviewError ? ErrorSection.ActionMargin : _reviewActionMargin;
        }

        private async void OnThumbnailEntered(object sender, PointerRoutedEventArgs args) {

            try {

                if (!(sender is Border host) || !(host.DataContext is SelectedFile file) ||
                    !Files.IsEnabled || DragHighlight.Visibility == Visibility.Visible) {
                    return;
                }

                HideFilePreview();
                _hoveredThumbnail = host;
                _previewRequest = new CancellationTokenSource();
                var token = _previewRequest.Token;

                // Don't request large images as the pointer passes over other rows.
                await Task.Delay(160, token);

                if (token.IsCancellationRequested || !ShowFilePreview(host, file)) {
                    return;
                }

                var request = file.File.GetScaledImageAsThumbnailAsync(ThumbnailMode.SingleItem, 400,
                    ThumbnailOptions.UseCurrentScale);

                using (var thumbnail = await request.AsTask(token)) {
                    if (thumbnail == null || token.IsCancellationRequested) {
                        return;
                    }

                    var bitmap = new BitmapImage();
                    await bitmap.SetSourceAsync(thumbnail).AsTask(token);

                    if (!token.IsCancellationRequested && host.DataContext == file) {
                        SetPreviewImage(bitmap, thumbnail.Type == ThumbnailType.Icon);
                    }
                }

            } catch (OperationCanceledException) {
                // The pointer left the thumbnail or the list moved.
            } catch (Exception) {
                // An unavailable preview should leave the existing thumbnail or file glyph in place.
            }
        }

        private bool ShowFilePreview(Border host, SelectedFile file) {

            var row = (Grid)host.Parent;
            var details = (FrameworkElement)row.FindName("FileDetails");
            var bounds = details.TransformToVisual(Files).TransformBounds(
                new Rect(0, 0, details.ActualWidth, details.ActualHeight));
            var placement = PreviewPlacement.ForRow(Files.ActualWidth, Files.ActualHeight, row.ActualHeight,
                bounds.Left, bounds.Width, bounds.Height, bounds.Top + bounds.Height / 2);

            if (!placement.HasValue) {
                return false;
            }

            var card = placement.Value;
            PreviewClip.Rect = new Rect(0, 0, Files.ActualWidth, Files.ActualHeight);
            PreviewCard.Width = card.Width;
            PreviewCard.Height = card.Height;
            Canvas.SetLeft(PreviewCard, card.Left);
            Canvas.SetTop(PreviewCard, card.Top);
            Canvas.SetLeft(PreviewPointer, card.Left - 10);
            Canvas.SetTop(PreviewPointer, card.PointerTop);
            PreviewName.Text = file.Name;
            PreviewSize.Text = file.DisplaySize;
            SetPreviewImage((host.Child as Image)?.Source as BitmapImage, true);
            PreviewLayer.Visibility = Visibility.Visible;

            if (bounds.Right > card.Left + card.Width) {
                HideCoveredLabels(card);
            }

            return true;
        }

        private void HideCoveredLabels(PreviewPlacement card) {

            // A long filename could otherwise peek out to the right of the capped preview.
            if (!(Files.ItemsPanelRoot is ItemsStackPanel panel)) {
                return;
            }

            for (var index = panel.FirstVisibleIndex; index <= panel.LastVisibleIndex; index++) {
                if (!(Files.ContainerFromIndex(index) is ListViewItem item) || !(item.ContentTemplateRoot is Grid row) ||
                    !(row.FindName("FileDetails") is FrameworkElement details)) {
                    continue;
                }

                var top = details.TransformToVisual(Files).TransformPoint(new Point()).Y;
                if (top >= card.Top + card.Height || top + details.ActualHeight <= card.Top) {
                    continue;
                }

                _coveredLabels.Add(details);
                details.Opacity = 0;
            }
        }

        private void SetPreviewImage(BitmapImage source, bool isIcon) {

            PreviewGlyph.Visibility = source == null ? Visibility.Visible : Visibility.Collapsed;
            PreviewImage.MaxWidth = PreviewImage.MaxHeight = isIcon ? 64 : double.PositiveInfinity;
            PreviewImage.Source = source;
        }

        private void HideFilePreview() {

            if (_hoveredThumbnail == null) {
                return;
            }

            _hoveredThumbnail = null;
            _previewRequest.Cancel();
            _previewRequest.Dispose();
            _previewRequest = null;
            PreviewLayer.Visibility = Visibility.Collapsed;

            foreach (var details in _coveredLabels) {
                details.Opacity = 1;
            }

            _coveredLabels.Clear();
            PreviewImage.Source = null;
            PreviewName.Text = PreviewSize.Text = "";
        }

        private void OnThumbnailExited(object sender, PointerRoutedEventArgs args) {

            if (sender == _hoveredThumbnail) {
                HideFilePreview();
            }
        }

        private void OnThumbnailViewportChanged(FrameworkElement sender, EffectiveViewportChangedEventArgs args) {

            if (sender == _hoveredThumbnail) {
                HideFilePreview();
            }
        }

        private void OnListSizeChanged(object sender, SizeChangedEventArgs args) => HideFilePreview();

        private void OnListUnloaded(object sender, RoutedEventArgs args) => HideFilePreview();

        private async void OnThumbnailChanged(FrameworkElement sender, DataContextChangedEventArgs args) {

            try {

                var host = (Border)sender;

                if (host == _hoveredThumbnail) {
                    HideFilePreview();
                }

                host.Child = new FontIcon { Glyph = "\uE8A5", FontSize = 28 };

                if (!(args.NewValue is SelectedFile selected)) {
                    return;
                }

                var request = selected.File.GetThumbnailAsync(ThumbnailMode.SingleItem, 96, ThumbnailOptions.UseCurrentScale);

                using (var thumbnail = await request) {
                    if (thumbnail == null || host.DataContext != selected) {
                        return;
                    }

                    var bitmap = new BitmapImage();

                    await bitmap.SetSourceAsync(thumbnail);

                    // ListView can recycle this row while the thumbnail is being decoded.
                    if (host.DataContext == selected) {
                        host.Child = new Image { Source = bitmap, Stretch = Windows.UI.Xaml.Media.Stretch.Uniform };
                    }
                }

            } catch (Exception) {
                // Keep the file glyph when Windows has no usable thumbnail.
            }
        }
    }
}
