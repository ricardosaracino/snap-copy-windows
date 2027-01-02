using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Data.Json;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    internal static class UploadPrivacy {

        // Increase this when the upload disclosure or data use materially changes.
        private const int ConsentVersion = 5;
        private const string ProductionDestination = "The Microsoft Store app sends selected files to snapcopy.cc over HTTPS.";
#if SNAPCOPY_LOCAL_SERVER
        private const string ConsentSetting = "LocalUploadConsentVersion";
        private const string UploadDestination = "Uploads go to " + TransferApi.Api + " on this PC over HTTP. " +
            "Download links and QR codes work only on this PC.";
#else
        private const string ConsentSetting = "UploadConsentVersion";
        private const string UploadDestination = ProductionDestination;
#endif

        private const string Disclosure =
            "With Standard Copy, the service and anyone with the link or QR code can read files, names and previews.\n\n" +
            "With Secure Copy, this device encrypts files, names and previews first. The service sees sizes and " +
            "encryption details. Recipients also need your key. Send it separately. Snap Copy can’t recover it.\n\n" +
            "A transfer receipt reports a download, not who opened it. Burn removes the shared copy after " +
            "confirmation. A browser may confirm before saving to disk.\n\n" +
            "Each file expires separately. Closing Snap Copy or starting a new transfer leaves uploads in place. " +
            "Keep your originals.";

        private static bool HasSavedApproval =>
            ApplicationData.Current.LocalSettings.Values.TryGetValue(ConsentSetting, out var version) &&
            version is int accepted && accepted == ConsentVersion;

        internal static bool TryCopyPrivateText(string value) {

            try {

                var data = new DataPackage();
                data.SetText(value);

                return Clipboard.SetContentWithOptions(data,
                    new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false });

            } catch (Exception) {

                // The clipboard can be temporarily unavailable.
                return false;
            }
        }

        internal static async Task<TransferMode?> ChooseSendModeAsync() {

            var panel = CreatePanel("Your files will upload automatically after approval.");
            var standard = new RadioButton { Content = "Standard Copy", IsChecked = true };
            var secure = new RadioButton { Content = "Secure Copy" };
            panel.Children.Add(standard);
            panel.Children.Add(secure);
            var dialog = CreateConfirmationDialog("How do you want to send these files?", panel, "Cancel", "Continue");
            if (await dialog.ShowAsync() != ContentDialogResult.Secondary) {
                return null;
            }

            return secure.IsChecked == true ? TransferMode.SendSecure : TransferMode.SendStandard;
        }

        internal static async Task<bool> EnsureConsentAsync(bool secure) {

            if (HasSavedApproval) {
                return true;
            }

            // UWP places the primary slot on the left. Only the right-hand Upload button grants consent.
            var title = secure ? "Upload with Secure Copy?" : "Upload with Standard Copy?";
            var content = await CreateContentAsync(UploadDestination, new Run {
                Text = "Select Private by Design to review this notice or reset your approval."
            });
            var dialog = CreateConfirmationDialog(title, content, "Cancel", "Upload");

            if (await dialog.ShowAsync() != ContentDialogResult.Secondary) {
                return false;
            }

            ApplicationData.Current.LocalSettings.Values[ConsentSetting] = ConsentVersion;

            return true;
        }

        internal static async Task ShowSettingsAsync() {

            var reset = new Hyperlink { Inlines = { new Run { Text = "Ask before uploading again" } } };
            var action = HasSavedApproval ? (Inline)reset :
                new Run { Text = "You’ll see this notice before your next upload." };
            var dialog = new ContentDialog {
                Title = "Privacy & sharing",
                Content = await CreateContentAsync(ProductionDestination + "\n\n" +
                    "Keep receive codes private. Anyone with the upload link can add, replace or delete files " +
                    "until receiving stops. Save selected files to Downloads or the folder you chose in File Explorer.", action),
                CloseButtonText = "Close",
                CloseButtonStyle = (Style)Application.Current.Resources["PrimaryButton"],
                // UWP replaces the default button's custom style with its own accent style.
                DefaultButton = ContentDialogButton.None
            };

            reset.Click += ResetApproval;

            try {

                await dialog.ShowAsync();

            } finally {

                reset.Click -= ResetApproval;
            }

            return;

            void ResetApproval(Hyperlink sender, HyperlinkClickEventArgs args) {

                ApplicationData.Current.LocalSettings.Values.Remove(ConsentSetting);
                dialog.Hide();
            }
        }

        internal static async Task<bool> ConfirmCancelUploadAsync(TransferProgress progress, CancellationToken finished) {

            var panel = CreatePanel("Stop uploading the remaining files? Files already uploaded will stay available at the same link.");
            var status = CreateMessage();
            panel.Children.Insert(0, status);
            var dialog = CreateConfirmationDialog("Cancel upload?", panel, "Continue", "Stop upload");
            UpdateCount();
            progress.FileConfirmed += UpdateCount;

            try {

                // The upload may finish while the user is deciding.
                using (finished.Register(dialog.Hide)) {
                    return await dialog.ShowAsync() == ContentDialogResult.Secondary;
                }

            } finally {

                progress.FileConfirmed -= UpdateCount;
            }

            void UpdateCount() {

                status.Text = progress.Summary;
            }
        }

        internal static Task<bool> ConfirmModeChangeAsync(bool home, bool selection, bool key) {

            var message = key ? "Your Secure Copy key will be discarded." : "";
            if (selection) {
                message = (key ? message + " " : "") + "Your file selection will be cleared. The original files will stay on your PC.";
            }

            return ConfirmAsync(message, home ? "Discard changes?" : "Switch modes?");
        }

        internal static Task<bool> AskToLeaveReceiveAsync(bool home) =>
            ConfirmAsync("Continuing will stop receiving and cancel any unfinished downloads. " +
                "You’ll lose access to unsaved files from this screen. Files already saved on your PC will stay in your folder.",
                home ? "Stop receiving?" : "Start a new transfer?");

        internal static Task<bool> ConfirmLeaveTransferAsync(bool uploading) {

            var message = uploading
                ? "Continuing will stop the upload. You won’t be able to copy the link from this screen."
                : "You won’t be able to reopen this link in Snap Copy. Copy it first if you need it.";

            return ConfirmAsync(message + " Uploaded files will stay available until they expire.",
                uploading ? "Stop uploading?" : "Leave this link?");
        }

        internal static Task<bool> ConfirmDeleteFileAsync(string name) =>
            ConfirmAsync($"Delete “{name}” from Snap Copy? Your original and copies already saved by others will stay in place.",
                "Delete shared copy?", "Delete");

        internal static Task<bool> ConfirmDeleteAllAsync() =>
            ConfirmAsync("This will delete all files from this transfer and stop the link from working. " +
                "Your originals and copies already saved by others will stay in place.", "Delete all shared files?", "Delete all");

        private static async Task<bool> ConfirmAsync(string message, string title = "Start a new transfer?", string action = "Continue") {

            var dialog = CreateConfirmationDialog(title, CreatePanel(message), "Cancel", action);

            return await dialog.ShowAsync() == ContentDialogResult.Secondary;
        }

        private static ContentDialog CreateConfirmationDialog(string title, StackPanel content,
            string leftButton, string rightButton) {

            return new ContentDialog {
                Title = title,
                Content = content,
                PrimaryButtonText = leftButton,
                PrimaryButtonStyle = (Style)Application.Current.Resources["ShareButton"],
                SecondaryButtonText = rightButton,
                SecondaryButtonStyle = (Style)Application.Current.Resources["PrimaryButton"],
                DefaultButton = ContentDialogButton.None
            };
        }

        private static TextBlock CreateMessage(string text = "") => new TextBlock {
            Text = text,
            Style = (Style)Application.Current.Resources["SupplementaryText"],
            TextWrapping = TextWrapping.Wrap
        };

        private static StackPanel CreatePanel(string message) {

            var panel = new StackPanel { Spacing = 12 };
            panel.Loaded += (sender, args) => ConfigureDialog(panel);
            panel.Children.Add(CreateMessage(message));

            return panel;
        }

        internal static void ConfigureDialog(StackPanel panel, double? preferredWidth = null) {

            if (!(VisualTreeHelper.GetParent(panel) is FrameworkElement presenter)) {
                return;
            }

            // Leave 12 px inside the card's 16 x 24 px window margin. Keep the overlay full size.
            if (presenter.FindName("BackgroundElement") is Border surface) {
                surface.MinWidth = 0;
                surface.MinHeight = 0;
                surface.Margin = new Thickness(28, 36, 28, 36);
                if (preferredWidth.HasValue) {
                    surface.HorizontalAlignment = HorizontalAlignment.Stretch;
                    surface.MaxWidth = preferredWidth.Value;
                }
            }

            if (presenter.FindName("ContentScrollViewer") is ScrollViewer content) {
                content.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            }

            if (!(presenter.FindName("CommandSpace") is Grid buttons)) {
                return;
            }

            // The CloseVisible state pins Close to the right half. Give it one column and balance its inset.
            if (presenter.FindName("CloseButton") is Button close && close.Visibility == Visibility.Visible) {
                buttons.ColumnDefinitions.Clear();
                buttons.Padding = new Thickness(close.Margin.Right, 0, close.Margin.Left, 0);

                return;
            }

            // The UWP dialog template already leaves 2 px on each side of the button gap.
            buttons.ColumnSpacing = 12 - 2 - 2;
        }

        private static async Task<StackPanel> CreateContentAsync(string destination, Inline action) {

            var settingsNow = TransferSettings.Current;
            var retention = settingsNow == null ? "" :
                settingsNow.UploadRetentionMinutes == 1 ? " Files normally stay available for 1 minute." :
                $" Files normally stay available for {settingsNow.UploadRetentionMinutes:N0} minutes.";
            var panel = CreatePanel("After approval, files you add upload automatically. New files join the same link while the transfer is open. " +
                "Choose Standard share or Secure share to show the QR code.\n\n" +
                $"Snap Copy checks public limits on startup. {destination}\n\n" + Disclosure + retention);

            var approval = CreateMessage();
            approval.Inlines.Add(new Run {
                Text = "Snap Copy remembers your approval on this device. "
            });
            approval.Inlines.Add(action);
            panel.Children.Add(approval);

            var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///AppSettings.json"));
            var settings = JsonObject.Parse(await FileIO.ReadTextAsync(file));
            var policyUrl = settings.GetNamedString("privacyPolicyUrl", "");

            if (string.IsNullOrWhiteSpace(policyUrl)) {
                return panel;
            }

            if (!Uri.TryCreate(policyUrl, UriKind.Absolute, out var policy) || policy.Scheme != Uri.UriSchemeHttps) {
                throw new InvalidOperationException("The privacy policy address must use HTTPS.");
            }

            panel.Children.Add(new HyperlinkButton {
                Content = "Read the privacy policy",
                Foreground = (Brush)Application.Current.Resources["SnapCopyAccentBrush"],
                NavigateUri = policy
            });

            return panel;
        }
    }
}
