using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.ApplicationModel.Core;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace SnapCopy {
    public sealed partial class SecureKeyView {

        private readonly TaskCompletionSource<SecureTransfer> _result =
            new TaskCompletionSource<SecureTransfer>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TextCommandBarFlyout _copyMenu = GetCopyMenu();
        private readonly bool _hasSelection;
        private string[] _words;

        internal Task<SecureTransfer> Result => _result.Task;
        internal TransferMode NextMode { get; private set; } = TransferMode.SendStandard;

        internal SecureKeyView(bool canReturnHome, bool hasSelection) {

            InitializeComponent();
            Header.SetMode(TransferMode.SendSecure);
            Header.Requested += OnNavigate;
            if (!canReturnHome) {
                Header.RestrictToSending();
            }

            _hasSelection = hasSelection;
            var copy = new AppBarButton { Label = "Copy key", Icon = new SymbolIcon(Symbol.Copy) };
            copy.Click += (s, e) => {
                if (_copyMenu.Target is PasswordBox field) {
                    CopyKey(field);
                }
            };
            _copyMenu.PrimaryCommands.Add(copy);
            Loaded += (s, e) => Key.Focus(FocusState.Programmatic);
            Unloaded += (s, e) => {
                Key.Password = Confirmation.Password = "";
                _copyMenu.PrimaryCommands.Remove(copy);
                Close(null);
            };
            PreviewKeyDown += (s, e) => {
                if (!IsHitTestVisible) {
                    e.Handled = true;
                }
            };
        }

        private static TextCommandBarFlyout GetCopyMenu() {

            // Keep the native flyout on its owning UI thread. Releasing it on the finalizer thread can crash XAML.
            const string name = "SecureKeyView.CopyMenu";
            var properties = CoreApplication.GetCurrentView().Properties;

            if (properties.TryGetValue(name, out var existing)) {
                return (TextCommandBarFlyout)existing;
            }

            var menu = new TextCommandBarFlyout();
            properties[name] = menu;

            return menu;
        }

        private void OnCancel(object sender, RoutedEventArgs args) => Close(null);

        private async void OnNavigate(TransferMode target) {

            try {

                var hasKey = Key.Password.Length > 0 || Confirmation.Password.Length > 0;
                var loseSelection = _hasSelection && target != TransferMode.SendStandard;
                if ((loseSelection || hasKey) && !await UploadPrivacy.ConfirmModeChangeAsync(target == TransferMode.Home, loseSelection, hasKey)) {
                    return;
                }

                NextMode = target;
                Close(null);

            } catch (Exception error) {

                ActivationError.Report(error, null, ShowError);
            }
        }

        private void Close(SecureTransfer transfer) {

            if (!_result.TrySetResult(transfer)) {
                transfer?.Dispose();
            }
        }

        private void OnReveal(object sender, RoutedEventArgs args) {

            SetRevealMode(Key, ShowKey.IsChecked == true);
            SetRevealMode(Confirmation, ShowConfirmation.IsChecked == true);
        }

        private void SetRevealMode(PasswordBox field, bool visible) {

            field.PasswordRevealMode = visible ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;

            if (!visible) {
                field.ClearValue(ContextFlyoutProperty);
                field.ClearValue(PasswordBox.SelectionFlyoutProperty);

                return;
            }

            // PasswordBox keeps its native paste commands but doesn't provide Copy when revealed.
            field.ContextFlyout = field.SelectionFlyout = _copyMenu;
        }

        private void OnKeyShortcut(object sender, KeyRoutedEventArgs args) {

            if (args.Key != VirtualKey.C && args.Key != VirtualKey.Insert) {
                return;
            }

            var window = Window.Current.CoreWindow;

            if ((window.GetKeyState(VirtualKey.Control) & CoreVirtualKeyStates.Down) == 0 ||
                (window.GetKeyState(VirtualKey.Menu) & CoreVirtualKeyStates.Down) != 0) {
                return;
            }

            args.Handled = true;
            CopyKey((PasswordBox)sender);
        }

        private void CopyKey(PasswordBox field) {

            if (field.PasswordRevealMode != PasswordRevealMode.Visible || field.Password.Length == 0) {
                return;
            }

            if (UploadPrivacy.TryCopyPrivateText(field.Password)) {
                UpdateValidation();
            } else {
                ShowInputError(field, "Couldn’t copy the key. Try again.");
            }
        }

        private async void OnGenerate(object sender, RoutedEventArgs args) {

            try {

                if (!IsHitTestVisible) {
                    return;
                }

                SetBusy(true);

                if (_words == null) {
                    var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///Assets/English.txt"));
                    _words = (await FileIO.ReadLinesAsync(file)).ToArray();
                }

                if (_result.Task.IsCompleted) {
                    return;
                }

                var passphrase = SecureTransfer.GeneratePassphrase(_words);

                SetBusy(false);
                Confirmation.Password = "";
                Key.Password = passphrase;
                ShowKey.IsChecked = true;
                ShowConfirmation.IsChecked = false;
                OnReveal(sender, args);
                Key.Focus(FocusState.Programmatic);
                Key.SelectAll();

            } catch (Exception) {

                SetBusy(false);
                UpdateValidation();
                ShowInputError(Key, "Couldn’t generate a passphrase. Enter your own key.");
            }
        }

        private void ShowProgress(bool busy) {

            Busy.IsIndeterminate = busy;
            Busy.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SetBusy(bool busy) {

            ShowProgress(busy);
            Key.IsEnabled = Confirmation.IsEnabled = GenerateButton.IsEnabled = CancelButton.IsEnabled = !busy;
            ShowKey.IsEnabled = ShowConfirmation.IsEnabled = !busy;
            ContinueButton.IsEnabled = false;
        }

        internal void ShowError(string message) {

            PageError.Show(message);
            ErrorSection.SetInputError(KeyError, null);
            ErrorSection.SetInputError(ConfirmationError, null);
        }

        private void ShowInputError(PasswordBox field, string message) {

            ShowError(null);
            ErrorSection.SetInputError(field == Key ? KeyError : ConfirmationError, message);
        }

        private void OnChanged(object sender, RoutedEventArgs args) => UpdateValidation();

        private void UpdateValidation() {

            if (ContinueButton == null) {
                return;
            }

            ShowError(null);
            ContinueButton.IsEnabled = !Busy.IsIndeterminate && SecureTransfer.KeysMatch(Key.Password, Confirmation.Password);
        }

        private void OnConfirmationKeyDown(object sender, KeyRoutedEventArgs args) {

            if (args.Key != VirtualKey.Enter || !ContinueButton.IsEnabled) {
                return;
            }

            args.Handled = true;
            OnContinue(sender, args);
        }

        private async void OnContinue(object sender, RoutedEventArgs args) {

            byte[] secret = null;

            try {

                if (!IsHitTestVisible || !ContinueButton.IsEnabled) {
                    return;
                }

                // Block input without flashing disabled controls during a quick transition.
                IsHitTestVisible = false;
                secret = Encoding.UTF8.GetBytes(Key.Password.Normalize());
                var preparation = Task.Run(() => new SecureTransfer(Guid.NewGuid(), secret));

                await Task.WhenAny(preparation, Task.Delay(250));
                if (!preparation.IsCompleted && !_result.Task.IsCompleted) {
                    ShowProgress(true);
                }

                Close(await preparation);

            } catch (Exception) {

                Key.Password = Confirmation.Password = "";
                ShowKey.IsChecked = ShowConfirmation.IsChecked = false;
                OnReveal(sender, args);
                IsHitTestVisible = true;
                SetBusy(false);
                ShowError("Couldn’t prepare Secure Copy. Enter your key and try again.");

            } finally {

                if (secret != null) {
                    Array.Clear(secret, 0, secret.Length);
                }
            }
        }
    }
}
