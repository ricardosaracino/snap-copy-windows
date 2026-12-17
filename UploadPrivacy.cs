using System;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace SnapCopy {
    internal static class UploadPrivacy {

        // Increase this when the upload disclosure or data use materially changes.
        private const int ConsentVersion = 2;
        private const string ConsentSetting = "UploadConsentVersion";

        private const string Disclosure =
            "Snap Copy sends the selected files, their names, sizes and a sharing ID to snapcopy.cc over HTTPS. " +
            "The service can read the files and creates previews for supported images. " +
            "Anyone with the link or QR code can see the names and previews and download the files.\n\n" +
            "Cleanup is scheduled after about an hour. Timing can vary. " +
            "Closing this window does not delete uploads. Keep your own copies.";

        internal static async Task<bool> EnsureConsentAsync() {

            var settings = ApplicationData.Current.LocalSettings.Values;

            if (settings.TryGetValue(ConsentSetting, out var version) && version is int accepted &&
                accepted == ConsentVersion) {
                return true;
            }

            var dialog = new ContentDialog {
                Title = "Upload files to Snap Copy?",
                Content = await CreateContentAsync(),
                PrimaryButtonText = "Upload files",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) {
                return false;
            }

            settings[ConsentSetting] = ConsentVersion;

            return true;
        }

        internal static async Task ShowSettingsAsync() {

            var dialog = new ContentDialog {
                Title = "Privacy & sharing",
                Content = await CreateContentAsync(),
                PrimaryButtonText = "Ask before uploading again",
                CloseButtonText = "Close",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary) {
                ApplicationData.Current.LocalSettings.Values.Remove(ConsentSetting);
            }
        }

        private static async Task<StackPanel> CreateContentAsync() {

            var panel = new StackPanel { Spacing = 12 };

            panel.Children.Add(new TextBlock { Text = Disclosure, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock {
                Text =
                    "Choosing Upload files lets future shares upload automatically on this device. " +
                    "You can reset this choice in Privacy & sharing. This only affects future transfers.",
                TextWrapping = TextWrapping.Wrap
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
