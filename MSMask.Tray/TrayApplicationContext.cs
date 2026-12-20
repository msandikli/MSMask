using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using MSMask.Core;
using MSMask.Core.AutoMasking;
using SkiaSharp;

namespace MSMask.Tray
{
    /// <summary>
    /// Owns the notification area icon, its menu and the keyboard shortcut, and keeps the application alive
    /// without a main window.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Application.Run(ApplicationContext)"/> runs the message loop until <see cref="ApplicationContext.ExitThread"/>
    /// is called, which happens when the user chooses Exit in the icon's menu.
    /// </para>
    /// <para>
    /// When the user presses the shortcut or chooses the menu item, the monitor under the mouse pointer is
    /// captured and masked. The masked image is copied to the clipboard and saved as a PNG file in
    /// <see cref="OutputFolder"/>. The original screenshot is never written to disk.
    /// </para>
    /// <para>
    /// While the application runs, screenshots taken by other programs (PrintScreen, Windows+Shift+S, the
    /// Snipping Tool) are masked automatically on the clipboard and in the Screenshots folder; see
    /// <see cref="AutoMasker"/>. A menu item turns this off and on; it is on when the application starts.
    /// </para>
    /// </remarks>
    public sealed class TrayApplicationContext : ApplicationContext
    {
        /// <summary>
        /// How long a notification stays on the screen, in milliseconds. Windows may show it for a different time.
        /// </summary>
        private const int NotificationTimeoutMs = 3000;

        /// <summary>
        /// How long to wait after a menu click before the screenshot is taken, in milliseconds, so the closing
        /// menu is not in the picture.
        /// </summary>
        private const int MenuCloseDelayMs = 300;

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
        /// The masking service, loaded in the background when the application starts.
        /// </summary>
        private readonly Task<MaskingService> _serviceTask;

        /// <summary>
        /// Lets only one image be masked at a time, whether it comes from the shortcut, the clipboard or the
        /// screenshots folder.
        /// </summary>
        private readonly SerialWorkQueue _queue = new();

        /// <summary>
        /// Masks screenshots taken by other programs, or <see langword="null"/> when the clipboard cannot be watched.
        /// </summary>
        private readonly AutoMasker? _autoMasker;

        /// <summary>
        /// A value indicating whether a shortcut screenshot is being processed. A second press is ignored until
        /// the first one is finished.
        /// </summary>
        private bool _busy;

        /// <summary>
        /// Initializes a new instance of the <see cref="TrayApplicationContext"/> class, shows the icon,
        /// registers the keyboard shortcut, starts loading the masking service and starts watching for
        /// screenshots taken by other programs.
        /// </summary>
        public TrayApplicationContext()
        {
            _serviceTask = Task.Run(() => new MaskingService());

            _menu = new ContextMenuStrip();
            _menu.Items.Add("Ekran görüntüsü al ve maskele", null, OnCaptureClicked);
            var autoItem = new ToolStripMenuItem("Ekran görüntülerini otomatik maskele (pano ve Screenshots)")
            {
                CheckOnClick = true,
                Checked = true,
            };
            autoItem.CheckedChanged += OnAutoMaskCheckedChanged;
            _menu.Items.Add(autoItem);
            _menu.Items.Add("Kayıt klasörünü aç", null, OnOpenFolderClicked);
            _menu.Items.Add(new ToolStripSeparator());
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

            try
            {
                _autoMasker = new AutoMasker(MaskWithServiceAsync, _queue);
                _autoMasker.ImageMasked += OnAutoMasked;
                _autoMasker.Failed += OnAutoMaskFailed;
            }
            catch (Win32Exception)
            {
                // The shortcut still works; only the automatic masking is missing.
                _autoMasker = null;
                autoItem.Checked = false;
                autoItem.Enabled = false;
            }
        }

        /// <summary>
        /// Gets the folder where masked screenshots are saved.
        /// </summary>
        /// <value>The <c>MSMask</c> folder inside the user's Pictures folder.</value>
        public static string OutputFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MSMask");

        /// <summary>
        /// Captures and masks the screen when the shortcut is pressed.
        /// </summary>
        /// <param name="sender">The shortcut that was pressed.</param>
        /// <param name="e">The event data.</param>
        private async void OnHotKeyPressed(object? sender, EventArgs e)
        {
            await CaptureAndMaskAsync(delayMs: 0);
        }

        /// <summary>
        /// Captures and masks the screen when the menu item is chosen.
        /// </summary>
        /// <param name="sender">The menu item that was clicked.</param>
        /// <param name="e">The event data.</param>
        private async void OnCaptureClicked(object? sender, EventArgs e)
        {
            await CaptureAndMaskAsync(MenuCloseDelayMs);
        }

        /// <summary>
        /// Takes a screenshot, masks it, copies the result to the clipboard, saves it and tells the user.
        /// </summary>
        /// <param name="delayMs">How long to wait before the screenshot is taken, in milliseconds.</param>
        /// <returns>A task that completes when the work is done. It never fails; errors are shown to the user.</returns>
        private async Task CaptureAndMaskAsync(int delayMs)
        {
            if (_busy)
            {
                return;
            }
            _busy = true;
            try
            {
                if (delayMs > 0)
                {
                    await Task.Delay(delayMs);
                }
                using SKBitmap screenshot = ScreenCapture.CaptureScreenUnderCursor();

                byte[] bytes = [];
                int count = 0;
                // Waits for an automatic masking that is already running, then masks this screenshot.
                await _queue.RunAsync(async () =>
                {
                    using MaskedImage masked = await MaskWithServiceAsync(screenshot);
                    using SKData png = masked.Image.Encode(SKEncodedImageFormat.Png, 100)
                        ?? throw new InvalidOperationException("The masked image could not be encoded as PNG.");
                    bytes = png.ToArray();
                    count = masked.Result.Detections.Count;
                });
                string path = Save(bytes);
                CopyToClipboard(bytes);

                string message = count == 0
                    ? "Hassas veri bulunamadı. Görüntü panoya kopyalandı."
                    : $"{count} hassas veri maskelendi. Görüntü panoya kopyalandı.";
                _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask", $"{message}\n{Path.GetFileName(path)}", ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                // An unhandled exception in an async void handler would end the application.
                _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask", $"Maskeleme başarısız oldu: {ex.Message}", ToolTipIcon.Error);
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>
        /// Saves a masked screenshot under a name made of the current date and time.
        /// </summary>
        /// <param name="png">The PNG file contents.</param>
        /// <returns>The full path of the saved file.</returns>
        private static string Save(byte[] png)
        {
            Directory.CreateDirectory(OutputFolder);
            string name = "MSMask_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".png";
            string path = Path.Combine(OutputFolder, name);
            File.WriteAllBytes(path, png);
            return path;
        }

        /// <summary>
        /// Puts an image on the clipboard so it can be pasted into a message or a document. The image is marked
        /// as this application's own, so the automatic masking leaves it alone.
        /// </summary>
        /// <param name="png">The PNG file contents.</param>
        private void CopyToClipboard(byte[] png)
        {
            if (_autoMasker is not null)
            {
                _autoMasker.CopyToClipboard(png);
                return;
            }
            using var stream = new MemoryStream(png);
            using var image = new Bitmap(stream);
            Clipboard.SetImage(image);
        }

        /// <summary>
        /// Masks one image with the masking service on a worker thread, waiting for the service to load first.
        /// </summary>
        /// <param name="image">The image. It is not changed.</param>
        /// <returns>The masked copy and the detections. The caller must dispose it.</returns>
        private async Task<MaskedImage> MaskWithServiceAsync(SKBitmap image)
        {
            MaskingService service = await _serviceTask;
            // OCR and NER take about a second; running them on a worker thread keeps the menu responsive.
            return await Task.Run(() => service.MaskAsync(image));
        }

        /// <summary>
        /// Turns the automatic masking on or off when the menu item is checked or unchecked.
        /// </summary>
        /// <param name="sender">The menu item.</param>
        /// <param name="e">The event data.</param>
        private void OnAutoMaskCheckedChanged(object? sender, EventArgs e)
        {
            if (_autoMasker is not null && sender is ToolStripMenuItem item)
            {
                _autoMasker.Enabled = item.Checked;
            }
        }

        /// <summary>
        /// Tells the user that a screenshot taken by another program was masked.
        /// </summary>
        /// <param name="sender">The automatic masker.</param>
        /// <param name="e">The event data.</param>
        private void OnAutoMasked(object? sender, AutoMaskedEventArgs e)
        {
            string message = e.Path is null
                ? $"Panodaki görüntüde {e.DetectionCount} hassas veri maskelendi."
                : $"{Path.GetFileName(e.Path)} dosyasında {e.DetectionCount} hassas veri maskelendi.";
            _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask", message, ToolTipIcon.Info);
        }

        /// <summary>
        /// Tells the user that a screenshot taken by another program could not be masked.
        /// </summary>
        /// <param name="sender">The automatic masker.</param>
        /// <param name="e">The event data with the exception.</param>
        private void OnAutoMaskFailed(object? sender, ErrorEventArgs e)
        {
            _trayIcon.ShowBalloonTip(NotificationTimeoutMs, "MSMask",
                $"Otomatik maskeleme başarısız oldu: {e.GetException().Message}", ToolTipIcon.Error);
        }

        /// <summary>
        /// Opens the folder of masked screenshots in File Explorer.
        /// </summary>
        /// <param name="sender">The menu item that was clicked.</param>
        /// <param name="e">The event data.</param>
        private void OnOpenFolderClicked(object? sender, EventArgs e)
        {
            Directory.CreateDirectory(OutputFolder);
            Process.Start(new ProcessStartInfo { FileName = OutputFolder, UseShellExecute = true });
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
        /// Releases the shortcut, the icon, the menu and the masking service.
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
                _autoMasker?.Dispose();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _menu.Dispose();
                if (_serviceTask.IsCompletedSuccessfully)
                {
                    _serviceTask.Result.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}