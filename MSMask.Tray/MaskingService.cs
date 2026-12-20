using MSMask.Core;
using MSMask.Core.Ner;
using MSMask.Core.Ocr;
using SkiaSharp;

namespace MSMask.Tray
{
    /// <summary>
    /// Owns the OCR engine, the NER model and the pipeline that masks screenshots.
    /// </summary>
    /// <remarks>
    /// Loading the OCR data and the NER model takes a few seconds, so one instance is created when the
    /// application starts and used for every screenshot. Calls to <see cref="MaskAsync"/> must not overlap;
    /// the tray application lets only one screenshot be processed at a time.
    /// </remarks>
    public sealed class MaskingService : IDisposable
    {
        /// <summary>
        /// The number of horizontal bands a screenshot is cut into for OCR: half of the logical processors,
        /// at least 1 and at most 4. More bands did not make a 3840 × 1080 screenshot faster.
        /// </summary>
        public static readonly int OcrBandCount = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

        /// <summary>
        /// The OCR engine that reads the words in the screenshot.
        /// </summary>
        private readonly TesseractOCREngine _engine;

        /// <summary>
        /// The NER model that finds person names and places.
        /// </summary>
        private readonly BertEntityRecognizer _recognizer;

        /// <summary>
        /// The pipeline that detects and masks the sensitive data.
        /// </summary>
        private readonly Pipeline _pipeline;

        /// <summary>
        /// Initializes a new instance of the <see cref="MaskingService"/> class and loads the OCR data and the
        /// NER model.
        /// </summary>
        /// <exception cref="DirectoryNotFoundException">Thrown when the tessdata folder or the NER model folder cannot be found.</exception>
        /// <exception cref="FileNotFoundException">Thrown when a required OCR or model file is missing.</exception>
        public MaskingService()
        {
            _engine = new TesseractOCREngine(bandCount: OcrBandCount);
            try
            {
                _recognizer = new BertEntityRecognizer();
            }
            catch
            {
                _engine.Dispose();
                throw;
            }
            _pipeline = new Pipeline(_engine, ner: new NerDetector(_recognizer));
        }

        /// <summary>
        /// Finds the sensitive data in an image and covers it with black boxes.
        /// </summary>
        /// <param name="image">The screenshot. It is not changed.</param>
        /// <param name="cancellationToken">A token that cancels the work.</param>
        /// <returns>The masked copy of the image and the detections. The caller must dispose it.</returns>
        public Task<MaskedImage> MaskAsync(SKBitmap image, CancellationToken cancellationToken = default) =>
            _pipeline.MaskAsync(image, cancellationToken);

        /// <summary>
        /// Releases the NER model and the OCR engine.
        /// </summary>
        public void Dispose()
        {
            _recognizer.Dispose();
            _engine.Dispose();
        }
    }
}