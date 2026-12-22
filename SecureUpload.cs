using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace SnapCopy {
    // Stage only ciphertext, one original at a time. A network retry reopens the same encrypted bytes.
    internal sealed class SecureUpload {

        internal Guid Id { get; private set; }
        internal string Name { get; private set; }
        internal StorageFile File { get; private set; }
        internal byte[] Preview { get; private set; }

        internal async Task PrepareAsync(SecureTransfer secure, StorageFile original, string filename,
            StorageFolder folder, CancellationToken cancellation) {

            File = await folder.CreateFileAsync(Guid.NewGuid().ToString("N") + ".tmp");

            using (var source = await original.OpenStreamForReadAsync())
            using (var output = await File.OpenStreamForWriteAsync()) {
                await secure.EncryptAsync(source, output, filename, false, cancellation);
            }

            Id = secure.Id;
            Name = filename;
            cancellation.ThrowIfCancellationRequested();
            var preview = await CreatePreviewAsync(original, cancellation);

            if (preview == null) {
                return;
            }

            try {

                var capacity = checked((int)SecureTransfer.EncryptedSize((ulong)preview.Length));

                using (var input = new MemoryStream(preview))
                using (var output = new MemoryStream(capacity)) {
                    await secure.EncryptAsync(input, output, filename, true, cancellation);
                    // Reuse the exact-sized buffer without ever sending unused capacity.
                    Preview = output.Length == output.Capacity ? output.GetBuffer() : output.ToArray();
                }

            } finally {

                Array.Clear(preview, 0, preview.Length);
            }
        }

        internal async Task ClearAsync() {

            Preview = null;

            if (File != null) {
                try {

                    await File.DeleteAsync(StorageDeleteOption.PermanentDelete);

                } catch (Exception) {
                    // Windows can reclaim an inaccessible encrypted temporary file later.
                }

                File = null;
            }
        }

        private static async Task<byte[]> CreatePreviewAsync(StorageFile file, CancellationToken cancellation) {

            switch (file.ContentType) {
                case "image/png":
                case "image/jpeg":
                case "image/gif":
                case "image/webp":
                case "image/avif":
                    break;
                default:
                    return null;
            }

            try {

                using (var source = await file.OpenReadAsync().AsTask(cancellation)) {
                    var decoder = await BitmapDecoder.CreateAsync(source).AsTask(cancellation);
                    var scale = Math.Min(1, 640.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
                    var transform = new BitmapTransform {
                        ScaledWidth = Math.Max(1, (uint)Math.Round(decoder.PixelWidth * scale)),
                        ScaledHeight = Math.Max(1, (uint)Math.Round(decoder.PixelHeight * scale))
                    };
                    var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
                        transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb)
                        .AsTask(cancellation);

                    var rotated = decoder.OrientedPixelWidth != decoder.PixelWidth;
                    var width = (int)(rotated ? transform.ScaledHeight : transform.ScaledWidth);
                    var height = (int)(rotated ? transform.ScaledWidth : transform.ScaledHeight);
                    var bytes = pixels.DetachPixelData();

                    try {

                        return EncodeWebP(bytes, width, height);

                    } finally {

                        Array.Clear(bytes, 0, bytes.Length);
                    }
                }

            } catch (Exception) when (!cancellation.IsCancellationRequested) {

                // Missing codec or unusable image. The encrypted original is still downloadable.
                return null;
            }
        }

        private static byte[] EncodeWebP(byte[] pixels, int width, int height) {

            if (pixels.Length != width * height * 4) {
                return null;
            }

            var size = WebPEncodeBGRA(pixels, width, height, width * 4, 80, out var buffer).ToUInt64();

            try {

                if (size == 0 || size > 1048576) {
                    return null;
                }

                var result = new byte[size];
                Marshal.Copy(buffer, result, 0, result.Length);

                return result;

            } finally {

                WebPFree(buffer);
            }
        }

        [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern UIntPtr WebPEncodeBGRA(byte[] bgra, int width, int height, int stride, float quality,
            out IntPtr output);

        [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void WebPFree(IntPtr buffer);
    }
}
