using System.ComponentModel;

namespace MSMask.Tray
{
    /// <summary>
    /// Raises an event whenever any program changes the contents of the clipboard.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows sends <see cref="NativeMethods.WM_CLIPBOARDUPDATE"/> to every window registered with
    /// <c>AddClipboardFormatListener</c>. This class creates an invisible message-only window just to receive it.
    /// PrintScreen, Alt+PrintScreen, Windows+Shift+S, the Snipping Tool and most screenshot tools all put their
    /// picture on the clipboard, so this one notification covers all of them.
    /// </para>
    /// <para>
    /// The instance must be created and disposed on the user interface thread, and <see cref="Changed"/> is
    /// raised on that thread.
    /// </para>
    /// </remarks>
    public sealed class ClipboardListener : NativeWindow, IDisposable
    {
        /// <summary>
        /// A value indicating whether <see cref="Dispose"/> has already run.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="ClipboardListener"/> class and starts listening.
        /// </summary>
        /// <exception cref="Win32Exception">Thrown when Windows refuses to register the listener.</exception>
        public ClipboardListener()
        {
            CreateHandle(new CreateParams { Parent = NativeMethods.HWND_MESSAGE });
            if (!NativeMethods.AddClipboardFormatListener(Handle))
            {
                var error = new Win32Exception();
                DestroyHandle();
                throw new Win32Exception(error.NativeErrorCode, $"The clipboard listener could not be registered: {error.Message}");
            }
        }

        /// <summary>
        /// Occurs after the contents of the clipboard have changed. The handler runs on the user interface thread.
        /// </summary>
        public event EventHandler? Changed;

        /// <summary>
        /// Stops listening and destroys the invisible window.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            NativeMethods.RemoveClipboardFormatListener(Handle);
            DestroyHandle();
        }

        /// <summary>
        /// Raises <see cref="Changed"/> when the clipboard message arrives and passes every other message on.
        /// </summary>
        /// <param name="m">The window message.</param>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_CLIPBOARDUPDATE)
            {
                Changed?.Invoke(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
