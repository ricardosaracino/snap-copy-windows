using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Foundation;
using Windows.Storage;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    public sealed partial class App {

        // Fit the QR code, a two-line share link and both actions without scrolling.
        private static readonly Size DefaultWindowSize = new Size(550, 728);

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
                CreatePreview();
            }

            Window.Current.Activate();
        }

        internal static PreviewView CreatePreview(ShareOperation operation = null) {

            if (Window.Current.Content == null) {
                ConfigureWindow();
            }

            var preview = new PreviewView(operation);

            Window.Current.Content = preview;

            return preview;
        }

        protected override async void OnShareTargetActivated(ShareTargetActivatedEventArgs args) {

            try {

                var operation = args.ShareOperation;
                var preview = CreatePreview(operation);
                Window.Current.Activate();
                var items = await operation.Data.GetStorageItemsAsync();

                operation.ReportDataRetrieved();
                await preview.AddFilesAsync(items);

            } catch (Exception error) {

                ActivationError.Report(error, message => args.ShareOperation.ReportError(message), ShowActivationError);
            }
        }

        internal static Task ShowTransferAsync(ShareOperation operation, IReadOnlyList<SelectedFile<StorageFile>> files,
            double totalBytes, SecureTransfer secure) {

            var transfer = new Transfer(operation, secure);

            operation?.ReportStarted();

            Window.Current.Content = new ScrollViewer {
                Background = transfer.View.Background,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = transfer.View
            };
            Window.Current.Activate();

            return transfer.UploadAsync(files, totalBytes);
        }

        protected override async void OnFileActivated(FileActivatedEventArgs args) {

            try {

                var receive = args.Verb == "SnapCopyReceive";
                if (receive && (args.Files.Count != 1 || !(args.Files[0] is StorageFolder))) {
                    throw new InvalidOperationException("Choose a single folder to receive files.");
                }

                if (Window.Current.Content is ScrollViewer viewer && viewer.Content is ShareView transfer) {
                    Window.Current.Activate();

                    if (!await transfer.ConfirmNewTransferAsync(receive)) {
                        return;
                    }
                }

                // Replacing ShareView stops any unfinished upload through its Unloaded handler.
                var preview = Window.Current.Content as PreviewView ?? CreatePreview();

                if (receive) {
                    Window.Current.Activate();
                    await preview.ReceiveHereAsync((StorageFolder)args.Files[0]);

                    return;
                }

                // Enter file review before the first frame, without waiting for file metadata.
                var reading = preview.AddFilesAsync(args.Files);
                Window.Current.Activate();
                await reading;

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowActivationError);
            }
        }

        internal static void ShowActivationError(string message) {

            var preview = Window.Current.Content as PreviewView ?? CreatePreview();

            preview.ShowNotice($"Unable to share. {message}");
            Window.Current.Activate();
        }

        private static void ConfigureWindow() {

            ButtonCursor.Attach(Window.Current.CoreWindow);
            var view = ApplicationView.GetForCurrentView();

            view.SetPreferredMinSize(new Size(360, 240));

            // Set the size before activation; changing transfer states must not resize it.
            // The ScrollViewer still handles smaller displays and longer result messages.
            view.TryResizeView(DefaultWindowSize);

            var titleBar = view.TitleBar;
            var background = ((SolidColorBrush)Current.Resources["SnapCopyWindowBrush"]).Color;
            ConfigureSelectionBrush(background);

            titleBar.BackgroundColor = background;
            titleBar.ForegroundColor = Colors.White;
            titleBar.ButtonBackgroundColor = background;
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.InactiveBackgroundColor = background;
            titleBar.InactiveForegroundColor = Colors.White;
            titleBar.ButtonInactiveBackgroundColor = background;
            titleBar.ButtonInactiveForegroundColor = Colors.White;
        }

        private static void ConfigureSelectionBrush(Color background) {

            var resources = Current.Resources;
            var accent = ((SolidColorBrush)resources["SnapCopyAccentBrush"]).Color;
            var selection = (SolidColorBrush)resources["SnapCopySelectionBrush"];

            // PasswordBox ignores transparency. Blend against the field to keep selected text legible.
            selection.Color = Blend(accent, background, 0.4);
        }

        private static Color Blend(Color from, Color to, double amount) {

            return Color.FromArgb(255, Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));

            byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        }
    }
}
