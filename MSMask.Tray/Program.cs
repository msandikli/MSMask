namespace MSMask.Tray
{
    /// <summary>
    /// The entry point of the tray application.
    /// </summary>
    /// <remarks>
    /// The application has no main window. It lives as an icon in the notification area of the taskbar, and the
    /// icon's menu is the only way to use it. Only one copy may run at a time, because a second copy would try to
    /// own the same keyboard shortcut.
    /// </remarks>
    internal static class Program
    {
        /// <summary>
        /// The name of the mutex that marks a running copy of the application for the current user.
        /// </summary>
        private const string SingleInstanceMutexName = "MSMask.Tray.SingleInstance";

        /// <summary>
        /// Starts the application and runs its message loop until the user chooses Exit.
        /// </summary>
        [STAThread]
        private static void Main()
        {
            using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
            if (!createdNew)
            {
                MessageBox.Show("MSMask zaten çalışıyor. Simgesi görev çubuğunun sağ alt köşesinde.",
                    "MSMask", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ApplicationConfiguration.Initialize();
            using var context = new TrayApplicationContext();
            Application.Run(context);
        }
    }
}