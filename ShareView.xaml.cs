using System;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    internal abstract partial class BurnOption {

        public Brush FlameBrush => (Brush)Application.Current.Resources[Burn ? "DownloadPendingBrush" : "SnapCopyMutedBrush"];
    }

    internal sealed partial class SharedFile {

        public Brush StatusBrush => (Brush)Application.Current.Resources[Burned ? "SnapCopyErrorBrush" : "DownloadSavedBrush"];
        public Visibility ErrorVisibility => Error == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public sealed partial class ShareView {

        private Task<bool> _newTransferPrompt;
        internal event Action<SharedFile> BurnRequested;
        internal event Action<SharedFile> DeleteRequested;

        private void OnPageSizeChanged(object sender, SizeChangedEventArgs args) {

            if (ShareContent.Visibility != Visibility.Visible) {
                return;
            }

            // Reserve the measured header, messages and actions. Only the middle panel grows.
            FrameworkElement panel = Deliveries.Visibility == Visibility.Visible ? (FrameworkElement)Deliveries : QrSection;
            if (panel.Visibility == Visibility.Visible) {
                var available = Math.Floor(Page.ActualHeight - Layout.ActualHeight + panel.ActualHeight);
                Deliveries.Height = QrSection.Height = Math.Max(TransferQr.MinimumHeight, available);
            }
        }

        private void OnDeliverySizeChanged(object sender, SizeChangedEventArgs args) {

            var row = (Grid)sender;
            var actions = (StackPanel)row.FindName("RowActions");
            var narrow = args.NewSize.Width < 400;
            var actionRow = narrow ? 1 : 0;
            if (Grid.GetRow(actions) == actionRow) {
                return;
            }

            Grid.SetColumnSpan((StackPanel)row.FindName("FileInfo"), narrow ? 2 : 1);
            Grid.SetRow(actions, actionRow);
            Grid.SetColumn(actions, narrow ? 0 : 1);
            Grid.SetColumnSpan(actions, narrow ? 2 : 1);
        }

        private void OnBurnFile(object sender, RoutedEventArgs args) {

            if (sender is Button button && button.DataContext is SharedFile file && file.CanChange) {
                BurnRequested?.Invoke(file);
            }
        }

        private void OnDeleteFile(object sender, RoutedEventArgs args) {

            if (sender is Button button && button.DataContext is SharedFile file && file.CanDelete) {
                DeleteRequested?.Invoke(file);
            }
        }

        public ShareView() {

            InitializeComponent();
        }

        internal void ShowTotals(TransferProgress progress, int failed, int transferred, int burned) {

            var summary = progress.ResultSummary(failed, transferred, burned);
            var failures = new Run { Text = summary.Failures };
            if (failed > 0) {
                failures.Foreground = (Brush)Application.Current.Resources["SnapCopyErrorBrush"];
            }

            Subtitle.Inlines.Clear();
            Subtitle.Inlines.Add(new Run { Text = summary.Uploads });
            Subtitle.Inlines.Add(failures);
            Subtitle.Inlines.Add(new Run { Text = summary.Receipts });
        }

        internal async Task<bool> ConfirmNewTransferAsync(bool receive) {

            try {

                // Explorer can send several selections before the user answers.
                if (_newTransferPrompt == null || _newTransferPrompt.IsCompleted) {
                    _newTransferPrompt = UploadPrivacy.AskToStartNewTransferAsync(ShareContent.Visibility == Visibility.Visible, receive);
                }

                return await _newTransferPrompt;

            } catch (Exception) {

                // UWP can reject a second dialog while Cancel upload is open. Keep the transfer.
                return false;
            }
        }
    }
}
