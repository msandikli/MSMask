using System.ComponentModel;

namespace MSMask.Tray
{
    /// <summary>
    /// A keyboard shortcut that works in every application, such as Ctrl+Shift+M.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows delivers a system-wide shortcut as a <see cref="NativeMethods.WM_HOTKEY"/> message to a window.
    /// The tray application has no visible window, so this class creates an invisible one only to receive that
    /// message.
    /// </para>
    /// <para>
    /// The instance must be created and disposed on the user interface thread, because the window belongs to
    /// the thread that created it.
    /// </para>
    /// </remarks>
    public sealed class GlobalHotKey : NativeWindow, IDisposable
    {
        /// <summary>
        /// The number that identifies the shortcut within the invisible window. One window registers only one
        /// shortcut, so any fixed number works.
        /// </summary>
        private const int HotKeyId = 1;

        /// <summary>
        /// A value indicating whether <see cref="Dispose"/> has already run.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="GlobalHotKey"/> class and registers the shortcut.
        /// </summary>
        /// <param name="key">The key, for example <see cref="Keys.M"/>.</param>
        /// <param name="modifiers">The modifier keys that must be held down with <paramref name="key"/>.</param>
        /// <exception cref="Win32Exception">
        /// Thrown when Windows refuses the shortcut, usually because another application already owns it.
        /// </exception>
        public GlobalHotKey(Keys key, HotKeyModifiers modifiers)
        {
            Key = key;
            Modifiers = modifiers;
            CreateHandle(new CreateParams());

            if (!NativeMethods.RegisterHotKey(Handle, HotKeyId, (uint)modifiers | NativeMethods.MOD_NOREPEAT, (uint)key))
            {
                var error = new Win32Exception();
                DestroyHandle();
                throw new Win32Exception(error.NativeErrorCode, $"The shortcut {DisplayText} could not be registered: {error.Message}");
            }
        }

        /// <summary>
        /// Occurs when the user presses the shortcut. The handler runs on the user interface thread.
        /// </summary>
        public event EventHandler? Pressed;

        /// <summary>
        /// Gets the key of the shortcut.
        /// </summary>
        public Keys Key { get; }

        /// <summary>
        /// Gets the modifier keys of the shortcut.
        /// </summary>
        public HotKeyModifiers Modifiers { get; }

        /// <summary>
        /// Gets the shortcut as the user would write it.
        /// </summary>
        /// <value>For example <c>"Ctrl+Shift+M"</c>.</value>
        public string DisplayText
        {
            get
            {
                var parts = new List<string>();
                if (Modifiers.HasFlag(HotKeyModifiers.Control))
                {
                    parts.Add("Ctrl");
                }
                if (Modifiers.HasFlag(HotKeyModifiers.Shift))
                {
                    parts.Add("Shift");
                }
                if (Modifiers.HasFlag(HotKeyModifiers.Alt))
                {
                    parts.Add("Alt");
                }
                if (Modifiers.HasFlag(HotKeyModifiers.Windows))
                {
                    parts.Add("Win");
                }
                parts.Add(Key.ToString());
                return string.Join("+", parts);
            }
        }

        /// <summary>
        /// Removes the shortcut and destroys the invisible window.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            NativeMethods.UnregisterHotKey(Handle, HotKeyId);
            DestroyHandle();
        }

        /// <summary>
        /// Raises <see cref="Pressed"/> when the shortcut message arrives and passes every other message on.
        /// </summary>
        /// <param name="m">The window message.</param>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam == HotKeyId)
            {
                Pressed?.Invoke(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }
    }
}