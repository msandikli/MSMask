using System.Diagnostics;
using MSMask.Core.Lines;
using MSMask.Core.Masking;
using MSMask.Core.Models;
using MSMask.Core.Ner;
using MSMask.Core.Ocr;
using MSMask.Core.Patterns;
using SkiaSharp;

namespace MSMask.Core
{
    /// <summary>
    /// Runs the whole detection process on an image: OCR, line building, pattern matching, optional NER and masking.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The evaluation tool, the tray application and the HTTP service all use this class, so the system that is
    /// measured is exactly the system that is shipped.
    /// </para>
    /// <para>
    /// The duration of every stage is recorded in <see cref="PipelineResult.TimingsMs"/> under the keys
    /// <c>"ocr"</c>, <c>"lines"</c>, <c>"patterns"</c>, <c>"ner"</c> (only with NER), <c>"mask"</c> (only when
    /// masking) and <c>"total"</c>.
    /// </para>
    /// </remarks>
    public sealed class Pipeline
    {
        /// <summary>
        /// The <see cref="Detection.Source"/> value of detections found by the pattern rules.
        /// </summary>
        public const string PatternSource = "pattern";

        /// <summary>
        /// Initializes a new instance of the <see cref="Pipeline"/> class.
        /// </summary>
        /// <param name="engine">The OCR engine that reads the words in the image.</param>
        /// <param name="checksum">
        /// <see langword="true"/> to validate check digits (TCKN, IBAN, card); <see langword="false"/> to skip
        /// validation, which is only useful for the checksum ablation experiment.
        /// </param>
        /// <param name="ner">The person name and place detector, or <see langword="null"/> to run without NER.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="engine"/> is <see langword="null"/>.</exception>
        public Pipeline(IOCREngine engine, bool checksum = true, NerDetector? ner = null)
        {
            ArgumentNullException.ThrowIfNull(engine);
            Engine = engine;
            Checksum = checksum;
            Ner = ner;
            SupportedKinds = (ner is null ? Kinds.All.Except(Kinds.NerKinds) : Kinds.All).ToHashSet();
        }

        /// <summary>
        /// Gets the OCR engine.
        /// </summary>
        public IOCREngine Engine { get; }

        /// <summary>
        /// Gets a value indicating whether check digits are validated.
        /// </summary>
        public bool Checksum { get; }

        /// <summary>
        /// Gets the person name and place detector.
        /// </summary>
        /// <value>The detector, or <see langword="null"/> when the pipeline runs without NER.</value>
        public NerDetector? Ner { get; }

        /// <summary>
        /// Gets a short name for the pipeline, used in reports.
        /// </summary>
        /// <value>The engine name, followed by <c>"+ner"</c> when NER is on; for example <c>"tesseract+ner"</c>.</value>
        public string Name => Ner is null ? Engine.Name : Engine.Name + "+ner";

        /// <summary>
        /// Gets the kinds of data this pipeline can detect.
        /// </summary>
        /// <value>
        /// Every kind when NER is on; otherwise every kind except person names and locations.
        /// The evaluation ignores labels of other kinds, so a pipeline is not punished for kinds it cannot detect.
        /// </value>
        public IReadOnlySet<string> SupportedKinds { get; }

        /// <summary>
        /// Finds the sensitive data in an image without changing it.
        /// </summary>
        /// <param name="image">The image to analyze. It is not modified.</param>
        /// <param name="cancellationToken">A token that cancels the operation between stages.</param>
        /// <returns>The detections, the stage timings and the OCR words (with line ids).</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is <see langword="null"/>.</exception>
        /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
        public async Task<PipelineResult> AnalyzeAsync(SKBitmap image, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(image);
            var result = new PipelineResult();
            long totalStart = Stopwatch.GetTimestamp();

            cancellationToken.ThrowIfCancellationRequested();
            long start = Stopwatch.GetTimestamp();
            IReadOnlyList<Token> tokens = await Engine.ReadAsync(image, cancellationToken).ConfigureAwait(false);
            result.TimingsMs["ocr"] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            cancellationToken.ThrowIfCancellationRequested();
            start = Stopwatch.GetTimestamp();
            List<TextLine> lines = LineBuilder.Build(tokens);
            result.TimingsMs["lines"] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            cancellationToken.ThrowIfCancellationRequested();
            start = Stopwatch.GetTimestamp();
            // The character ranges found by the patterns, per line, so that NER does not mask them a second time.
            var taken = new Dictionary<int, List<TextSpan>>();
            Dictionary<int, List<PatternMatch>> lineMatches = lines.ToDictionary(
                l => l.LineId, l => PatternMatcher.FindMatches(l.Text, Checksum));

            foreach (WrappedCardMatch wrapped in WrappedCardMatcher.FindMatches(lines, Checksum))
            {
                List<PatternMatch> upperMatches = lineMatches[wrapped.UpperLineId];
                List<PatternMatch> lowerMatches = lineMatches[wrapped.LowerLineId];

                // The two parts are not joined when they already make sense on their own:
                // - the lower part was found by any rule (for example two cards listed one under the other);
                // - the upper part belongs to another kind (an IBAN, a phone number);
                // - the upper part is already a full-length card of 16 or more digits.
                // Only a short card found in the upper part (12-15 digits) is treated as a piece of a longer number.
                bool claimed = lowerMatches.Any(m => OverlapsMatch(m, wrapped.LowerSpan))
                    || upperMatches.Any(m => OverlapsMatch(m, wrapped.UpperSpan)
                        && (m.Kind != Kinds.KrediKarti || m.Text.Count(char.IsAsciiDigit) >= 16));
                if (claimed)
                {
                    continue;
                }

                // A card found in one part alone is only a piece of this number, so the whole number replaces it.
                upperMatches.RemoveAll(m => OverlapsMatch(m, wrapped.UpperSpan));
                lowerMatches.RemoveAll(m => OverlapsMatch(m, wrapped.LowerSpan));
                result.Detections.Add(new Detection(Kinds.KrediKarti, wrapped.Box, wrapped.Text, PatternSource));
                AddTaken(taken, wrapped.UpperLineId, wrapped.UpperSpan);
                AddTaken(taken, wrapped.LowerLineId, wrapped.LowerSpan);
            }

            foreach (TextLine line in lines)
            {
                foreach (PatternMatch match in lineMatches[line.LineId])
                {
                    Box? box = line.SpanBox(match.Start, match.End);
                    if (box is not null)
                    {
                        result.Detections.Add(new Detection(match.Kind, box.Value, match.Text, PatternSource));
                    }
                    AddTaken(taken, line.LineId, new TextSpan(match.Start, match.End));
                }
            }
            result.TimingsMs["patterns"] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            if (Ner is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                start = Stopwatch.GetTimestamp();
                result.Detections.AddRange(await Ner.DetectAsync(lines, taken, cancellationToken).ConfigureAwait(false));
                result.TimingsMs["ner"] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            result.Tokens.AddRange(lines.SelectMany(l => l.Tokens));
            result.TimingsMs["total"] = Stopwatch.GetElapsedTime(totalStart).TotalMilliseconds;
            return result;
        }

        /// <summary>
        /// Finds the sensitive data in an image and returns a masked copy.
        /// </summary>
        /// <param name="image">The image to mask. It is not modified.</param>
        /// <param name="cancellationToken">A token that cancels the operation between stages.</param>
        /// <returns>The masked copy and the analysis. The caller must dispose the result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is <see langword="null"/>.</exception>
        /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
        public async Task<MaskedImage> MaskAsync(SKBitmap image, CancellationToken cancellationToken = default)
        {
            PipelineResult result = await AnalyzeAsync(image, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            long start = Stopwatch.GetTimestamp();
            SKBitmap masked = ImageMasker.Mask(image, result.Detections);
            double maskMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            result.TimingsMs["mask"] = maskMs;
            result.TimingsMs["total"] += maskMs;
            return new MaskedImage(masked, result);
        }

        /// <summary>
        /// Determines whether a pattern match shares at least one character with a range of the same line.
        /// </summary>
        /// <param name="match">The pattern match.</param>
        /// <param name="span">The character range.</param>
        /// <returns><see langword="true"/> if they overlap; ranges that only touch do not overlap.</returns>
        private static bool OverlapsMatch(PatternMatch match, TextSpan span) =>
            WrappedCardMatcher.Overlaps(new TextSpan(match.Start, match.End), span);

        /// <summary>
        /// Records a character range of a line as already detected, so that NER skips it.
        /// </summary>
        /// <param name="taken">The detected ranges, per line id.</param>
        /// <param name="lineId">The line that contains the range.</param>
        /// <param name="span">The detected range.</param>
        private static void AddTaken(Dictionary<int, List<TextSpan>> taken, int lineId, TextSpan span)
        {
            if (!taken.TryGetValue(lineId, out List<TextSpan>? spans))
            {
                spans = [];
                taken[lineId] = spans;
            }
            spans.Add(span);
        }
    }
}