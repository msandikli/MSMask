using System.Security.Cryptography;
using SkiaSharp;

namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// Computes a short text that is the same for two images with the same pixels.
    /// </summary>
    /// <remarks>
    /// The same screenshot can arrive twice, for example on the clipboard and as a file in the Screenshots
    /// folder. The two copies have different file formats but the same pixels, so the fingerprint is computed
    /// from the size and the red, green and blue values of every pixel. Transparency is left out, because a
    /// clipboard bitmap may carry no alpha values while the saved file does.
    /// </remarks>
    public static class ImageFingerprint
    {
        /// <summary>
        /// Computes the fingerprint of an image.
        /// </summary>
        /// <param name="image">The image. It is not changed.</param>
        /// <returns>The SHA-256 hash of the width, the height and the colour values, as 64 hexadecimal digits.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the image cannot be converted to 32-bit colour.</exception>
        public static string Compute(SKBitmap image)
        {
            ArgumentNullException.ThrowIfNull(image);

            // Unpremultiplied BGRA, so the colour values do not depend on the alpha values.
            var info = new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
            using var pixels = new SKBitmap(info);
            using SKPixmap? source = image.PeekPixels();
            if (source is null || !source.ReadPixels(info, pixels.GetPixels(), pixels.RowBytes, 0, 0))
            {
                throw new InvalidOperationException("The image could not be converted to 32-bit colour.");
            }

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(BitConverter.GetBytes(image.Width));
            hash.AppendData(BitConverter.GetBytes(image.Height));
            ReadOnlySpan<byte> all = pixels.GetPixelSpan();
            byte[] row = new byte[image.Width * 3];
            for (int y = 0; y < image.Height; y++)
            {
                ReadOnlySpan<byte> bgra = all.Slice(y * pixels.RowBytes, image.Width * 4);
                for (int x = 0; x < image.Width; x++)
                {
                    row[x * 3] = bgra[x * 4];
                    row[x * 3 + 1] = bgra[x * 4 + 1];
                    row[x * 3 + 2] = bgra[x * 4 + 2];
                }
                hash.AppendData(row);
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
    }
}
