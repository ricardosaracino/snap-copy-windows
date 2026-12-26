using System;
using System.Collections.Generic;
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
using CompositionTarget = Windows.UI.Xaml.Media.CompositionTarget;
using SelectedFile = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

namespace SnapCopy {
    public sealed partial class PreviewView {

        private readonly ShareOperation _operation;
        private readonly FileSelection<StorageFile> _selection = new FileSelection<StorageFile>();
        private readonly SemaphoreSlim _addLock = new SemaphoreSlim(1, 1);
        private readonly List<FrameworkElement> _coveredLabels = new List<FrameworkElement>();
        private Border _hoveredThumbnail;
        private CancellationTokenSource _previewRequest;
        private int _pendingAdds;
        private bool _submitting;
        private SecureTransfer _secure;
        private Task _choosingKey;

        internal PreviewView(ShareOperation operation) {

            InitializeComponent();
            _operation = operation;
            Files.ItemsSource = _selection.Files;
            Loaded += (sender, args) => FocusPrimaryButton();
            Unloaded += (sender, args) => _secure?.Dispose();
            TransferSettings.Load();

            if (operation == null) {
                return;
            }

            // Windows hosts the Share target separately and doesn't allow a file picker there.
            DropSurface.AllowDrop = false;
            AddButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Visible;
            ReviewModeButton.Visibility = Visibility.Visible;
            EmptyState.Visibility = Visibility.Collapsed;
            ReadingProgress.Visibility = Visibility.Visible;
        }

        private async void OnSwitchMode(object sender, RoutedEventArgs args) {

            try {

                if (_submitting || _pendingAdds != 0 || _choosingKey != null) {
                    return;
                }

                if (_secure != null) {
                    _secure.Dispose();
                    _secure = null;
                    UpdateMode();

                    return;
                }

                _choosingKey = ShowKeyScreenAsync();
                await _choosingKey;

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private async Task ShowKeyScreenAsync() {

            HideFilePreview();
            var screen = new SecureKeyView();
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

            var secure = _secure != null;
            ModeLabel.Text = secure ? "Standard Copy" : "Secure Copy";
            ModeIcon.Glyph = secure ? "\uE785" : "\uE72E";
            ShareLabel.Text = secure ? "Secure Share" : "Standard Share";
            UpdateControls();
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

            if (_submitting || !args.DataView.Contains(StandardDataFormats.StorageItems)) {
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

                if (_submitting || !args.DataView.Contains(StandardDataFormats.StorageItems)) {
                    return;
                }

                var deferral = args.GetDeferral();

                try {

                    await ReadFilesAsync(async () => await args.DataView.GetStorageItemsAsync());

                } finally {

                    deferral.Complete();
                }

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        internal async Task AddFilesAsync(IReadOnlyList<IStorageItem> items) {

            if (_choosingKey != null) {
                await _choosingKey;

                // Don't add files from Explorer to a standard transfer if key setup was canceled.
                if (_secure == null) {
                    return;
                }
            }

            await ReadFilesAsync(() => Task.FromResult(items));
        }

        private async Task ReadFilesAsync(Func<Task<IReadOnlyList<IStorageItem>>> getItems) {

            if (_submitting) {
                ShowNotice("These files weren’t added. Finish or cancel the upload first.");

                return;
            }

            // Explorer can activate us again while another batch's metadata is still loading.
            _pendingAdds++;

            try {

                UpdateControls();
                await _addLock.WaitAsync();

                try {

                    var items = await getItems();

                    if (items.Count > 0) {
                        await AddSelectionAsync(items);
                    }

                } finally {

                    _addLock.Release();
                }

            } finally {

                _pendingAdds--;
                RefreshSelection();
            }
        }

        private async Task AddSelectionAsync(IReadOnlyList<IStorageItem> items) {

            if (_selection.Count == 0) {
                RefreshSelection();
            }

            var reasons = new List<string>();

            foreach (var item in items) {
                if (!(item is StorageFile file)) {
                    reasons.Add("Choose individual files or a ZIP archive instead of a folder.");

                    continue;
                }

                try {

                    var name = file.Name;
                    if (_selection.ContainsName(name)) {
                        continue;
                    }

                    var info = await file.GetBasicPropertiesAsync();
                    var reasonToSkip = TransferSettings.Rejection(name, info.Size, _secure != null, TransferSettings.Current);

                    if (reasonToSkip != null) {
                        reasons.Add($"{name} · {reasonToSkip}");

                        continue;
                    }

                    _selection.TryAdd(new SelectedFile(file, name, info.Size, info.DateModified));

                } catch (Exception) {

                    reasons.Add($"Couldn’t read “{file.Name}”. Check that it’s available and try again.");
                }
            }

            var details = string.Join("\n", reasons);
            ShowNotice(reasons.Count > 1 ? $"{reasons.Count} items skipped. {details}" : details);
        }

        private void OnRemoveClicked(object sender, RoutedEventArgs args) {

            if (!(sender is Button button) || !(button.DataContext is SelectedFile file)) {
                return;
            }

            _selection.Remove(file);
            ShowNotice(null);
            RefreshSelection();
        }

        private void RefreshSelection() {

            HideFilePreview();
            var count = _selection.Count;
            var reading = _pendingAdds > 0;

            Summary.Text = count > 0
                ? $"{count} {(count == 1 ? "file" : "files")} · {SelectedFile.FormatSize(_selection.TotalBytes)}"
                : reading ? "Reading files…" : "No files selected.";

            var empty = count == 0 && _operation == null && !reading;

            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            ReviewModeButton.Visibility = Summary.Visibility = Actions.Visibility = Files.Visibility =
                empty ? Visibility.Collapsed : Visibility.Visible;
            UpdateControls();
        }

        private void UpdateControls() {

            var editable = _pendingAdds == 0 && !_submitting && _choosingKey == null;

            if (!editable) {
                HideFilePreview();
            }

            ReadingProgress.Visibility = _pendingAdds > 0 ? Visibility.Visible : Visibility.Collapsed;
            ModeButton.IsEnabled = ReviewModeButton.IsEnabled = editable;
            Files.IsEnabled = ChooseButton.IsEnabled = AddButton.IsEnabled = editable;
            PrivacyButton.IsEnabled = CancelButton.IsEnabled = !_submitting;
            UploadButton.IsEnabled = editable && _selection.Count > 0;

            if (editable && IsLoaded) {
                FocusPrimaryButton();
            }
        }

        private void FocusPrimaryButton() {

            var emptyAction = _operation == null ? ChooseButton : CancelButton;
            var primary = _selection.Count > 0 ? UploadButton : emptyAction;

            if (primary.IsEnabled) {
                primary.Focus(FocusState.Programmatic);
            }
        }

        private async void OnUploadClicked(object sender, RoutedEventArgs args) {

            try {

                await SubmitAsync();

            } catch (Exception error) {

                Action<string> report = null;

                if (_operation != null) {
                    report = _operation.ReportError;
                }

                ActivationError.Report(error, report, App.ShowActivationError);
            }
        }

        private async Task SubmitAsync() {

            if (_submitting || _pendingAdds > 0 || _selection.Count == 0) {
                return;
            }

            _submitting = true;

            try {

                UpdateControls();
                if (await UploadPrivacy.EnsureConsentAsync(_secure != null)) {
                    var files = _selection.Snapshot();
                    var secure = _secure;
                    _secure = null;
                    try {

                        await App.ShowTransferAsync(_operation, files, _selection.TotalBytes, secure);

                    } catch {

                        // Keep the selected mode if activation failed before handing over the window.
                        if (Window.Current?.Content == this) {
                            _secure = secure;
                        } else {
                            secure?.Dispose();
                        }

                        throw;
                    }
                }

            } finally {

                _submitting = false;

                if (Window.Current?.Content == this) {
                    UpdateControls();
                }
            }
        }

        private void OnCancelClicked(object sender, RoutedEventArgs args) {

            try {

                _operation.ReportCompleted();

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        private async void OnPrivacyClicked(object sender, RoutedEventArgs args) {

            try {

                await UploadPrivacy.ShowSettingsAsync();

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowNotice);
            }
        }

        internal void ShowNotice(string message) {

            Notice.Text = message ?? "";
            Notice.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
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
