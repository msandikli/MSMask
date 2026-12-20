namespace MSMask.Tray
{
    /// <summary>
    /// Describes a screenshot that was masked automatically.
    /// </summary>
    public sealed class AutoMaskedEventArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AutoMaskedEventArgs"/> class.
        /// </summary>
        /// <param name="detectionCount">How many pieces of sensitive data were covered.</param>
        /// <param name="path">The file that was replaced, or <see langword="null"/> for the clipboard.</param>
        public AutoMaskedEventArgs(int detectionCount, string? path)
        {
            DetectionCount = detectionCount;
            Path = path;
        }

        /// <summary>
        /// Gets how many pieces of sensitive data were covered.
        /// </summary>
        public int DetectionCount { get; }

        /// <summary>
        /// Gets the file that was replaced with the masked image, or <see langword="null"/> when the image came
        /// from the clipboard.
        /// </summary>
        public string? Path { get; }
    }
}
