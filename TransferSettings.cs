using System;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace SnapCopy {
    internal sealed class TransferSettings {

        // Fetch once without blocking activation. Missing settings leave validation to the API.
        private static readonly Lazy<Task<TransferSettings>> Settings =
            new Lazy<Task<TransferSettings>>(() => Task.Run(() => TransferApi.GetEnvironmentAsync()));
        private static readonly (ulong Bytes, string Unit)[] Units = {
            (1073741824, "GiB"), (1000000000, "GB"), (1048576, "MiB"),
            (1000000, "MB"), (1024, "KiB"), (1000, "kB")
        };

        internal static void Load() => _ = Settings.Value;
        internal static TransferSettings Current => Settings.IsValueCreated && Settings.Value.Status == TaskStatus.RanToCompletion
            ? Settings.Value.Result : null;

        internal ulong MaxFileBytes { get; }
        internal ulong MaxFilesPerTransfer { get; }
        internal ulong MaxTransferBytes { get; }
        internal ulong UploadRetentionMinutes { get; }

        internal TransferSettings(double fileBytes, double files, double transferBytes, double minutes) {

            MaxFileBytes = PositiveInteger(fileBytes);
            MaxFilesPerTransfer = PositiveInteger(files);
            MaxTransferBytes = PositiveInteger(transferBytes);
            UploadRetentionMinutes = PositiveInteger(minutes);
        }

        private static ulong PositiveInteger(double value) {

            if (!(value >= 1 && value <= 9007199254740991 && value.Equals(Math.Truncate(value)))) {
                throw new ArgumentException("Invalid transfer setting.");
            }

            return (ulong)value;
        }

        // Skip only files that cannot fit on their own. The server accounts for other files and previews.
        internal static string Rejection(string name, ulong size, bool secure, TransferSettings settings) {

            if (Encoding.UTF8.GetByteCount(name) > (secure ? 151 : 191)) {
                return UploadError.Describe(400, "FILENAME_TOO_LONG", settings);
            }

            if (settings == null) {
                return null;
            }

            if (size > settings.MaxFileBytes) {
                return UploadError.Describe(413, "FILE_TOO_LARGE", settings);
            }

            return (secure ? SecureTransfer.EncryptedSize(size) : size) > settings.MaxTransferBytes
                ? UploadError.Describe(413, "TRANSFER_TOO_LARGE", settings)
                : null;
        }

        internal static string FormatLimit(ulong bytes) {

            foreach (var unit in Units) {
                if (bytes % unit.Bytes == 0) {
                    return $"{bytes / unit.Bytes} {unit.Unit}";
                }
            }

            return bytes == 1 ? "1 byte" : bytes.ToString("N0", CultureInfo.CurrentCulture) + " bytes";
        }
    }

    internal sealed class UploadError : Exception {

        internal int Status { get; }
        internal bool Rejected => Status == 400 || Status == 413 || Status == 415 || Status == 422;
        internal bool Unavailable => Status == 401 || Status == 403 || Status == 404 || Status == 409;

        internal static bool CanRetry(Exception error) =>
            !(error is UploadError api) || (!api.Rejected && !api.Unavailable && api.Status != 429);

        internal UploadError(int status, string code = null) : base(Describe(status, code, TransferSettings.Current)) {

            Status = status;
        }

        internal static string Describe(int status, string code, TransferSettings settings) {

            switch (status) {
                case 0:
                    return "No response received. Check your connection and try again.";
                case 400:
                    return code == "FILENAME_TOO_LONG"
                        ? "The filename is too long. Shorten it and choose the file again."
                        : "Check the file and its name, then try again.";
                case 401:
                case 403:
                case 404:
                case 409:
                    return "This transfer is unavailable. Start a new transfer.";
                case 408:
                case 504:
                    return "The request timed out. Try again.";
                case 413:
                    switch (code) {
                        case "FILE_TOO_LARGE":
                            return settings == null ? "The file is too large." :
                                $"File exceeds the maximum size of {TransferSettings.FormatLimit(settings.MaxFileBytes)}.";
                        case "TRANSFER_TOO_LARGE":
                            return settings == null ? "The transfer is too large." :
                                $"Transfer exceeds the maximum size of {TransferSettings.FormatLimit(settings.MaxTransferBytes)}.";
                        case "FILE_COUNT_EXCEEDED":
                            return settings == null ? "Too many files in this transfer." :
                                $"A transfer can contain up to {settings.MaxFilesPerTransfer:N0} " +
                                (settings.MaxFilesPerTransfer == 1 ? "file." : "files.");
                        case "STORAGE_FULL":
                            return "Server storage is full. Try again later.";
                        default:
                            return "This upload exceeds a file, transfer or storage limit.";
                    }
                case 415:
                    return "This upload format isn’t supported.";
                case 422:
                    return "The server couldn’t process this file.";
                case 500:
                    return "The server can’t save files right now. Try again later.";
                case 502:
                    return "The upload service is unavailable. Try again later.";
                case 503 when code == "UPLOAD_LIMIT_REACHED":
                    return "Too many uploads are in progress. Try again later.";
                case 503 when code == "TRANSFER_LIMIT_REACHED":
                    return "Too many transfers are active. Try again later.";
                case 429:
                case 503:
                    return "The server is busy. Try again in a moment.";
                default:
                    return $"Snap Copy couldn’t complete the request (HTTP {status}).";
            }
        }
    }
}
