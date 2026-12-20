using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace MSMask.Tray
{
    /// <summary>
    /// Takes screenshots and turns them into images the masking pipeline can read.
    /// </summary>
    public static class ScreenCapture
    {
        /// <summary>
        /// Takes a screenshot of the monitor the mouse pointer is on.
        /// </summary>
        /// <returns>The screenshot in the pixel size of the monitor. The caller must dispose it.</returns>
        /// <remarks>
        /// The application is per-monitor DPI aware (see the project file), so the bounds are real pixels even
        /// when Windows scales the display, and the screenshot is not blurred.
        /// </remarks>
        public static SKBitmap CaptureScreenUnderCursor()
        {
            Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
            using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            }
            return ToSkBitmap(bitmap);
        }

        /// <summary>
        /// Copies the pixels of a Windows image in any pixel format into a new SkiaSharp bitmap.
        /// </summary>
        /// <param name="image">The image, for example one read from the clipboard. It is not changed.</param>
        /// <returns>A new opaque bitmap with the same pixels. The caller must dispose it.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is <see langword="null"/>.</exception>
        public static SKBitmap FromImage(Image image)
        {
            ArgumentNullException.ThrowIfNull(image);
            if (image is Bitmap { PixelFormat: PixelFormat.Format32bppArgb } argb)
            {
                return ToSkBitmap(argb);
            }

            // Copying the pixels (not blending them) keeps the colours even when the alpha values are missing.
            using var copy = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(copy))
            {
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
            }
            return ToSkBitmap(copy);
        }

        /// <summary>
        /// Copies the pixels of a Windows bitmap into a new SkiaSharp bitmap.
        /// </summary>
        /// <param name="bitmap">A bitmap in <see cref="PixelFormat.Format32bppArgb"/>.</param>
        /// <returns>A new bitmap with the same pixels. The caller must dispose it.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="bitmap"/> is not 32 bits per pixel ARGB.</exception>
        /// <remarks>
        /// Both libraries keep a 32-bit pixel as blue, green, red and alpha bytes in memory, so the rows can be
        /// copied as they are. A screenshot has no transparent pixels, so the result is marked as opaque.
        /// </remarks>
        public static SKBitmap ToSkBitmap(Bitmap bitmap)
        {
            if (bitmap.PixelFormat != PixelFormat.Format32bppArgb)
            {
                throw new ArgumentException("The bitmap must be in 32 bits per pixel ARGB format.", nameof(bitmap));
            }

            var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            var result = new SKBitmap(info);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int rowLength = bitmap.Width * 4;
                byte[] row = new byte[rowLength];
                IntPtr target = result.GetPixels();
                for (int y = 0; y < bitmap.Height; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, rowLength);
                    Marshal.Copy(row, 0, target + y * result.RowBytes, rowLength);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return result;
        }
    }
}