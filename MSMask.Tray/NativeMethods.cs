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
    }
}