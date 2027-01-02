using System;

namespace SnapCopy {
    // One instance per selection. Only a successful receipt confirms a file.
    internal sealed class TransferProgress {

        private int _fileCount;
        private double _totalBytes;
        private readonly Action<int> _display;
        private double _confirmedBytes;
        private int _percent = -1;

        internal int Total { get; }
        internal int Uploaded { get; private set; }
        private static string FileCount(int count, int total) => $"{count} of {total} {(total == 1 ? "file" : "files")}";
        private string UploadCount => $"{FileCount(Uploaded, Total)} uploaded";
        internal string Summary => UploadCount + ".";

        internal (string Uploads, string Failures, string Receipts) ResultSummary(int failed, int transferred, int burned) =>
            ResultSummary(Uploaded, Total, failed, transferred, burned);

        internal static (string Uploads, string Failures, string Receipts) ResultSummary(int uploaded, int total, int failed, int transferred, int burned) =>
            ($"{FileCount(uploaded, total)} uploaded · ", $"{failed} failed", $" · {transferred} transferred · {burned} burned");

        internal static (string Saves, string Failures, string Burns) SaveSummary(int saved, int total, int failed, int burned) =>
            ($"{FileCount(saved, total)} saved · ", $"{failed} failed", $" · {burned} burned");

        internal event Action FileConfirmed;

        internal TransferProgress(int fileCount, double totalBytes, Action<int> display) {

            Total = _fileCount = fileCount;
            _totalBytes = totalBytes;
            _display = display;
        }

        internal void Report(ulong fileSize, ulong bytesSent, ulong? requestSize) {

            // The request size includes multipart headers. Count only the file's share of the batch.
            var total = requestSize.GetValueOrDefault();
            var current = total > 0
                ? fileSize * Math.Min(1, (double)bytesSent / total)
                : Math.Min(fileSize, bytesSent);

            Update(current);
        }

        internal void Confirm(ulong fileSize) {

            _confirmedBytes += fileSize;
            Uploaded++;
            FileConfirmed?.Invoke();

            Update(0);
        }

        internal void Reject(ulong fileSize) {

            _fileCount--;
            _totalBytes -= fileSize;

            if (_fileCount > 0) {
                ResetAttempt();
            }
        }

        internal void ResetAttempt() => Update(0, reset: true);

        private void Update(double currentBytes, bool reset = false) {

            var fraction = _totalBytes > 0
                ? (_confirmedBytes + currentBytes) / _totalBytes
                : (double)Uploaded / _fileCount;
            var percent = Uploaded == _fileCount ? 100 : Math.Min(99, (int)(fraction * 100));

            // Only an explicit retry reset can take back unconfirmed progress.
            if (percent == _percent || (!reset && percent < _percent)) {
                return;
            }

            _percent = percent;

            _display(percent);
        }
    }
}
