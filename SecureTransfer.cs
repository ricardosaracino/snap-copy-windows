using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;

namespace SnapCopy {
    // Wire format shared with snap-copy-web/secure/secure-crypto.ts.
    // Only the name and stream subkeys survive initialization.
    internal sealed partial class SecureTransfer : IDisposable {

        private const int ChunkSize = 1024 * 1024;
        private const int StreamHeaderSize = 24;
        private const int RecordOverhead = 17;
        private const byte MessageTag = 0;
        private const byte FinalTag = 3;
        private static readonly byte[] Prefix = { (byte)'S', (byte)'C', (byte)'P', (byte)'2', 2, 64 };
        private static readonly byte[] KdfContext = Encoding.ASCII.GetBytes("SnapCopy");
        private readonly byte[] _nameKey = new byte[32];
        private readonly byte[] _streamKey = new byte[32];
        private readonly string _context;
        private readonly byte[] _nameContext;
        private bool _disposed;

        internal Guid Id { get; }
        internal string Manifest { get; }

        internal static ulong EncryptedSize(ulong size) =>
            checked(StreamHeaderSize + size + RecordOverhead * (size == 0 ? 1 : 1 + (size - 1) / ChunkSize));

        internal static bool KeysMatch(string key, string confirmation) {

            var normalized = NormalizeKey(key);

            return normalized != null && normalized == NormalizeKey(confirmation);
        }

        internal static string NormalizeKey(string key) {

            try {

                var normalized = key.Normalize();

                return Encoding.UTF8.GetByteCount(normalized) <= 1024 &&
                    normalized.Trim().Count(c => !char.IsLowSurrogate(c)) >= 4 ? normalized : null;

            } catch (ArgumentException) {

                // A text control can report part of a surrogate pair while editing.
                return null;
            }
        }

        internal static string GeneratePassphrase(IReadOnlyList<string> words) {

            if (words.Count != 2048) {
                throw new InvalidDataException("The passphrase word list is unavailable.");
            }

            var bytes = RandomBytes(12);

            return string.Join(" ", Enumerable.Range(0, 6).Select(i => words[BitConverter.ToUInt16(bytes, 2 * i) & 2047]));
        }

        internal SecureTransfer(Guid id, byte[] secret, JsonObject manifest = null) {

            Id = id;
            _context = $"snap-copy/v2/{id:D}/";
            var wrappingKey = new byte[32];
            var transferKey = new byte[32];

            try {

                if (Sodium.sodium_init() < 0 || secret.Length == 0 || secret.Length > 1024) {
                    throw new InvalidOperationException("Couldn’t initialize encryption.");
                }

                if (manifest != null) {
                    ValidateManifest(manifest);
                }

                var salt = manifest == null ? RandomBytes(16) : Decode(manifest.GetNamedString("salt"), 16);
                var nonce = manifest == null ? RandomBytes(24) : Decode(manifest.GetNamedString("nonce"), 24);
                Check(Sodium.crypto_pwhash(wrappingKey, 32, secret, (ulong)secret.Length, salt, 2,
                    (UIntPtr)(64 * 1024 * 1024), Sodium.crypto_pwhash_alg_argon2id13()));

                byte[] wrapped;
                var context = Context("wrap", salt, nonce);

                if (manifest == null) {
                    FillRandom(transferKey);
                    wrapped = Seal(transferKey, context, nonce, wrappingKey);
                } else {
                    wrapped = Decode(manifest.GetNamedString("wrappedTransferKey"), 48);
                    Open(wrapped, transferKey, context, nonce, wrappingKey);
                }

                _nameContext = Context("name", salt, nonce, wrapped);
                Check(Sodium.crypto_kdf_derive_from_key(_nameKey, (UIntPtr)32, 1, KdfContext, transferKey));
                Check(Sodium.crypto_kdf_derive_from_key(_streamKey, (UIntPtr)32, 2, KdfContext, transferKey));

                // All variable fields are unpadded Base64URL. No filename or user input goes in the manifest.
                Manifest = "{\"version\":2,\"kdf\":{\"algorithm\":\"Argon2id\",\"iterations\":2,\"memoryMiB\":64}," +
                    $"\"salt\":\"{Token(salt)}\",\"nonce\":\"{Token(nonce)}\",\"wrappedTransferKey\":\"{Token(wrapped)}\"}}";

            } catch {

                Dispose();

                throw;

            } finally {

                Clear(secret);
                Clear(wrappingKey);
                Clear(transferKey);
            }
        }

        internal string EncryptName(string name) {

            EnsureOpen();

            if (string.IsNullOrEmpty(name) || name == "." || name == ".." || name.IndexOfAny(new[] { '/', '\\', '\0' }) >= 0) {
                throw new InvalidDataException("Invalid filename.");
            }

            var nonce = RandomBytes(24);
            var bytes = Encoding.UTF8.GetBytes(name);

            try {

                return Token(nonce.Concat(Seal(bytes, _nameContext, nonce, _nameKey)).ToArray());

            } finally {

                Clear(bytes);
            }
        }

        internal async Task EncryptAsync(Stream source, Stream output, string filename, bool preview,
            CancellationToken cancellation) {

            EnsureOpen();
            var remaining = source.Length - source.Position;

            var (aad, state, header, input, record) = CreateStreamBuffers(filename, preview, remaining);

            try {

                Check(Sodium.crypto_secretstream_xchacha20poly1305_init_push(state, header, _streamKey));
                await output.WriteAsync(header, 0, header.Length, cancellation).ConfigureAwait(false);

                // Even an empty file needs one authenticated final record. Short reads are not frame boundaries.
                do {
                    cancellation.ThrowIfCancellationRequested();
                    var count = (int)Math.Min(remaining, ChunkSize);
                    await ReadExactlyAsync(source, input, count, cancellation).ConfigureAwait(false);
                    remaining -= count;
                    Check(Sodium.crypto_secretstream_xchacha20poly1305_push(state, record, out var written, input,
                        (ulong)count, aad, (ulong)aad.Length, remaining == 0 ? FinalTag : MessageTag));
                    await output.WriteAsync(record, 0, checked((int)written), cancellation).ConfigureAwait(false);
                } while (remaining > 0);

            } finally {

                Clear(state);
                Clear(input);
            }
        }

        private (byte[] Aad, byte[] State, byte[] Header, byte[] Plain, byte[] Record) CreateStreamBuffers(
            string filename, bool preview, long remaining) {

            if (preview && remaining > ChunkSize) {
                throw new InvalidDataException("Preview too large.");
            }

            var aad = Encoding.UTF8.GetBytes(_context + (preview ? "preview/" : "file/") + filename);
            var state = new byte[checked((int)Sodium.crypto_secretstream_xchacha20poly1305_statebytes())];
            var plain = new byte[Math.Max(1, Math.Min(remaining, ChunkSize))];

            return (aad, state, new byte[StreamHeaderSize], plain, new byte[plain.Length + RecordOverhead]);
        }

        private byte[] Context(string purpose, params byte[][] parts) =>
            Encoding.UTF8.GetBytes(_context + purpose).Concat(Prefix).Concat(parts.SelectMany(bytes => bytes)).ToArray();

        private static byte[] Seal(byte[] input, byte[] aad, byte[] nonce, byte[] key) {

            var output = new byte[input.Length + 16];
            Check(Sodium.crypto_aead_xchacha20poly1305_ietf_encrypt(output, out _, input, (ulong)input.Length,
                aad, (ulong)aad.Length, IntPtr.Zero, nonce, key));

            return output;
        }

        private static string Token(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] RandomBytes(int length) {

            var bytes = new byte[length];
            FillRandom(bytes);

            return bytes;
        }

        private static void FillRandom(byte[] bytes) {

            using (var generator = RandomNumberGenerator.Create()) {
                generator.GetBytes(bytes);
            }
        }

        private static void Check(int result) {

            if (result != 0) {
                throw new InvalidOperationException("Couldn’t encrypt the transfer.");
            }
        }

        private void EnsureOpen() {

            if (_disposed) {
                throw new ObjectDisposedException(nameof(SecureTransfer));
            }
        }

        private static void Clear(byte[] value) => Array.Clear(value, 0, value.Length);

        public void Dispose() {

            _disposed = true;
            Clear(_nameKey);
            Clear(_streamKey);
        }

        private static partial class Sodium {

            private const string Library = "libsodium.dll";

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sodium_init();

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_pwhash_alg_argon2id13();

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_pwhash([Out] byte[] output, ulong length, byte[] password, ulong size,
                byte[] salt, ulong iterations, UIntPtr memory, int algorithm);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_kdf_derive_from_key([Out] byte[] output, UIntPtr length, ulong id,
                byte[] context, byte[] masterKey);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_aead_xchacha20poly1305_ietf_encrypt([Out] byte[] output, out ulong written,
                byte[] message, ulong length, byte[] aad, ulong aadLength, IntPtr secretNonce, byte[] nonce, byte[] key);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern UIntPtr crypto_secretstream_xchacha20poly1305_statebytes();

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_secretstream_xchacha20poly1305_init_push([Out] byte[] state,
                [Out] byte[] header, byte[] key);

            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int crypto_secretstream_xchacha20poly1305_push([In, Out] byte[] state,
                [Out] byte[] output, out ulong written, byte[] message, ulong length, byte[] aad, ulong aadLength, byte tag);
        }
    }
}
