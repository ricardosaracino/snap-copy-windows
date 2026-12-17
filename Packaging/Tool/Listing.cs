using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

internal static class Listing {

    public static void Export() {

        const string output = "bin/Store/Submission/Listing";
        const string tile = "Assets/Square150x150Logo.scale-200.png";

        if (BitmapFrame.Create(new Uri(GetFullPath(tile))) is not { PixelWidth: 300, PixelHeight: 300 }) {
            throw new InvalidDataException("The Store app tile must be 300 x 300 pixels.");
        }

        var windows = new StackPanel {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        foreach (string name in new[] { "uploading-files", "ready-to-share" }) {
            var image = BitmapFrame.Create(new Uri(GetFullPath($"docs/images/{name}.png")));

            windows.Children.Add(new Image {
                Source = image,
                Width = image.PixelWidth,
                Height = image.PixelHeight,
                Margin = new Thickness(32, 0, 32, 0),
                Effect = new DropShadowEffect { BlurRadius = 36, Direction = 270, ShadowDepth = 12, Opacity = 0.24 }
            });
        }

        const int width = 1536, height = 864;
        var desktop = new Grid {
            Width = width,
            Height = height,
            UseLayoutRounding = true,
            Background = new LinearGradientBrush {
                StartPoint = new Point(0, 1),
                EndPoint = new Point(1, 0),
                GradientStops = {
                    new GradientStop(Color.FromRgb(182, 202, 240), 0),
                    new GradientStop(Color.FromRgb(214, 204, 239), 0.5),
                    new GradientStop(Color.FromRgb(244, 214, 246), 1)
                }
            },
            Children = { windows }
        };

        windows.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        if (windows.DesiredSize.Width > width || windows.DesiredSize.Height > height) {
            throw new InvalidDataException("Window captures no longer fit the listing screenshot at native resolution.");
        }

        desktop.Measure(new Size(width, height));
        desktop.Arrange(new Rect(0, 0, width, height));
        desktop.UpdateLayout();

        var screen = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        screen.Render(desktop);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(screen));

        Directory.CreateDirectory(output);
        using var file = File.Create(Combine(output, "Desktop.png"));
        encoder.Save(file);

        File.Copy(tile, Combine(output, "AppTile.png"), true);
        File.Copy("docs/store/LISTING.md", Combine(output, "LISTING.md"), true);

        Console.WriteLine($"Store listing files in {GetFullPath(output)}");
    }
}
