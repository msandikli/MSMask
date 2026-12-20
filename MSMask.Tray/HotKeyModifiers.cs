namespace MSMask.Tray
{
    /// <summary>
    /// The modifier keys that must be held down together with the key of a <see cref="GlobalHotKey"/>.
    /// </summary>
    /// <remarks>
    /// The values are the ones Windows expects in the <c>fsModifiers</c> argument of <c>RegisterHotKey</c>, so the
    /// flags can be passed to it without conversion.
    /// </remarks>
    [Flags]
    public enum HotKeyModifiers : uint
    {
        /// <summary>
        /// No modifier key.
        /// </summary>
        None = 0x0000,

        /// <summary>
        /// The Alt key.
        /// </summary>
        Alt = 0x0001,

        /// <summary>
        /// The Ctrl key.
        /// </summary>
        Control = 0x0002,

        /// <summary>
        /// The Shift key.
        /// </summary>
        Shift = 0x0004,

        /// <summary>
        /// The Windows logo key.
        /// </summary>
        Windows = 0x0008,
    }
}