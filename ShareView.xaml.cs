using System;
using System.Threading.Tasks;
using Windows.UI.Xaml;

namespace SnapCopy {
    public sealed partial class ShareView {

        private Task<bool> _newTransferPrompt;

        public ShareView() {

            InitializeComponent();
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
