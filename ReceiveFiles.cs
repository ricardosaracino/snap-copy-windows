using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Web.Http;

namespace SnapCopy {
    internal sealed class ReceivedFile {

        internal string Slug { get; }
        internal string Name { get; }
        internal long Size { get; }
        internal DateTimeOffset Expires { get; }
        internal bool HasPreview { get; }

        internal ReceivedFile(string slug, string name, long size, DateTimeOffset expires, bool preview) {

            Slug = slug;
            Name = name;
            Size = size;
            Expires = expires;
            HasPreview = preview;
        }

        // The same slug can be reused when an upload replaces an earlier file.
        internal bool Matches(ReceivedFile file) => Slug == file.Slug && Name == file.Name &&
            Size == file.Size && Expires == file.Expires && HasPreview == file.HasPreview;

        internal static bool SafeName(string name) {

            if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.EndsWith(".") || name.EndsWith(" ") ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Any(char.IsControl) ||
                name.Any(c => (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069'))) {
                return false;
            }

            var stem = name.Split('.')[0].TrimEnd();

            return !Regex.IsMatch(stem, @"\A(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³])\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    internal sealed partial class TransferApi {

        internal async Task<List<ReceivedFile>> FilesAsync(CancellationToken cancellation) {

            var files = new List<ReceivedFile>();
            await ReadListingAsync(cancellation, files);

            return files;
        }

        internal async Task<SecureTransfer> UnlockAsync(string key, CancellationToken cancellation) {

            var normalized = SecureTransfer.NormalizeKey(key);

            if (!Secure || normalized == null) {
                throw new InvalidOperationException("Enter the Secure Copy key.");
            }

            using (var request = Request(HttpMethod.Get, "manifest")) {
                var manifest = await SendAsync(request, cancellation, 200);

                return await Task.Run(() => new SecureTransfer(_id, Encoding.UTF8.GetBytes(normalized), manifest),
                    cancellation);
            }
        }

        internal async Task<string> SaveAsync(ReceivedFile file, SecureTransfer key, StorageFolder folder,
            CancellationToken cancellation, IProgress<long> progress = null) {

            var name = Secure ? key?.DecryptName(file.Slug) : file.Name;

            if (!ReceivedFile.SafeName(name)) {
                throw new InvalidDataException("Invalid filename.");
            }

            cancellation.ThrowIfCancellationRequested();

            if (folder == null) {
                throw new InvalidOperationException("A download destination is required.");
            }

            // CreateFileAsync can recreate a deleted folder. Check the destination before writing.
            if (!string.IsNullOrEmpty(folder.Path)) {
                try {

                    await StorageFolder.GetFolderFromPathAsync(folder.Path).AsTask(cancellation);

                } catch (UnauthorizedAccessException) {
                    // Windows can grant access to the folder object without granting path access.
                }
            }

            StorageFile temp = null;

            try {

                // Use the brokered destination for both writes and rename. A canceled download never
                // replaces an existing user file, even when two simultaneous saves have the same name.
                var partName = Guid.NewGuid().ToString("N") + ".part";
                temp = await folder.CreateFileAsync(partName, CreationCollisionOption.FailIfExists);

                using (var output = await temp.OpenStreamForWriteAsync()) {
                    await DownloadAsync(file, key, output, false, cancellation, progress);
                    await output.FlushAsync(cancellation);
                }

                cancellation.ThrowIfCancellationRequested();
                await temp.RenameAsync(name, NameCollisionOption.GenerateUniqueName);
                var saved = temp.Name;
                temp = null;

                return saved;

            } finally {

                if (temp != null) {
                    await temp.DeleteAsync(StorageDeleteOption.PermanentDelete);
                }
            }
        }

        internal async Task DownloadAsync(ReceivedFile file, SecureTransfer key, Stream output, bool preview,
            CancellationToken cancellation, IProgress<long> progress = null) {

            if (Secure != (key != null) || (key != null && key.Id != _id) || !ValidSlug(file.Slug) ||
                file.Expires <= Now || (preview && !file.HasPreview)) {
                throw new InvalidOperationException("File unavailable.");
            }

            var route = preview ? "thumbnail" : "download";
            var uri = new Uri($"{_baseUrl}/{route}/{_id:D}/{file.Slug}");

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri)) {
                timeout.CancelAfter(TimeSpan.FromSeconds(preview ? 15 : 600));
                var token = timeout.Token;

                using (var response = await _client.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead).AsTask(token)) {
                    if (response.StatusCode != HttpStatusCode.Ok) {
                        throw new UploadError((int)response.StatusCode);
                    }

                    var size = checked((long)(response.Content.Headers.ContentLength ?? throw new InvalidDataException()));

                    if (preview ? size <= 0 || size > 1048617 : size != file.Size) {
                        throw new InvalidDataException("File size changed.");
                    }

                    using (var input = (await response.Content.ReadAsInputStreamAsync().AsTask(token)).AsStreamForRead()) {
                        if (Secure) {
                            await key.DecryptAsync(input, output, file.Slug, size, preview, token, progress);
                        } else {
                            await CopyAsync(input, output, size, token, progress);
                        }
                    }
                }

                // The server uses the same download path for replacements. Recheck the reviewed
                // version before publishing the temporary file, including same-size replacements.
                if (!preview && !(await FilesAsync(token)).Any(file.Matches)) {
                    throw new InvalidDataException("The file changed. Review the new version before downloading.");
                }
            }
        }

        private static async Task CopyAsync(Stream input, Stream output, long size, CancellationToken cancellation,
            IProgress<long> progress) {

            var buffer = new byte[81920];
            var step = Math.Max(buffer.Length, size / 100);
            long total = 0, reported = 0;
            int count;

            while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false)) > 0) {
                total += count;

                if (total > size) {
                    throw new InvalidDataException("Unexpected file size.");
                }

                await output.WriteAsync(buffer, 0, count, cancellation).ConfigureAwait(false);

                if (total < size && total - reported < step) {
                    continue;
                }

                progress?.Report(total);
                reported = total;
            }

            if (total != size) {
                throw new EndOfStreamException("Incomplete download.");
            }
        }
    }
}
