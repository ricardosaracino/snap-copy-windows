using System;

namespace SnapCopy {
    internal readonly struct PreviewPlacement {

        internal double Left { get; }
        internal double Top { get; }
        internal double Width { get; }
        internal double Height { get; }
        internal double PointerTop { get; }

        private PreviewPlacement(double left, double top, double width, double height, double pointerTop) {

            Left = left;
            Top = top;
            Width = width;
            Height = height;
            PointerTop = pointerTop;
        }

        internal static PreviewPlacement? ForRow(double listWidth, double listHeight, double rowHeight,
            double textLeft, double textWidth, double textHeight, double centerY) {

            const double maxWidth = 400;
            const double maxHeight = 486;
            const double overlap = 6;
            const double inset = 4;
            const double pointerInset = 23;
            var left = textLeft - overlap;
            var width = Math.Min(textWidth + 2 * overlap, maxWidth);
            var height = Math.Min(width + (maxHeight - maxWidth), listHeight - 2 * inset);

            if (width < 112 || height < 96 || left < 10 || left + width > listWidth ||
                rowHeight <= 0 || centerY + rowHeight / 2 <= 0 || centerY - rowHeight / 2 >= listHeight) {
                return null;
            }

            // Keep each neighboring label entirely inside or outside the preview, even at the size limit.
            var top = Math.Max(inset, Math.Min(centerY - height / 2, listHeight - height - inset));
            var bottom = top + height;
            var clearance = textHeight / 2 + inset;
            var first = centerY + Math.Round((top - centerY) / rowHeight) * rowHeight;
            var last = centerY + Math.Round((bottom - centerY) / rowHeight) * rowHeight;

            if (Math.Abs(top - first) < clearance) {
                var above = Math.Max(0, first - clearance);
                top = bottom - above <= maxHeight ? above : first + clearance;
            }

            if (Math.Abs(bottom - last) < clearance) {
                var below = Math.Min(listHeight, last + clearance);
                bottom = below - top <= maxHeight ? below : last - clearance;
            }

            var pointerY = Math.Max(top + pointerInset, Math.Min(centerY, bottom - pointerInset));

            return new PreviewPlacement(left, top, width, bottom - top, pointerY - 10);
        }
    }
}
