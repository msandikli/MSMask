using System.ComponentModel;

namespace MSMask.Tray
{
    /// <summary>
    /// Owns the notification area icon, its menu and the keyboard shortcut, and keeps the application alive
    /// without a main window.
    /// </summary>
    /// <remarks>
    /// <see cref="Application.Run(ApplicationContext)"/> runs the message loop until <see cref="ApplicationContext.ExitThread"/>
    /// is called, which happens when the user chooses Exit in the icon's menu.
    /// </remarks>
    public sealed class TrayApplicationContext : ApplicationContext
    {
        /// <summary>
        /// How long a notification stays on the screen, in milliseconds. Windows may show it for a different time.
        /// </summary>
        private const int NotificationTimeoutMs = 3000;

        /// <summary>
        /// The icon shown in the notification area of the taskbar.
        /// </summary>
        private readonly NotifyIcon _trayIcon;

        /// <summary>
        /// The menu that opens when the icon is right-clicked.
        /// </summary>
        private readonly ContextMenuStrip _menu;

        /// <summary>
        /// The Ctrl+Shift+M shortcut, or <see langword="null"/> when another application already owns it.
        /// </summary>
        private readonly GlobalHotKey? _hotKey;

        /// <summary>
        /// Initializes a new instance of the <see cref="TrayApplicationContext"/> class, shows the icon and
        /// registers the keyboard shortcut.
        /// </summary>
        public TrayApplicationContext()
        {
            _menu = new ContextMenuStrip();
            _menu.Items.Add("Çıkış", null, OnExitClicked);

            _trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Shield,
                Text = "MSMask",
                ContextMenuStrip = _menu,
                Visible = true,
            };

            try
            {
                _hotKey = new GlobalHotKey(Keys.M, HotKeyModifiers.Control | HotKeyModifiers.Shift);
                _hotKey.Pressed += OnHotKeyPressed;
                _trayIcon.Text = $"MSMask ({_hotKey.DisplayText})";
            }
            catch (Win32Exception)
            {
                // The application still works from the menu; the user is told why the shortcut is missing.
                _hotKey = null;
                _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask",
                    "Ctrl+Shift+M kısayolu başka bir uygulama tarafından kullanılıyor.", ToolTipIcon.Warning);
            }
        }

        /// <summary>
        /// Shows a notification when the shortcut is pressed. The next step replaces this with taking and
        /// masking a screenshot.
        /// </summary>
        /// <param name="sender">The shortcut that was pressed.</param>
        /// <param name="e">The event data.</param>
        private void OnHotKeyPressed(object? sender, EventArgs e)
        {
            _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask", "Kısayol algılandı.", ToolTipIcon.Info);
        }

        /// <summary>
        /// Hides the icon and ends the message loop when the user chooses Exit.
        /// </summary>
        /// <param name="sender">The menu item that was clicked.</param>
        /// <param name="e">The event data.</param>
        private void OnExitClicked(object? sender, EventArgs e)
        {
            // Without this the icon stays in the notification area until the mouse moves over it.
            _trayIcon.Visible = false;
            ExitThread();
        }

        /// <summary>
        /// Releases the shortcut, the icon and the menu.
        /// </summary>
        /// <param name="disposing">
        /// <see langword="true"/> when called from <see cref="IDisposable.Dispose"/>; <see langword="false"/> when
        /// called from the finalizer.
        /// </param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hotKey?.Dispose();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}