using System;
using Windows.UI.Xaml;

namespace SnapCopy {
    internal enum TransferMode {
        Home,
        SendStandard,
        ReceiveStandard,
        SendSecure,
        ReceiveSecure
    }

    public sealed partial class TransferHeader {

        private TransferMode _mode = TransferMode.SendStandard;

        internal event Action<TransferMode> Requested;

        public TransferHeader() {

            InitializeComponent();
        }

        internal void SetMode(TransferMode mode) {

            _mode = mode;
            ModeButton.Content = mode == TransferMode.ReceiveStandard ? ReceiveStandard.Text
                : mode == TransferMode.SendSecure ? SendSecure.Text
                : mode == TransferMode.ReceiveSecure ? ReceiveSecure.Text : SendStandard.Text;
        }

        internal void RestrictToSending() {

            HomeButton.IsEnabled = false;
            ReceiveStandard.Visibility = ReceiveSecure.Visibility = Visibility.Collapsed;
        }

        private void OnHome(object sender, RoutedEventArgs args) => Requested?.Invoke(TransferMode.Home);

        private void OnModeMenu(object sender, RoutedEventArgs args) => ModeMenu.ShowAt(ModeButton);

        private void OnModeSelected(object sender, RoutedEventArgs args) {

            var mode = sender == ReceiveStandard ? TransferMode.ReceiveStandard
                : sender == SendSecure ? TransferMode.SendSecure
                : sender == ReceiveSecure ? TransferMode.ReceiveSecure : TransferMode.SendStandard;

            if (mode != _mode) {
                Requested?.Invoke(mode);
            }
        }
    }
}
