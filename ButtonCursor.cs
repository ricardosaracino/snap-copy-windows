using System.Linq;
using Windows.Devices.Input;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace SnapCopy {
    // UWP owns one cursor per window, including buttons and menu items in flyouts.
    internal sealed class ButtonCursor {

        private readonly CoreCursor _hand = new CoreCursor(CoreCursorType.Hand, 0);
        private readonly CoreCursor _arrow = new CoreCursor(CoreCursorType.Arrow, 0);
        private readonly CoreWindow _window;
        private Control _target;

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

            while (hit != null && !(hit is ButtonBase) && !(hit is MenuFlyoutItem)) {
                hit = VisualTreeHelper.GetParent(hit);
            }

            SetTarget(hit is RepeatButton ? null : hit as Control);
        }

        private void OnPointerExited(CoreWindow sender, PointerEventArgs args) => SetTarget(null);

        // Release the hand before the next control sets its own cursor, such as a text caret.
        private void OnTargetExited(object sender, PointerRoutedEventArgs args) {

            if (args.Pointer.PointerDeviceType == PointerDeviceType.Mouse) {
                SetTarget(null);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs args) => SetTarget(null);

        private void SetTarget(Control target) {

            if (_target == target) {
                return;
            }

            if (_target != null) {
                _target.PointerExited -= OnTargetExited;
                _target.IsEnabledChanged -= UpdateCursor;
                _target.Unloaded -= OnUnloaded;
            }

            _target = target;

            if (_target != null) {
                _target.PointerExited += OnTargetExited;
                _target.IsEnabledChanged += UpdateCursor;
                _target.Unloaded += OnUnloaded;
            }

            UpdateCursor(null, null);
        }

        private void UpdateCursor(object sender, DependencyPropertyChangedEventArgs args) {

            if (_target?.IsEnabled == true) {
                _window.PointerCursor = _hand;
            } else if (_window.PointerCursor?.Type == CoreCursorType.Hand) {
                _window.PointerCursor = _arrow;
            }
        }
    }
}
