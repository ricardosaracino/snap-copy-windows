using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace SnapCopy {
    internal sealed class CopyLinkFeedback {

        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly Button _button;

        internal string Label => _timer.IsEnabled ? "Copied" : "Copy link";

        internal CopyLinkFeedback(Button button) {

            _button = button;
        }

        internal void Show() {

            Stop();
            _timer.Tick += OnReset;
            _timer.Start();
            _button.Content = Label;
        }

        internal void Stop() {

            if (!_timer.IsEnabled) {
                return;
            }

            _timer.Stop();
            _timer.Tick -= OnReset;
        }

        private void OnReset(object sender, object args) {

            Stop();
            _button.Content = Label;
        }
    }
}
