using System.Runtime.InteropServices;

namespace MSMask.Tray
{
    /// <summary>
    /// The Windows functions that the .NET libraries do not wrap.
    /// </summary>
    internal static class NativeMethods
    {
        /// <summary>
        /// The message Windows sends to a window when one of its registered shortcuts is pressed.
        /// </summary>
        public const int WM_HOTKEY = 0x0312;

        /// <summary>
        /// A modifier flag that stops Windows from repeating the message while the keys are held down.
        /// </summary>
        public const uint MOD_NOREPEAT = 0x4000;

        /// <summary>
        /// Registers a system-wide keyboard shortcut for a window.
        /// </summary>
        /// <param name="hWnd">The window that receives <see cref="WM_HOTKEY"/> when the shortcut is pressed.</param>
        /// <param name="id">A number that identifies the shortcut within the window.</param>
        /// <param name="fsModifiers">The modifier keys, as <see cref="HotKeyModifiers"/> flags plus <see cref="MOD_NOREPEAT"/>.</param>
        /// <param name="vk">The virtual-key code of the key.</param>
        /// <returns>
        /// <see langword="true"/> on success; <see langword="false"/> when the shortcut could not be registered,
        /// usually because another application already owns it.
        /// </returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        /// <summary>
        /// Removes a shortcut registered with <see cref="RegisterHotKey"/>.
        /// </summary>
        /// <param name="hWnd">The window the shortcut was registered for.</param>
        /// <param name="id">The number given when the shortcut was registered.</param>
        /// <returns><see langword="true"/> on success; otherwise <see langword="false"/>.</returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>
        /// The message Windows sends to a window registered with <see cref="AddClipboardFormatListener"/> when
        /// the contents of the clipboard change.
        /// </summary>
        public const int WM_CLIPBOARDUPDATE = 0x031D;

        /// <summary>
        /// The parent handle that makes a window a message-only window: it is never shown and only receives messages.
        /// </summary>
        public static readonly IntPtr HWND_MESSAGE = new(-3);

        /// <summary>
        /// The known-folder identifier of the Screenshots folder, where Windows+PrintScreen and the Snipping Tool
        /// save their pictures.
        /// </summary>
        public static readonly Guid FOLDERID_Screenshots = new("b7bede81-df94-4682-a7d8-57a52620b86f");

        /// <summary>
        /// Registers a window to receive <see cref="WM_CLIPBOARDUPDATE"/> whenever the clipboard changes.
        /// </summary>
        /// <param name="hwnd">The window.</param>
        /// <returns><see langword="true"/> on success; otherwise <see langword="false"/>.</returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        /// <summary>
        /// Removes a window registered with <see cref="AddClipboardFormatListener"/>.
        /// </summary>
        /// <param name="hwnd">The window.</param>
        /// <returns><see langword="true"/> on success; otherwise <see langword="false"/>.</returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        /// <summary>
        /// Gets the number Windows increases on every change of the clipboard contents.
        /// </summary>
        /// <returns>The current clipboard sequence number.</returns>
        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();

        /// <summary>
        /// Gets the path of a known folder, such as the Screenshots folder.
        /// </summary>
        /// <param name="rfid">The known-folder identifier.</param>
        /// <param name="dwFlags">Retrieval flags; 0 for none.</param>
        /// <param name="hToken">The user token; <see cref="IntPtr.Zero"/> for the current user.</param>
        /// <param name="ppszPath">The path. The caller must free it with <see cref="Marshal.FreeCoTaskMem"/>.</param>
        /// <returns>0 (S_OK) on success; an error code otherwise.</returns>
        [DllImport("shell32.dll")]
        public static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags,
            IntPtr hToken, out IntPtr ppszPath);
    }
}