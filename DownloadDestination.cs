using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;

namespace SnapCopy {
    internal static class DownloadDestination {

        private const string DownloadsToken = "SnapDownloads";

        internal static bool IsDownloads(string path, string downloads) =>
            !string.IsNullOrWhiteSpace(path) &&
            string.Equals(path.TrimEnd('\\'), downloads?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        internal static async Task<StorageFolder> GetDownloadsAsync(CancellationToken cancellation) {

            // DownloadsFolder.CreateFileAsync uses an app-specific directory in a packaged UWP app.
            // Keep the user's grant only while it points to the current Windows Downloads folder.
            var downloads = UserDataPaths.GetDefault().Downloads;
            var access = StorageApplicationPermissions.FutureAccessList;

            if (access.ContainsItem(DownloadsToken)) {
                StorageFolder remembered = null;

                try {

                    remembered = await access.GetFolderAsync(DownloadsToken);

                } catch (Exception) {
                    // A removed or inaccessible folder needs a new grant.
                }

                if (IsDownloads(remembered?.Path, downloads)) {
                    return remembered;
                }

                if (access.ContainsItem(DownloadsToken)) {
                    access.Remove(DownloadsToken);
                }
            }

            cancellation.ThrowIfCancellationRequested();

            // Start outside Downloads so the picker can select the folder itself, even when empty.
            var picker = new FolderPicker {
                SettingsIdentifier = DownloadsToken,
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                CommitButtonText = "Use Downloads",
                FileTypeFilter = { "*" }
            };
            var picked = await picker.PickSingleFolderAsync();

            cancellation.ThrowIfCancellationRequested();
            if (picked == null) {
                return null;
            }

            if (!IsDownloads(picked.Path, downloads)) {
                throw new ArgumentException("Select the Windows Downloads folder.");
            }

            access.AddOrReplace(DownloadsToken, picked);

            return picked;
        }
    }
}
