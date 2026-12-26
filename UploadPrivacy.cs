using System;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    internal static class UploadPrivacy {

        // Increase this when the upload disclosure or data use materially changes.
        private const int ConsentVersion = 3;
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
            "Each file expires separately. Closing Snap Copy or starting a new transfer leaves uploads in place. " +
            "Keep your originals.";

        private static bool HasSavedApproval =>
            ApplicationData.Current.LocalSettings.Values.TryGetValue(ConsentSetting, out var version) &&
            version is int accepted && accepted == ConsentVersion;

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
                Content = await CreateContentAsync(ProductionDestination, action),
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

        internal static async Task<bool> AskToContinueAsync(int uploaded, int total) {

            var status = uploaded == 0 ? "No files have finished uploading yet." :
                $"{uploaded} of {total} {(total == 1 ? "file" : "files")} uploaded.";
            var message = status + " Files already uploaded stay on the server until they expire.\n\n" +
                "Select Close to exit Snap Copy or Continue to finish the upload.";
            var dialog = CreateConfirmationDialog("Cancel upload?", CreatePanel(message), "Close", "Continue");

            return await dialog.ShowAsync() != ContentDialogResult.Primary;
        }

        internal static async Task<bool> AskToStartNewTransferAsync(bool linkVisible) {

            var message = linkVisible
                ? "Continuing will close this screen and open the new files for review. " +
                    "Select Cancel if you need to copy the current link first."
                : "Continuing will stop any upload in progress and open the new files for review. " +
                    "Files already uploaded stay on the server until they expire.";
            var dialog = CreateConfirmationDialog("Start a new transfer?", CreatePanel(message), "Cancel", "Continue");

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

        private static StackPanel CreatePanel(string message) {

            var panel = new StackPanel { Spacing = 12 };
            panel.Loaded += OnContentLoaded;
            panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });

            return panel;
        }

        private static void OnContentLoaded(object sender, RoutedEventArgs args) {

            if (!(VisualTreeHelper.GetParent((StackPanel)sender) is FrameworkElement presenter) ||
                !(presenter.FindName("CommandSpace") is Grid buttons)) {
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
            var panel = CreatePanel($"Snap Copy checks public limits on startup. {destination}\n\n" + Disclosure + retention);

            panel.Children.Add(new TextBlock {
                TextWrapping = TextWrapping.Wrap,
                Inlines = {
                    new Run {
                        Text = "Choose Standard Share or Secure Share to start each transfer. " +
                            "Snap Copy remembers your approval on this device. "
                    },
                    action
                }
            });

            var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///AppSettings.json"));
            var settings = JsonObject.Parse(await FileIO.ReadTextAsync(file));
            var policyUrl = settings.GetNamedString("privacyPolicyUrl", "");

            if (string.IsNullOrWhiteSpace(policyUrl)) {
                return panel;
            }

            if (!Uri.TryCreate(policyUrl, UriKind.Absolute, out var policy) || policy.Scheme != Uri.UriSchemeHttps) {
                throw new InvalidOperationException("The privacy policy address must use HTTPS.");
            }

            panel.Children.Add(new HyperlinkButton { Content = "Read the privacy policy", NavigateUri = policy });

            return panel;
        }
    }
}
