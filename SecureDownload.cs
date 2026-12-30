using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;

namespace SnapCopy {
    internal sealed partial class SecureTransfer {

        // Check the fixed v2 parameters before spending any memory on a key supplied by the receiver.
        private static void ValidateManifest(JsonObject manifest) {

            var kdf = manifest.GetNamedObject("kdf");

            if (manifest.Count != 5 || !manifest.GetNamedNumber("version").Equals(2d) || kdf.Count != 3 ||
                kdf.GetNamedString("algorithm") != "Argon2id" || !kdf.GetNamedNumber("iterations").Equals(2d) ||
                !kdf.GetNamedNumber("memoryMiB").Equals(64d)) {
                throw new InvalidDataException("Invalid Secure Copy manifest.");
            }
        }

        private static byte[] Decode(string token, int length) {

            if (token.Length != (length * 4 + 2) / 3) {
                throw new InvalidDataException("Invalid encrypted value.");
            }

            var bytes = Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/')
                .PadRight((token.Length + 3) / 4 * 4, '='));

            if (bytes.Length != length || Token(bytes) != token) {
                throw new InvalidDataException("Invalid encrypted value.");
            }

            return bytes;
        }

        private static void Open(byte[] ciphertext, byte[] output, byte[] aad, byte[] nonce, byte[] key) {

            if (ciphertext.Length != output.Length + 16 ||
                Sodium.crypto_aead_xchacha20poly1305_ietf_decrypt(output, out var written, IntPtr.Zero,
                    ciphertext, (ulong)ciphertext.Length, aad, (ulong)aad.Length, nonce, key) != 0 ||
                written != (ulong)output.Length) {
                throw new InvalidDataException("Couldn’t unlock this transfer. Check the key and try again.");
            }
        }

        internal static bool ValidEncryptedName(string filename) => Regex.IsMatch(filename, @"\A[A-Za-z0-9_-]{55,255}\z");

        internal string DecryptName(string filename) {

            EnsureOpen();

            if (!ValidEncryptedName(filename)) {
                throw new InvalidDataException("Invalid encrypted filename.");
            }

            var bytes = Decode(filename, filename.Length * 3 / 4);
            var plain = new byte[bytes.Length - 40];

            try {

                Open(bytes.Skip(24).ToArray(), plain, _nameContext, bytes.Take(24).ToArray(), _nameKey);

                return new UTF8Encoding(false, true).GetString(plain);

            } finally {

                Clear(plain);
            }
        }

        internal static long OriginalSize(long wireSize) {

            if (wireSize < StreamHeaderSize + RecordOverhead) {
                throw new InvalidDataException("Invalid encrypted file size.");
            }

            var payload = wireSize - StreamHeaderSize;
            var records = 1 + (payload - 1) / (ChunkSize + RecordOverhead);
            var size = payload - RecordOverhead * records;

            return EncryptedSize((ulong)size) == (ulong)wireSize
                ? size : throw new InvalidDataException("Invalid encrypted file size.");
        }

        private static async Task ReadExactlyAsync(Stream input, byte[] buffer, int count, CancellationToken cancellation) {

            var offset = 0;

            while (offset < count) {
                var n = await input.ReadAsync(buffer, offset, count - offset, cancellation).ConfigureAwait(false);

                if (n == 0) {
                    throw new EndOfStreamException("Incomplete file.");
                }

                offset += n;
            }
        }

        internal async Task DecryptAsync(Stream source, Stream output, string filename, long wireSize, bool preview,
            CancellationToken cancellation, IProgress<long> progress = null) {

            EnsureOpen();
            var size = OriginalSize(wireSize);

            var (aad, state, header, plain, record) = CreateStreamBuffers(filename, preview, size);

            try {

                await ReadExactlyAsync(source, header, header.Length, cancellation).ConfigureAwait(false);
                EnsureOpen();

                if (Sodium.crypto_secretstream_xchacha20poly1305_init_pull(state, header, _streamKey) != 0) {
                    throw new InvalidDataException("Invalid Secure Copy header.");
                }

                long done = 0;

                do {
                    cancellation.ThrowIfCancellationRequested();
                    var count = (int)Math.Min(size - done, ChunkSize);
                    var recordSize = count + RecordOverhead;
                    await ReadExactlyAsync(source, record, recordSize, cancellation).ConfigureAwait(false);

                    if (Sodium.crypto_secretstream_xchacha20poly1305_pull(state, plain, out var written, out var tag,
                        record, (ulong)recordSize, aad, (ulong)aad.Length) != 0 ||
                        written != (ulong)count || tag != (done + count == size ? FinalTag : MessageTag)) {
                        throw new InvalidDataException("Couldn’t verify the encrypted file.");
                    }

                    await output.WriteAsync(plain, 0, count, cancellation).ConfigureAwait(false);
                    done += count;
                    progress?.Report(done);
                } while (done < size);

                if (await source.ReadAsync(record, 0, 1, cancellation).ConfigureAwait(false) != 0) {
                    throw new InvalidDataException("Unexpected data after final record.");
                }

            } finally {

                Clear(state);
                Clear(plain);
            }
        }

        private static partial class Sodium {

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_aead_xchacha20poly1305_ietf_decrypt([Out] byte[] output, out ulong written,
                IntPtr secretNonce, byte[] message, ulong length, byte[] aad, ulong aadLength, byte[] nonce, byte[] key);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_secretstream_xchacha20poly1305_init_pull([Out] byte[] state,
                byte[] header, byte[] key);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_secretstream_xchacha20poly1305_pull([In, Out] byte[] state,
                [Out] byte[] output, out ulong written, out byte tag, byte[] record, ulong length, byte[] aad, ulong aadLength);
        }
    }
}
