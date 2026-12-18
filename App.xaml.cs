using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using QRCoder;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Foundation;
using Windows.Storage;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.Web.Http;

namespace SnapCopy {
    sealed partial class App {

        // Match the completed transfer screen, including its QR code and actions.
        private static readonly Size DefaultWindowSize = new Size(550, 713);

        public App() {

            InitializeComponent();

            if (ApplicationView.PreferredLaunchViewSize != DefaultWindowSize) {
                ApplicationView.PreferredLaunchViewSize = DefaultWindowSize;
            }

            if (ApplicationView.PreferredLaunchWindowingMode != ApplicationViewWindowingMode.PreferredLaunchViewSize) {
                ApplicationView.PreferredLaunchWindowingMode = ApplicationViewWindowingMode.PreferredLaunchViewSize;
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args) {

            if (args.PrelaunchActivated) {
                return;
            }

            if (Window.Current.Content == null) {
                ShowPreview();
            } else {
                Window.Current.Activate();
            }
        }

        private static PreviewView ShowPreview(ShareOperation operation = null) {

            if (Window.Current.Content == null) {
                ConfigureWindow();
            }

            var preview = new PreviewView(operation);

            Window.Current.Content = preview;
            Window.Current.Activate();

            return preview;
        }

        protected override async void OnShareTargetActivated(ShareTargetActivatedEventArgs args) {

            try {

                var operation = args.ShareOperation;
                var preview = ShowPreview(operation);
                var items = await operation.Data.GetStorageItemsAsync();

                operation.ReportDataRetrieved();
                await preview.AddFilesAsync(items);

            } catch (Exception error) {

                ActivationError.Report(error, message => args.ShareOperation.ReportError(message), ShowActivationError);
            }
        }

        internal static Task ShowTransferAsync(ShareOperation operation, IReadOnlyList<SelectedFile<StorageFile>> files) {

            var transfer = new Transfer(operation);

            operation?.ReportStarted();

            Window.Current.Content = new ScrollViewer {
                Background = new SolidColorBrush(Colors.Black),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = transfer.View
            };
            Window.Current.Activate();

            return transfer.UploadAsync(files);
        }

        protected override async void OnFileActivated(FileActivatedEventArgs args) {

            try {

                // Preserve the active upload and its download link on another Explorer activation.
                if (Window.Current.Content is ScrollViewer viewer && viewer.Content is ShareView transfer) {
                    transfer.MoreFilesNotice.Visibility = Visibility.Visible;
                    Window.Current.Activate();

                    return;
                }

                if (Window.Current.Content is PreviewView preview) {
                    Window.Current.Activate();
                } else {
                    preview = ShowPreview();
                }

                await preview.AddFilesAsync(args.Files);

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowActivationError);
            }
        }

        internal static void ShowActivationError(string message) {

            var preview = Window.Current.Content as PreviewView ?? ShowPreview();

            preview.ShowNotice($"Unable to share. {message}");
        }

        internal static void AlignActionButtons(Grid actions, Button primary) {

            // Once both buttons reach their maximum width, give the extra space to the gap.
            var minimumGap = actions.ColumnSpacing;
            actions.SizeChanged += (_, args) => {
                actions.ColumnSpacing = Math.Max(minimumGap, args.NewSize.Width - 2 * primary.MaxWidth);
            };
        }

        private static void ConfigureWindow() {

            var view = ApplicationView.GetForCurrentView();

            view.SetPreferredMinSize(new Size(360, 240));

            // Set the size before activation; changing transfer states must not resize it.
            // The ScrollViewer still handles smaller displays and longer result messages.
            view.TryResizeView(DefaultWindowSize);

            var titleBar = view.TitleBar;

            titleBar.BackgroundColor = Colors.Black;
            titleBar.ForegroundColor = Colors.White;
            titleBar.ButtonBackgroundColor = Colors.Black;
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.InactiveBackgroundColor = Colors.Black;
            titleBar.InactiveForegroundColor = Colors.White;
            titleBar.ButtonInactiveBackgroundColor = Colors.Black;
            titleBar.ButtonInactiveForegroundColor = Colors.White;
        }
    }

    internal sealed class Transfer {

        private static readonly HttpClient Client = new HttpClient();
        private readonly Guid _group = Guid.NewGuid();
        private readonly List<string> _failures = new List<string>();

        internal ShareView View { get; } = new ShareView();

        internal Transfer(ShareOperation operation) {

            View.DoneButton.Click += async (s, e) => {

                try {

                    if (operation != null) {
                        operation.ReportCompleted();
                    } else if (!await ApplicationView.GetForCurrentView().TryConsolidateAsync()) {
                        View.Status.Text = "Close this window to finish.";
                        View.StatusRow.Visibility = Visibility.Visible;
                    }

                } catch (Exception error) {

                    ActivationError.Report(error, null, message => {

                        View.Status.Text = "Couldn’t close the transfer. Close this window to finish. " + message;

                        View.StatusRow.Visibility = Visibility.Visible;
                    });
                }
            };

            View.CopyLinkButton.Click += (s, e) => {

                try {

                    var content = new DataPackage();

                    content.SetText(View.ShareLink.Text);
                    Clipboard.SetContent(content);
                    Clipboard.Flush();
                    View.CopyLinkButton.Content = "Copied!";

                } catch (Exception) {

                    View.CopyLinkButton.Content = "Try copying again";
                    View.Status.Text = "Couldn’t copy the link. Select the share link to copy it manually.";
                    View.StatusRow.Visibility = Visibility.Visible;
                }
            };
        }

        internal async Task UploadAsync(IReadOnlyList<SelectedFile<StorageFile>> files) {

            var progress = new TransferProgress(files.Count, files.Sum(file => (double)file.Size), value => {

                View.UploadProgress.Value = value;

                View.Percentage.Text = $"{value}%";
            });

            progress.ResetAttempt();

            var uploadUri = new Uri($"https://snapcopy.cc/api/upload/{_group:D}");

            for (var index = 0; index < files.Count; index++) {
                var selected = files[index];
                var fileSize = selected.Size;

                var error = await UploadRetry.RunAsync(async attempt => {

                    View.Status.Text = attempt == 0
                        ? $"Uploading {index + 1} of {files.Count} · {selected.Name}"
                        : $"Retrying {selected.Name} · retry 1 of 1";

                    using (var stream = await selected.File.OpenReadAsync())
                    using (var form = new HttpMultipartFormDataContent())
                    using (var progressLifetime = new CancellationTokenSource()) {
                        form.Add(new HttpStreamContent(stream), "file", selected.Name);

                        // Ignore notifications queued after this attempt has finished.
                        var progressToken = progressLifetime.Token;
                        var updates = new Progress<HttpProgress>(p => {

                            if (progressToken.IsCancellationRequested) {
                                return;
                            }

                            try {

                                progress.Report(fileSize, p.BytesSent, p.TotalBytesToSend);

                            } catch (Exception) {
                                // The view can close before its queued progress notification runs.
                                // Completion is still observed by the awaited upload task.
                            }
                        });

                        try {

                            using (var response = await Client
                                       .PostAsync(uploadUri, form)
                                       .AsTask(progressToken, updates)) {
                                response.EnsureSuccessStatusCode();

                                var receipt =
                                    Windows.Data.Json.JsonObject.Parse(await response.Content.ReadAsStringAsync());

                                if (string.IsNullOrEmpty(receipt.GetNamedString("encFilename"))) {
                                    throw new InvalidOperationException(
                                        "Snap Copy returned an incomplete upload receipt.");
                                }
                            }

                        } finally {

                            progressLifetime.Cancel();
                        }
                    }
                }, onAttemptFailed: progress.ResetAttempt);

                if (error == null) {
                    progress.Confirm(fileSize);
                } else {
                    _failures.Add($"{selected.Name}: {error.Message}");
                    View.FailureDetails.Text = string.Join("\n", _failures);
                    View.FailureDetails.Visibility = Visibility.Visible;
                }
            }

            ShowResult(progress.Uploaded);
        }

        private void ShowResult(int uploaded) {

            var failed = _failures.Count;

            View.UploadProgress.Visibility = Visibility.Collapsed;

            View.Percentage.Visibility = Visibility.Collapsed;

            View.Heading.Text = uploaded > 0 ? "Ready to share" : "Upload failed";

            View.Subtitle.Text = uploaded > 0
                ? $"{uploaded} {(uploaded == 1 ? "file" : "files")} uploaded. Scan the QR code to download."
                : "We couldn’t upload your files.";

            View.StateIcon.Glyph = uploaded > 0 ? "\uE73E" : "\uE7BA";

            View.Status.Text = failed > 0
                ? $"{failed} {(failed == 1 ? "file" : "files")} failed after one retry. Share {(failed == 1 ? "it" : "them")} again to retry."
                : "";

            View.StatusRow.Visibility = failed > 0 ? Visibility.Visible : Visibility.Collapsed;

            View.Actions.Visibility = Visibility.Visible;

            if (uploaded == 0) {
                View.CopyLinkButton.Visibility = Visibility.Collapsed;
                View.CopyColumn.Width = new GridLength(0);
                View.Actions.ColumnSpacing = 0;
                View.DoneButton.Focus(FocusState.Programmatic);

                return;
            }

            var link = $"https://snapcopy.cc/download/{_group:D}";

            View.ShareLink.Text = link;

            View.ShareContent.Visibility = Visibility.Visible;

            try {

                View.QrHost.Child = CreateQr(link);

            } catch (Exception) {

                View.QrSection.Visibility = Visibility.Collapsed;
                View.Subtitle.Text =
                    $"{uploaded} {(uploaded == 1 ? "file" : "files")} uploaded. Copy the link to share {(uploaded == 1 ? "it" : "them")}.";
                View.Status.Text = "Files uploaded. Couldn’t display the QR code; use Copy link to share them.";
                View.StatusRow.Visibility = Visibility.Visible;
            }

            View.DoneButton.Focus(FocusState.Programmatic);
        }

        private static Image CreateQr(string link) {

            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M)) {
                const int scale = 6;
                var modules = data.ModuleMatrix;
                var size = modules.Count * scale;
                var pixels = new byte[size * size * 4];

                for (var y = 0; y < size; y++) {
                    for (var x = 0; x < size; x++) {
                        var shade = modules[y / scale][x / scale] ? (byte)0 : (byte)255;
                        var offset = (y * size + x) * 4;

                        pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = shade;
                        pixels[offset + 3] = 255;
                    }
                }

                var bitmap = new WriteableBitmap(size, size);

                using (var output = bitmap.PixelBuffer.AsStream()) {
                    output.Write(pixels, 0, pixels.Length);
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
