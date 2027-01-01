using System.Runtime.InteropServices.WindowsRuntime;
using QRCoder;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace SnapCopy {
    internal static class TransferQr {

        internal const double MinimumHeight = 220;

        internal static Image Create(string link) {

            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M)) {
                var modules = data.ModuleMatrix;
                // Keep modules sharp when the code fills the widest transfer panel.
                var width = (double)Application.Current.Resources["TransferControlsMaxWidth"];
                var scale = (int)System.Math.Ceiling(width / modules.Count);
                var size = modules.Count * scale;
                var bitmap = new WriteableBitmap(size, size);
                var row = new byte[size * 4];

                // Render each module row once and repeat it directly into the bitmap.
                using (var output = bitmap.PixelBuffer.AsStream()) {
                    foreach (var modulesRow in modules) {
                        var offset = 0;

                        for (var x = 0; x < modules.Count; x++) {
                            var shade = modulesRow[x] ? (byte)0 : (byte)255;

                            for (var pixel = 0; pixel < scale; pixel++) {
                                row[offset++] = shade;
                                row[offset++] = shade;
                                row[offset++] = shade;
                                row[offset++] = 255;
                            }
                        }

                        for (var y = 0; y < scale; y++) {
                            output.Write(row, 0, row.Length);
                        }
                    }
                }

                bitmap.Invalidate();

                return new Image {
                    Source = bitmap,
                    Width = size,
                    Height = size,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
            }
        }
    }
}
