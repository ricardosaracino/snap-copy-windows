using System;
using Windows.UI.Xaml;

namespace SnapCopy {
    internal sealed class CopyLinkFeedback {

        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly Action<string> _setLabel;

        internal string Label => _timer.IsEnabled ? "Copied" : "Copy link";

        internal CopyLinkFeedback(Action<string> setLabel) {

            _setLabel = setLabel;
        }

        internal void Show() {

            Stop();
            _timer.Tick += OnReset;
            _timer.Start();
            _setLabel(Label);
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
            _setLabel(Label);
        }
    }
}
