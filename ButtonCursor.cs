using System.Linq;
using Windows.Devices.Input;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    // UWP owns one cursor per window, including buttons in dialogs and flyouts.
    internal sealed class ButtonCursor {

        private readonly CoreCursor _hand = new CoreCursor(CoreCursorType.Hand, 0);
        private readonly CoreCursor _arrow = new CoreCursor(CoreCursorType.Arrow, 0);
        private readonly CoreWindow _window;
        private ButtonBase _button;

        private ButtonCursor(CoreWindow window) {

            _window = window;
            window.PointerMoved += OnPointerMoved;
            window.PointerExited += OnPointerExited;
        }

        internal static void Attach(CoreWindow window) => _ = new ButtonCursor(window);

        private void OnPointerMoved(CoreWindow sender, PointerEventArgs args) {

            if (args.CurrentPoint.PointerDevice.PointerDeviceType != PointerDeviceType.Mouse) {
                return;
            }

            // Follow the frontmost hit through its template, never through a dialog to a button underneath.
            DependencyObject hit = VisualTreeHelper.FindElementsInHostCoordinates(args.CurrentPoint.Position, null)
                .FirstOrDefault();

            while (hit != null && !(hit is ButtonBase)) {
                hit = VisualTreeHelper.GetParent(hit);
            }

            SetButton(hit is RepeatButton ? null : hit as ButtonBase);
        }

        private void OnPointerExited(CoreWindow sender, PointerEventArgs args) => SetButton(null);

        // Release the hand before the next control sets its own cursor, such as a text caret.
        private void OnButtonExited(object sender, PointerRoutedEventArgs args) {

            if (args.Pointer.PointerDeviceType == PointerDeviceType.Mouse) {
                SetButton(null);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs args) => SetButton(null);

        private void SetButton(ButtonBase button) {

            if (_button == button) {
                return;
            }

            if (_button != null) {
                _button.PointerExited -= OnButtonExited;
                _button.IsEnabledChanged -= UpdateCursor;
                _button.Unloaded -= OnUnloaded;
            }

            _button = button;

            if (_button != null) {
                _button.PointerExited += OnButtonExited;
                _button.IsEnabledChanged += UpdateCursor;
                _button.Unloaded += OnUnloaded;
            }

            UpdateCursor(null, null);
        }

        private void UpdateCursor(object sender, DependencyPropertyChangedEventArgs args) {

            if (_button?.IsEnabled == true) {
                _window.PointerCursor = _hand;
            } else if (_window.PointerCursor?.Type == CoreCursorType.Hand) {
                _window.PointerCursor = _arrow;
            }
        }
    }
}
