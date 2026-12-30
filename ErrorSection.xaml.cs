using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace SnapCopy {
    internal sealed class FileError {

        public string Name { get; }
        public string Reason { get; }

        internal FileError(string name, string reason) {

            Name = name;
            Reason = reason;
        }
    }

    public sealed partial class ErrorSection {

        public ErrorSection() {

            InitializeComponent();
        }

        internal static Thickness ActionMargin => (Thickness)Application.Current.Resources["ErrorActionMargin"];

        internal void Show(string message, IReadOnlyList<FileError> files = null) {

            var text = message ?? "";
            if (Message.Text == text && ReferenceEquals(Rows.ItemsSource, files)) {
                return;
            }

            var hasFiles = files?.Count > 0;
            Message.Text = text;
            Message.Margin = hasFiles ? (Thickness)Application.Current.Resources["HeaderErrorMargin"] : new Thickness(0);
            Message.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            Rows.ItemsSource = files;
            Rows.Visibility = hasFiles ? Visibility.Visible : Visibility.Collapsed;
            Visibility = text.Length > 0 || hasFiles ? Visibility.Visible : Visibility.Collapsed;
            Scroller.ChangeView(null, 0, null, true);
        }

        internal static void SetInputError(TextBlock error, string message) {

            error.Text = message ?? "";
            error.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
