using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace SnapCopy {
    internal enum DownloadStatus {
        Pending,
        Saved,
        Failed
    }

    internal sealed class ReceiveItem : INotifyPropertyChanged {

        private bool _selected;
        private bool _downloading;
        private CancellationTokenSource _preview;
        private DownloadStatus _status;
        private readonly string _problem;
        private readonly Action _selectionChanged;

        internal ReceivedFile File { get; }
        internal long Size { get; }
        internal long Bytes { get; set; }
        internal bool Saved => Status == DownloadStatus.Saved;
        public string Name { get; }
        public string Details { get; }
        public string DownloadLabel => "Download " + Name;
        private bool Allowed { get; }
        public bool CanDownload => Allowed && !Downloading;
        public BitmapImage Preview { get; private set; }
        public event PropertyChangedEventHandler PropertyChanged;

        internal bool Downloading {
            get => _downloading;
            set {
                _downloading = value;
                Changed(nameof(CanDownload));
            }
        }

        public bool Selected {
            get => _selected;
            set {
                if (!Allowed || value == _selected) {
                    return;
                }

                _selected = value;
                Changed(nameof(Selected));
                _selectionChanged();
            }
        }

        public string StatusText => _problem ?? Status.ToString();
        public string StatusHint => Status == DownloadStatus.Failed
            ? "Check the folder, free space and connection, then try again." : null;

        public Brush StatusBrush {
            get {
                var resource = !Allowed || Status == DownloadStatus.Failed ? "SnapCopyErrorBrush"
                    : Saved ? "DownloadSavedBrush" : "DownloadPendingBrush";

                return (Brush)Application.Current.Resources[resource];
            }
        }

        internal DownloadStatus Status {
            get => _status;
            set {
                if (_status == value) {
                    return;
                }

                _status = value;
                Changed(nameof(StatusText));
                Changed(nameof(StatusHint));
                Changed(nameof(StatusBrush));
            }
        }

        internal ReceiveItem(ReceivedFile file, SecureTransfer key, DateTimeOffset now, Action selectionChanged) {

            File = file;
            _selectionChanged = selectionChanged;

            try {

                var name = file.DisplayName(key);
                Size = key == null ? file.Size : SecureTransfer.OriginalSize(file.Size);
                Allowed = ReceivedFile.SafeName(name);
                Name = Allowed ? name : "Unsupported filename";
                _problem = Allowed ? null : "Ask the sender to rename this file.";
                _selected = Allowed;
                var deadline = (DateTimeOffset.Now + (file.Expires - now)).ToString("t", CultureInfo.CurrentCulture);
                Details = $"{SelectedFile<StorageFile>.FormatSize(Size)} · Expires {deadline}";

            } catch (Exception) {

                Name = "Unavailable file";
                _problem = "Couldn’t verify this file.";
            }
        }

        internal void CancelPreview() => _preview?.Cancel();

        internal async Task LoadPreviewAsync(TransferApi api, SecureTransfer key, SemaphoreSlim slots) {

            if (!Allowed || !File.HasPreview || _preview != null) {
                return;
            }

            _preview = new CancellationTokenSource();
            var token = _preview.Token;
            var acquired = false;

            try {

                await slots.WaitAsync(token);
                acquired = true;
                using (var stream = new MemoryStream()) {
                    await api.DownloadAsync(File, key, stream, true, token);
                    stream.Position = 0;
                    var bitmap = new BitmapImage { DecodePixelWidth = 104 };
                    await bitmap.SetSourceAsync(stream.AsRandomAccessStream()).AsTask(token);
                    token.ThrowIfCancellationRequested();
                    Preview = bitmap;
                    Changed(nameof(Preview));
                }

            } catch (Exception) {
                // A canceled, missing or unsupported preview must not block the original.
            } finally {

                if (acquired) {
                    slots.Release();
                }

                _preview.Dispose();
                _preview = null;
            }
        }

        private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
