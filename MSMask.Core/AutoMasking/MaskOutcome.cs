namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// The result of masking one image.
    /// </summary>
    /// <param name="DetectionCount">How many pieces of sensitive data were found and covered.</param>
    /// <param name="MaskedPng">The masked image as a PNG file, or <see langword="null"/> when nothing was found.</param>
    /// <param name="MaskedFingerprint">
    /// The <see cref="ImageFingerprint"/> of the masked image, or <see langword="null"/> when nothing was found.
    /// </param>
    public sealed record MaskOutcome(int DetectionCount, byte[]? MaskedPng, string? MaskedFingerprint)
    {
        /// <summary>
        /// The result for an image in which nothing was found.
        /// </summary>
        public static MaskOutcome Clean { get; } = new(0, null, null);
    }
}
