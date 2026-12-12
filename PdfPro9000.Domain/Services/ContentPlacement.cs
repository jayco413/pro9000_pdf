using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>Geometry for moving, resizing and replacing page content.</summary>
    public static class ContentPlacement
    {
        /// <summary>The transform that takes everything in one box to another box (scale, then move).</summary>
        public static AffineMatrix Map(PdfRect from, PdfRect to)
        {
            var sx = from.Width > 0 ? to.Width / from.Width : 1;
            var sy = from.Height > 0 ? to.Height / from.Height : 1;
            return new AffineMatrix(sx, 0, 0, sy, to.Left - (from.Left * sx), to.Bottom - (from.Bottom * sy));
        }

        /// <summary>The largest box of the given proportions that fits in <paramref name="box"/>, centered in it.</summary>
        public static PdfRect FitInside(PdfRect box, double width, double height)
        {
            if (width <= 0 || height <= 0 || box.IsEmpty)
            {
                return box;
            }

            var scale = Math.Min(box.Width / width, box.Height / height);
            var w = width * scale;
            var h = height * scale;
            var left = box.Left + ((box.Width - w) / 2);
            var bottom = box.Bottom + ((box.Height - h) / 2);
            return new PdfRect(left, bottom, left + w, bottom + h);
        }
    }
}
