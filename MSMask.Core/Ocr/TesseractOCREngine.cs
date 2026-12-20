using MSMask.Core.Models;
using SkiaSharp;
using System.Globalization;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractImage = TesseractOCR.Pix.Image;

namespace MSMask.Core.Ocr
{
    /// <summary>
    /// Reads words with Tesseract, an open-source OCR engine whose recognizer is an LSTM neural network.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before recognition the image is prepared by <see cref="OcrImagePreparer"/>: grayscale, dark regions
    /// inverted, and enlarged by <see cref="Scale"/>. The word boxes are divided by the same factor, so they
    /// are returned in original image coordinates.
    /// </para>
    /// <para>
    /// Page segmentation mode 11 (sparse text) is used. Screenshots are not book pages: they contain scattered
    /// labels, table cells and buttons, and the default page layout analysis would miss many of them.
    /// </para>
    /// <para>
    /// A large image, such as a whole monitor, can be cut into horizontal bands that are read at the same time,
    /// each by its own native engine (see the <c>bandCount</c> constructor parameter). Neighbouring bands overlap
    /// by <see cref="BandOverlap"/> pixels, and a word is kept only by the band whose own part contains the middle
    /// of the word, so a line on a band border is read whole and only once.
    /// </para>
    /// <para>
    /// A native Tesseract engine is not thread-safe, so calls are serialized. Create one instance and reuse it:
    /// loading the language models takes a noticeable time. Dispose it when it is no longer needed.
    /// </para>
    /// </remarks>
    public sealed class TesseractOCREngine : IOCREngine, IDisposable
    {
        /// <summary>
        /// The name of the environment variable that can point to the folder with the <c>.traineddata</c> files.
        /// </summary>
        public const string TessdataEnvironmentVariable = "MSMASK_TESSDATA_DIR";

        /// <summary>
        /// The default enlargement factor applied before recognition.
        /// </summary>
        public const double DefaultScale = 2.0;

        /// <summary>
        /// How many pixels of the enlarged image a band reaches into each neighbouring band. It must be more than
        /// the height of a line of text, so a line cut by a band border is still read whole by one of the bands.
        /// </summary>
        public const int BandOverlap = 128;

        /// <summary>
        /// The smallest height, in pixels of the enlarged image, of the own part of a band. Smaller images are
        /// read in fewer bands, because splitting them saves little time.
        /// </summary>
        public const int MinimumBandHeight = 300;

        /// <summary>
        /// The Tesseract result level of a single word in TSV output.
        /// </summary>
        private const int WordLevel = 5;

        /// <summary>
        /// The native Tesseract engines, one for each band that can be read at the same time.
        /// </summary>
        private readonly Engine[] _engines;

        /// <summary>
        /// Allows only one recognition at a time, because a native engine is not thread-safe.
        /// </summary>
        private readonly SemaphoreSlim _gate = new(1, 1);

        /// <summary>
        /// Whether <see cref="Dispose"/> has been called.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="TesseractOCREngine"/> class and loads the language models.
        /// </summary>
        /// <param name="tessdataDirectory">
        /// The folder that contains the <c>.traineddata</c> files, or <see langword="null"/> to search for it with
        /// <see cref="FindTessdataDirectory"/>.
        /// </param>
        /// <param name="languages">
        /// The Tesseract language codes joined with "+", for example <c>"tur+eng"</c>, or <see langword="null"/> to use
        /// <c>"tur+eng"</c> when the Turkish model is present and <c>"eng"</c> otherwise.
        /// </param>
        /// <param name="scale">The enlargement factor applied before recognition.</param>
        /// <param name="autoInvert"><see langword="true"/> to invert dark regions before recognition.</param>
        /// <param name="bandCount">
        /// The largest number of horizontal bands an image is cut into and read at the same time. Every band needs
        /// its own native engine, so each one adds the memory of the language models. Use 1 to read the whole
        /// image at once.
        /// </param>
        /// <exception cref="DirectoryNotFoundException">Thrown when no tessdata folder is given and none can be found.</exception>
        /// <exception cref="FileNotFoundException">Thrown when the folder does not contain <c>eng.traineddata</c>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="scale"/> or <paramref name="bandCount"/> is not positive.</exception>
        public TesseractOCREngine(string? tessdataDirectory = null, string? languages = null,
            double scale = DefaultScale, bool autoInvert = true, int bandCount = 1)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bandCount);
            string directory = tessdataDirectory ?? FindTessdataDirectory()
                ?? throw new DirectoryNotFoundException(
                    $"No tessdata folder was found. Put eng.traineddata and tur.traineddata into a 'tessdata' folder " +
                    $"next to the application or above it, or set the {TessdataEnvironmentVariable} environment variable.");
            string english = Path.Combine(directory, "eng.traineddata");
            if (!File.Exists(english))
            {
                throw new FileNotFoundException("The tessdata folder does not contain eng.traineddata.", english);
            }

            TessdataDirectory = directory;
            Languages = languages ?? (File.Exists(Path.Combine(directory, "tur.traineddata")) ? "tur+eng" : "eng");
            Scale = scale;
            AutoInvert = autoInvert;
            _engines = new Engine[bandCount];
            try
            {
                for (int i = 0; i < bandCount; i++)
                {
                    _engines[i] = new Engine(directory, Languages, EngineMode.Default);
                    // Tesseract writes notes such as "Estimating resolution as 237" to the console; send them nowhere.
                    _engines[i].SetDebugVariable("debug_file", OperatingSystem.IsWindows() ? "NUL" : "/dev/null");
                }
            }
            catch
            {
                foreach (Engine? engine in _engines)
                {
                    engine?.Dispose();
                }
                throw;
            }
        }

        /// <inheritdoc/>
        public string Name => "tesseract";

        /// <summary>
        /// Gets the folder that contains the language models.
        /// </summary>
        public string TessdataDirectory { get; }

        /// <summary>
        /// Gets the loaded languages.
        /// </summary>
        /// <value>For example <c>"tur+eng"</c>.</value>
        public string Languages { get; }

        /// <summary>
        /// Gets the enlargement factor applied before recognition.
        /// </summary>
        public double Scale { get; }

        /// <summary>
        /// Gets a value indicating whether dark regions are inverted before recognition.
        /// </summary>
        public bool AutoInvert { get; }

        /// <summary>
        /// Gets the largest number of horizontal bands an image is cut into and read at the same time.
        /// </summary>
        public int BandCount => _engines.Length;

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is <see langword="null"/>.</exception>
        /// <exception cref="ObjectDisposedException">Thrown when the engine has been disposed.</exception>
        public async Task<IReadOnlyList<Token>> ReadAsync(SKBitmap image, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(image);
            ObjectDisposedException.ThrowIf(_disposed, this);

            // Preparation and recognition are CPU-heavy, so they run on thread-pool threads.
            using SKBitmap prepared = await Task.Run(() => OcrImagePreparer.Prepare(image, Scale, AutoInvert), cancellationToken)
                .ConfigureAwait(false);

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await Task.Run(() => Recognize(prepared), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Releases the native Tesseract engines.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            foreach (Engine engine in _engines)
            {
                engine.Dispose();
            }
            _gate.Dispose();
        }

        /// <summary>
        /// Searches for a folder that contains <c>eng.traineddata</c>.
        /// </summary>
        /// <remarks>
        /// The search order is:
        /// <list type="number">
        /// <item><description>The folder named by the <see cref="TessdataEnvironmentVariable"/> environment variable.</description></item>
        /// <item><description>A <c>tessdata</c> folder in the application folder or any folder above it
        /// (so tests that run from <c>bin/Debug</c> find the one at the repository root).</description></item>
        /// <item><description>The <c>tessdata</c> folder of a standard Tesseract installation in Program Files.</description></item>
        /// </list>
        /// </remarks>
        /// <returns>The folder path, or <see langword="null"/> when none is found.</returns>
        public static string? FindTessdataDirectory()
        {
            string? fromEnvironment = Environment.GetEnvironmentVariable(TessdataEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(fromEnvironment) && File.Exists(Path.Combine(fromEnvironment, "eng.traineddata")))
            {
                return fromEnvironment;
            }

            for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "tessdata");
                if (File.Exists(Path.Combine(candidate, "eng.traineddata")))
                {
                    return candidate;
                }
            }

            foreach (Environment.SpecialFolder folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string candidate = Path.Combine(Environment.GetFolderPath(folder), "Tesseract-OCR", "tessdata");
                if (File.Exists(Path.Combine(candidate, "eng.traineddata")))
                {
                    return candidate;
                }
            }
            return null;
        }

        /// <summary>
        /// Converts Tesseract TSV output into word tokens.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Each TSV row has twelve tab-separated columns: <c>level, page_num, block_num, par_num, line_num,
        /// word_num, left, top, width, height, conf, text</c>. Only word rows (level 5) with non-empty text and a
        /// non-negative confidence are kept. A header row, if present, is skipped.
        /// </para>
        /// <para>
        /// The block and line numbers are not copied into the tokens, because lines are rebuilt from geometry.
        /// </para>
        /// </remarks>
        /// <param name="tsv">The TSV text produced by Tesseract.</param>
        /// <param name="scale">The factor the image was enlarged by; every coordinate is divided by it.</param>
        /// <returns>The words, with boxes in original image coordinates and confidence between 0 and 1.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="tsv"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="scale"/> is not positive.</exception>
        public static List<Token> ParseTsv(string tsv, double scale)
        {
            ArgumentNullException.ThrowIfNull(tsv);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);

            var tokens = new List<Token>();
            foreach (string row in tsv.Split('\n'))
            {
                string[] cols = row.TrimEnd('\r').Split('\t');
                if (cols.Length < 12 || !int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                {
                    continue;
                }
                string text = cols[11].Trim();
                if (level != WordLevel || text.Length == 0)
                {
                    continue;
                }
                if (!double.TryParse(cols[10], NumberStyles.Float, CultureInfo.InvariantCulture, out double conf) || conf < 0)
                {
                    continue;
                }

                int left = int.Parse(cols[6], CultureInfo.InvariantCulture);
                int top = int.Parse(cols[7], CultureInfo.InvariantCulture);
                int width = int.Parse(cols[8], CultureInfo.InvariantCulture);
                int height = int.Parse(cols[9], CultureInfo.InvariantCulture);
                var box = new Box(left / scale, top / scale, (left + width) / scale, (top + height) / scale);
                tokens.Add(new Token(text, box, Conf: conf / 100.0));
            }
            return tokens;
        }

        /// <summary>
        /// Runs Tesseract on a prepared image, band by band when it is large enough.
        /// </summary>
        /// <param name="prepared">The prepared (grayscale, enlarged) image.</param>
        /// <returns>The recognized words in original image coordinates, from the top band to the bottom one.</returns>
        private List<Token> Recognize(SKBitmap prepared)
        {
            int height = prepared.Height;
            int count = Math.Clamp(height / MinimumBandHeight, 1, _engines.Length);
            var bands = new List<Token>[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = count }, i =>
            {
                int ownTop = height * i / count;
                int ownBottom = height * (i + 1) / count;
                int top = Math.Max(0, ownTop - BandOverlap);
                int bottom = Math.Min(height, ownBottom + BandOverlap);
                bands[i] = RecognizeBand(_engines[i], prepared, top, bottom, ownTop, ownBottom);
            });
            return bands.SelectMany(band => band).ToList();
        }

        /// <summary>
        /// Runs one native engine on one horizontal band of a prepared image.
        /// </summary>
        /// <param name="engine">The engine; no other thread may use it at the same time.</param>
        /// <param name="prepared">The prepared image.</param>
        /// <param name="top">The first row of the band, in pixels of the prepared image.</param>
        /// <param name="bottom">The row after the last row of the band.</param>
        /// <param name="ownTop">The first row of the part of the band whose words are kept.</param>
        /// <param name="ownBottom">The row after the last row of the part whose words are kept.</param>
        /// <returns>The words whose vertical middle lies in the kept part, in original image coordinates.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the band cannot be cut out or encoded.</exception>
        private List<Token> RecognizeBand(Engine engine, SKBitmap prepared, int top, int bottom, int ownTop, int ownBottom)
        {
            using var band = new SKBitmap();
            if (!prepared.ExtractSubset(band, new SKRectI(0, top, prepared.Width, bottom)))
            {
                throw new InvalidOperationException("The image band could not be cut out.");
            }
            using SKData png = band.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidOperationException("The image band could not be encoded as PNG.");
            using TesseractImage pix = TesseractImage.LoadFromMemory(png.ToArray());
            using Page page = engine.Process(pix, PageSegMode.SparseText);

            // The words come back in band coordinates; move them down by the position of the band.
            double offset = top / Scale;
            double keepFrom = ownTop / Scale;
            double keepTo = ownBottom / Scale;
            var tokens = new List<Token>();
            foreach (Token token in ParseTsv(page.TsvText, Scale))
            {
                Box box = token.Box with { Y0 = token.Box.Y0 + offset, Y1 = token.Box.Y1 + offset };
                double middle = (box.Y0 + box.Y1) / 2;
                if (middle >= keepFrom && middle < keepTo)
                {
                    tokens.Add(token with { Box = box });
                }
            }
            return tokens;
        }
    }
}