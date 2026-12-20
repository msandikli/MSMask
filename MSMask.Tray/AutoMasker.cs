using System.Runtime.InteropServices;
using MSMask.Core;
using MSMask.Core.AutoMasking;
using SkiaSharp;

namespace MSMask.Tray
{
    /// <summary>
    /// Masks screenshots taken by other programs as soon as they appear: on the clipboard and in the
    /// Screenshots folder.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Clipboard.</b> Every image another program puts on the clipboard (PrintScreen, Alt+PrintScreen,
    /// Windows+Shift+S, the Snipping Tool, other screenshot tools) is masked and the clipboard is replaced with
    /// the masked image, so a later paste gives the masked picture. The clipboard is only replaced when it has
    /// not changed in the meantime, so newer contents copied by the user are never overwritten.
    /// </para>
    /// <para>
    /// <b>Screenshots folder.</b> Windows+PrintScreen and the Snipping Tool also save a PNG file there. A new
    /// file is masked when its writer has closed it. The masked image is written to a temporary file in the same
    /// folder, which then replaces the original in one step, so the folder never holds a half-written picture.
    /// The unmasked original is not kept, because keeping it would leave the sensitive data on disk.
    /// </para>
    /// <para>
    /// Masking takes a second or more, so it runs on a worker thread, one image at a time through the shared
    /// <see cref="SerialWorkQueue"/>. The same screenshot arriving on both paths is masked once
    /// (<see cref="RecentMaskCache"/>), and the masked images written back are recognized and left alone.
    /// </para>
    /// <para>
    /// The instance must be created and disposed on the user interface thread.
    /// </para>
    /// </remarks>
    public sealed class AutoMasker : IDisposable
    {
        /// <summary>
        /// The name of the private clipboard format added to every image this application puts on the
        /// clipboard, so the change it causes is not masked again.
        /// </summary>
        public const string OwnClipboardFormat = "MSMask.MaskedImage";

        /// <summary>
        /// How many times the clipboard is tried when another program holds it open.
        /// </summary>
        private const int ClipboardAttempts = 5;

        /// <summary>
        /// How long to wait between two clipboard attempts, in milliseconds.
        /// </summary>
        private const int ClipboardRetryDelayMs = 100;

        /// <summary>
        /// How long to wait at most for the writer of a new screenshot file to close it.
        /// </summary>
        private static readonly TimeSpan FileReadyTimeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// How long to wait between two checks of a new screenshot file.
        /// </summary>
        private static readonly TimeSpan FilePollInterval = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// The function that masks one image.
        /// </summary>
        private readonly Func<SKBitmap, Task<MaskedImage>> _mask;

        /// <summary>
        /// The queue that lets only one image be masked at a time.
        /// </summary>
        private readonly SerialWorkQueue _queue;

        /// <summary>
        /// Remembers recent results, so the same image is not masked twice.
        /// </summary>
        private readonly RecentMaskCache _cache = new(TimeSpan.FromMinutes(1));

        /// <summary>
        /// Decides which clipboard changes need masking.
        /// </summary>
        private readonly ClipboardChangeFilter _clipboardFilter = new();

        /// <summary>
        /// The synchronization context of the user interface thread; the clipboard may only be used there.
        /// </summary>
        private readonly SynchronizationContext _ui;

        /// <summary>
        /// Receives the clipboard change notifications.
        /// </summary>
        private readonly ClipboardListener _clipboard;

        /// <summary>
        /// Watches the Screenshots folder for new files, or <see langword="null"/> when the folder cannot be watched.
        /// </summary>
        private readonly FileSystemWatcher? _folderWatcher;

        /// <summary>
        /// Initializes a new instance of the <see cref="AutoMasker"/> class and starts watching the clipboard and
        /// the screenshots folder.
        /// </summary>
        /// <param name="mask">The function that masks one image. It is called on a worker thread, never twice at the same time.</param>
        /// <param name="queue">The queue shared with every other user of <paramref name="mask"/>.</param>
        /// <param name="screenshotsFolder">
        /// The folder to watch, or <see langword="null"/> to watch the Windows Screenshots folder
        /// (see <see cref="FindScreenshotsFolder"/>).
        /// </param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="mask"/> or <paramref name="queue"/> is <see langword="null"/>.</exception>
        /// <exception cref="System.ComponentModel.Win32Exception">Thrown when the clipboard listener cannot be registered.</exception>
        public AutoMasker(Func<SKBitmap, Task<MaskedImage>> mask, SerialWorkQueue queue, string? screenshotsFolder = null)
        {
            ArgumentNullException.ThrowIfNull(mask);
            ArgumentNullException.ThrowIfNull(queue);
            _mask = mask;
            _queue = queue;
            _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            _clipboard = new ClipboardListener();
            _clipboard.Changed += OnClipboardChanged;

            ScreenshotsFolder = screenshotsFolder ?? FindScreenshotsFolder();
            try
            {
                Directory.CreateDirectory(ScreenshotsFolder);
                _folderWatcher = new FileSystemWatcher(ScreenshotsFolder, "*.png")
                {
                    NotifyFilter = NotifyFilters.FileName,
                    IncludeSubdirectories = false,
                };
                _folderWatcher.Created += OnScreenshotFileAppeared;
                _folderWatcher.Renamed += OnScreenshotFileAppeared;
                _folderWatcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // The clipboard path still works; the folder is simply not watched.
                _folderWatcher?.Dispose();
                _folderWatcher = null;
            }
        }

        /// <summary>
        /// Occurs after an image has been masked and written back. Raised on the user interface thread.
        /// </summary>
        public event EventHandler<AutoMaskedEventArgs>? ImageMasked;

        /// <summary>
        /// Occurs when an image could not be masked. Raised on the user interface thread.
        /// </summary>
        public event EventHandler<ErrorEventArgs>? Failed;

        /// <summary>
        /// Gets or sets a value indicating whether new screenshots are masked. The default is <see langword="true"/>.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets the folder watched for new screenshot files.
        /// </summary>
        public string ScreenshotsFolder { get; }

        /// <summary>
        /// Gets a value indicating whether <see cref="ScreenshotsFolder"/> is being watched.
        /// </summary>
        public bool IsWatchingFolder => _folderWatcher is not null;

        /// <summary>
        /// Finds the Windows Screenshots folder.
        /// </summary>
        /// <returns>
        /// The path of the Screenshots known folder, or <c>Screenshots</c> inside the Pictures folder when Windows
        /// does not report one.
        /// </returns>
        public static string FindScreenshotsFolder()
        {
            if (NativeMethods.SHGetKnownFolderPath(NativeMethods.FOLDERID_Screenshots, 0, IntPtr.Zero, out IntPtr pointer) == 0)
            {
                try
                {
                    string? path = Marshal.PtrToStringUni(pointer);
                    if (!string.IsNullOrEmpty(path))
                    {
                        return path;
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pointer);
                }
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        }

        /// <summary>
        /// Puts a masked image on the clipboard, marked as this application's own, so it is not masked again.
        /// Must be called on the user interface thread.
        /// </summary>
        /// <param name="png">The masked image as a PNG file.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="png"/> is <see langword="null"/>.</exception>
        /// <exception cref="ExternalException">Thrown when the clipboard stays held by another program.</exception>
        public void CopyToClipboard(byte[] png)
        {
            ArgumentNullException.ThrowIfNull(png);
            using var stream = new MemoryStream(png);
            using var image = new Bitmap(stream);
            var data = new DataObject();
            data.SetImage(image);
            // Many programs prefer the PNG format; without it they might still find an older one.
            data.SetData("PNG", false, new MemoryStream(png));
            data.SetData(OwnClipboardFormat, false, "1");
            Clipboard.SetDataObject(data, copy: true, ClipboardAttempts, ClipboardRetryDelayMs);
            _clipboardFilter.RecordOwnWrite(NativeMethods.GetClipboardSequenceNumber());
        }

        /// <summary>
        /// Stops watching the clipboard and the folder.
        /// </summary>
        public void Dispose()
        {
            _clipboard.Changed -= OnClipboardChanged;
            _clipboard.Dispose();
            _folderWatcher?.Dispose();
        }

        /// <summary>
        /// Reads a new clipboard image and queues it for masking.
        /// </summary>
        /// <param name="sender">The clipboard listener.</param>
        /// <param name="e">The event data.</param>
        private async void OnClipboardChanged(object? sender, EventArgs e)
        {
            try
            {
                if (!Enabled)
                {
                    return;
                }
                uint sequence = NativeMethods.GetClipboardSequenceNumber();
                SKBitmap? image = await ReadClipboardImageAsync(sequence);
                if (image is null)
                {
                    return;
                }
                await _queue.RunAsync(() => MaskClipboardImageAsync(image, sequence));
            }
            catch (Exception ex)
            {
                // An unhandled exception in an async void handler would end the application.
                Failed?.Invoke(this, new ErrorEventArgs(ex));
            }
        }

        /// <summary>
        /// Reads the image from the clipboard when the change needs masking, trying again while another program
        /// holds the clipboard.
        /// </summary>
        /// <param name="sequence">The clipboard sequence number of the change.</param>
        /// <returns>The image, or <see langword="null"/> when there is nothing to mask or the clipboard stayed busy.</returns>
        private async Task<SKBitmap?> ReadClipboardImageAsync(uint sequence)
        {
            for (int attempt = 1; attempt <= ClipboardAttempts; attempt++)
            {
                try
                {
                    bool hasImage = Clipboard.ContainsImage();
                    bool hasMarker = Clipboard.ContainsData(OwnClipboardFormat);
                    if (!_clipboardFilter.ShouldProcess(sequence, hasImage, hasMarker))
                    {
                        return null;
                    }
                    using Image? image = Clipboard.GetImage();
                    return image is null ? null : ScreenCapture.FromImage(image);
                }
                catch (ExternalException) when (attempt < ClipboardAttempts)
                {
                    // Another program has the clipboard open; it usually lets go within a few milliseconds.
                    await Task.Delay(ClipboardRetryDelayMs);
                }
                catch (ExternalException)
                {
                    return null;
                }
            }
            return null;
        }

        /// <summary>
        /// Masks an image read from the clipboard and puts the masked image back, unless the clipboard has
        /// changed in the meantime. Runs on the user interface thread, except for the masking itself.
        /// </summary>
        /// <param name="image">The image read from the clipboard. It is disposed here.</param>
        /// <param name="sequence">The clipboard sequence number when the image was read.</param>
        /// <returns>A task that completes when the work is done.</returns>
        private async Task MaskClipboardImageAsync(SKBitmap image, uint sequence)
        {
            MaskOutcome outcome;
            using (image)
            {
                outcome = await Task.Run(() => MaskOrReuseAsync(image));
            }
            if (outcome.MaskedPng is null
                || !ClipboardChangeFilter.CanReplace(sequence, NativeMethods.GetClipboardSequenceNumber()))
            {
                return;
            }
            CopyToClipboard(outcome.MaskedPng);
            ImageMasked?.Invoke(this, new AutoMaskedEventArgs(outcome.DetectionCount, path: null));
        }

        /// <summary>
        /// Queues a new file of the screenshots folder for masking once its writer has closed it.
        /// </summary>
        /// <param name="sender">The folder watcher.</param>
        /// <param name="e">The event data.</param>
        /// <remarks>Raised on a thread-pool thread; the work moves to the user interface thread.</remarks>
        private void OnScreenshotFileAppeared(object sender, FileSystemEventArgs e)
        {
            string path = e.FullPath;
            _ui.Post(async _ =>
            {
                try
                {
                    if (!Enabled || !await FileReadiness.WaitUntilReadyAsync(path, FileReadyTimeout, FilePollInterval))
                    {
                        return;
                    }
                    await _queue.RunAsync(() => MaskFileAsync(path));
                }
                catch (Exception ex)
                {
                    Failed?.Invoke(this, new ErrorEventArgs(ex));
                }
            }, null);
        }

        /// <summary>
        /// Masks a screenshot file and replaces it with the masked image when sensitive data was found.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <returns>A task that completes when the work is done.</returns>
        private async Task MaskFileAsync(string path)
        {
            MaskOutcome? outcome = await Task.Run(async () =>
            {
                using SKBitmap? image = SKBitmap.Decode(await File.ReadAllBytesAsync(path));
                return image is null ? null : await MaskOrReuseAsync(image);
            });
            if (outcome?.MaskedPng is null)
            {
                return;
            }

            // The temporary name does not end in .png, so the watcher ignores it; the move then replaces the
            // original in one step.
            string temporary = path + ".msmask.tmp";
            await File.WriteAllBytesAsync(temporary, outcome.MaskedPng);
            File.Move(temporary, path, overwrite: true);
            ImageMasked?.Invoke(this, new AutoMaskedEventArgs(outcome.DetectionCount, path));
        }

        /// <summary>
        /// Masks an image, or reuses the result when the same image was masked a moment ago.
        /// </summary>
        /// <param name="image">The image. It is not changed.</param>
        /// <returns>
        /// The result; <see cref="MaskOutcome.Clean"/> when nothing was found or the image is a masked image this
        /// application wrote itself.
        /// </returns>
        private async Task<MaskOutcome> MaskOrReuseAsync(SKBitmap image)
        {
            string fingerprint = ImageFingerprint.Compute(image);
            if (_cache.IsOwnOutput(fingerprint))
            {
                return MaskOutcome.Clean;
            }
            if (_cache.TryGet(fingerprint, out MaskOutcome? cached) && cached is not null)
            {
                return cached;
            }

            using MaskedImage masked = await _mask(image);
            MaskOutcome outcome = MaskOutcome.Clean;
            int count = masked.Result.Detections.Count;
            if (count > 0)
            {
                using SKData png = masked.Image.Encode(SKEncodedImageFormat.Png, 100)
                    ?? throw new InvalidOperationException("The masked image could not be encoded as PNG.");
                outcome = new MaskOutcome(count, png.ToArray(), ImageFingerprint.Compute(masked.Image));
            }
            _cache.Add(fingerprint, outcome);
            return outcome;
        }
    }
}
