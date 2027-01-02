using System;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace SnapCopy {
    public sealed partial class ShareView {

        private readonly Transfer _transfer;
        private readonly CopyLinkFeedback _copyLink;

        internal ShareView(Transfer transfer) {

            InitializeComponent();
            _transfer = transfer;
            _copyLink = new CopyLinkFeedback(label => SecondaryButtonText = label);
            Panel.Loaded += (sender, args) => UploadPrivacy.ConfigureDialog(Panel, preferredWidth: 384);
            Closed += (sender, args) => _copyLink.Stop();

            try {

                QrHost.Child = TransferQr.Create(transfer.Link);

            } catch (Exception) {

                QrSection.Visibility = Visibility.Collapsed;
                Feedback.Show("Couldn’t display the QR code. Copy the link instead.");
            }
        }

        private void OnCopyLink(ContentDialog sender, ContentDialogButtonClickEventArgs args) {

            var link = _transfer.Link;
            if (link == null) {
                return;
            }

            args.Cancel = true;

            try {

                var content = new DataPackage();
                content.SetText(link);
                Clipboard.SetContent(content);
                Clipboard.Flush();
                _copyLink.Show();
                if (QrSection.Visibility == Visibility.Visible) {
                    Feedback.Show(null);
                }

            } catch (Exception) {

                _copyLink.Stop();
                SecondaryButtonText = "Try again";
                Feedback.Show("Couldn’t copy the link. Please try again.");
            }
        }
    }
}
