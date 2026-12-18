using System.Windows.Media.Imaging;

internal static class Listing {

    private const string Source = "docs/store";
    private const string Tile = "AppTile.png";
    private const string Hero = "snap-copy-super-hero-3840x2160.png";
    private static readonly string[] Images = [
        "01-choose-files.png", "02-review-files.png", "03-photo-preview.png",
        "04-uploading-files.png", "05-ready-to-share.png", Tile, Hero
    ];

    public static void Validate(string source = Source) {

        foreach (string path in new[] { Combine(source, "LISTING.md"), "PRIVACY.md" }) {
            if (!File.Exists(path)) {
                throw new FileNotFoundException($"Missing {path}.");
            }
        }

        foreach (string file in Images) {
            string path = Combine(source, file);
            using var stream = File.OpenRead(path);
            var (width, height) = file switch {
                Tile => (300, 300),
                Hero => (3840, 2160),
                _ => (1920, 1080)
            };

            try {

                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

                if (decoder is PngBitmapDecoder && decoder.Frames[0].PixelWidth == width && decoder.Frames[0].PixelHeight == height) {
                    continue;
                }

            } catch (Exception error) when (error is FileFormatException or NotSupportedException) {

                throw new InvalidDataException($"Cannot decode {path} as a PNG.", error);
            }

            throw new InvalidDataException($"Expected a {width} x {height} PNG at {path}.");
        }
    }

    public static void Export(string output, string source = Source) {

        Validate(source);
        Directory.CreateDirectory(output);

        foreach (string file in Images.Append("LISTING.md")) {
            File.Copy(Combine(source, file), Combine(output, file), true);
        }

        File.Copy("PRIVACY.md", Combine(output, "PRIVACY.md"), true);
        File.Delete(Combine(output, "Desktop.png"));
        Console.WriteLine($"Store listing files in {GetFullPath(output)}");
    }
}
