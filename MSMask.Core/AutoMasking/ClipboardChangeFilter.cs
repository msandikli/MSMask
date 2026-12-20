namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// Decides which clipboard changes need masking.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows gives every clipboard change a sequence number (<c>GetClipboardSequenceNumber</c>). Putting the
    /// masked image on the clipboard is itself a change, and it must not start another round of masking. Such a
    /// change is recognized in two ways: the application adds a private format to everything it puts on the
    /// clipboard, and it remembers the sequence number of its last write.
    /// </para>
    /// <para>
    /// The class only makes decisions; it does not touch the clipboard, so it can be tested without Windows.
    /// It is meant to be used from one thread, the user interface thread.
    /// </para>
    /// </remarks>
    public sealed class ClipboardChangeFilter
    {
        /// <summary>
        /// The sequence number after the application's last own write, or <see langword="null"/> before the first one.
        /// </summary>
        private uint? _ownSequence;

        /// <summary>
        /// The sequence number of the last change that was let through, or <see langword="null"/> before the first one.
        /// </summary>
        private uint? _lastAccepted;

        /// <summary>
        /// Decides whether a clipboard change should be masked.
        /// </summary>
        /// <param name="sequence">The clipboard sequence number after the change.</param>
        /// <param name="hasImage">Whether the clipboard holds an image.</param>
        /// <param name="hasOwnMarker">Whether the clipboard holds the application's private format.</param>
        /// <returns>
        /// <see langword="true"/> for a new image written by another program; <see langword="false"/> for no image,
        /// the application's own write, or a change that was already let through.
        /// </returns>
        public bool ShouldProcess(uint sequence, bool hasImage, bool hasOwnMarker)
        {
            if (!hasImage || hasOwnMarker || sequence == _ownSequence || sequence == _lastAccepted)
            {
                return false;
            }
            _lastAccepted = sequence;
            return true;
        }

        /// <summary>
        /// Remembers the sequence number after the application put something on the clipboard.
        /// </summary>
        /// <param name="sequence">The clipboard sequence number right after the write.</param>
        public void RecordOwnWrite(uint sequence) => _ownSequence = sequence;

        /// <summary>
        /// Decides whether the masked image may replace the clipboard contents.
        /// </summary>
        /// <param name="readSequence">The sequence number when the image was read from the clipboard.</param>
        /// <param name="currentSequence">The sequence number now.</param>
        /// <returns>
        /// <see langword="true"/> when the clipboard has not changed since the image was read; otherwise
        /// <see langword="false"/>, because the user has copied something else that must not be overwritten.
        /// </returns>
        public static bool CanReplace(uint readSequence, uint currentSequence) => readSequence == currentSequence;
    }
}
