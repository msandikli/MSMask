using System.Text.RegularExpressions;
using MSMask.Core.Lines;
using MSMask.Core.Models;
using MSMask.Core.Rules;

namespace MSMask.Core.Patterns
{
    /// <summary>
    /// Finds card numbers that are wrapped onto two lines, for example inside a narrow table cell.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="LineBuilder"/> groups words by row, so a 16-digit number that the screen wraps as
    /// <c>5571135571135</c> / <c>575</c> becomes two separate lines. Neither line contains a whole card
    /// number, so the per-line rules miss it. Worse, the first part alone can pass the Luhn check by chance
    /// (about one in ten), and then only that part is masked while the rest stays readable.
    /// </para>
    /// <para>
    /// This class looks for a line that ends with digits and a line just below it that starts with digits.
    /// The two digit runs are joined without a separator and <see cref="CreditCardRule"/> is run on the
    /// joined text. Only matches that cross the join point are reported; matches inside one line are already
    /// found by the per-line rules.
    /// </para>
    /// <para>
    /// The lower part must sit directly under the upper part: its top edge must be below the middle of the
    /// upper part, the vertical gap must be at most <see cref="MaxGapFactor"/> times the text height, and the
    /// two parts must be aligned on the left or on the right edge (within one text height). These conditions
    /// keep numbers from neighbouring table rows or columns from being joined.
    /// </para>
    /// </remarks>
    public static class WrappedCardMatcher
    {
        /// <summary>
        /// The maximum vertical gap between the two parts, as a multiple of the text height.
        /// </summary>
        /// <remarks>
        /// Digit boxes are only about as tall as capital letters, so with normal line spacing the empty space
        /// between two lines is already a little more than one box height.
        /// </remarks>
        public const double MaxGapFactor = 1.5;

        /// <summary>
        /// The maximum difference between the left edges (or the right edges) of the two parts,
        /// as a multiple of the text height.
        /// </summary>
        public const double MaxAlignFactor = 1.0;

        /// <summary>
        /// Digits at the end of a line, where each digit may be separated from the next by one space or dash.
        /// </summary>
        private static readonly Regex TrailingDigits = PatternRule.CreateRegex(@"(?<![0-9])[0-9](?:[ \-]?[0-9])*$");

        /// <summary>
        /// Digits at the start of a line, where each digit may be separated from the next by one space or dash.
        /// </summary>
        private static readonly Regex LeadingDigits = PatternRule.CreateRegex(@"^[0-9](?:[ \-]?[0-9])*(?![0-9])");

        /// <summary>
        /// The rule that decides whether the joined digits form a card number.
        /// </summary>
        private static readonly CreditCardRule CardRule = new();

        /// <summary>
        /// Finds the card numbers that are split over two lines.
        /// </summary>
        /// <param name="lines">The lines built by <see cref="LineBuilder.Build"/>.</param>
        /// <param name="checksum">
        /// <see langword="true"/> to require a valid Luhn check digit; <see langword="false"/> to skip validation.
        /// </param>
        /// <returns>
        /// The wrapped card numbers, ordered from top to bottom. A line part is used by at most one match.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="lines"/> is <see langword="null"/>.</exception>
        public static List<WrappedCardMatch> FindMatches(IReadOnlyList<TextLine> lines, bool checksum = true)
        {
            ArgumentNullException.ThrowIfNull(lines);
            var matches = new List<WrappedCardMatch>();

            // The leading span of every line that was already used as a lower part.
            var usedLower = new Dictionary<int, TextSpan>();

            foreach (TextLine upper in lines.OrderBy(l => l.Box.Y0))
            {
                Match tail = TrailingDigits.Match(upper.Text);
                if (!tail.Success)
                {
                    continue;
                }
                var upperRun = new TextSpan(tail.Index, tail.Index + tail.Length);
                if (usedLower.TryGetValue(upper.LineId, out TextSpan used) && Overlaps(used, upperRun))
                {
                    continue;
                }
                Box? upperBox = upper.SpanBox(upperRun.Start, upperRun.End);
                if (upperBox is null)
                {
                    continue;
                }

                WrappedCardMatch? best = null;
                double bestGap = double.MaxValue;
                foreach (TextLine lower in lines)
                {
                    if (lower.LineId == upper.LineId || usedLower.ContainsKey(lower.LineId))
                    {
                        continue;
                    }
                    Match head = LeadingDigits.Match(lower.Text);
                    if (!head.Success)
                    {
                        continue;
                    }
                    var lowerRun = new TextSpan(head.Index, head.Index + head.Length);
                    Box? lowerBox = lower.SpanBox(lowerRun.Start, lowerRun.End);
                    if (lowerBox is null || !IsDirectlyBelow(upperBox.Value, lowerBox.Value, out double gap) || gap >= bestGap)
                    {
                        continue;
                    }

                    WrappedCardMatch? match = Join(upper, upperRun, lower, lowerRun, checksum);
                    if (match is not null)
                    {
                        best = match;
                        bestGap = gap;
                    }
                }

                if (best is not null)
                {
                    matches.Add(best);
                    usedLower[best.LowerLineId] = best.LowerSpan;
                }
            }
            return matches;
        }

        /// <summary>
        /// Determines whether the lower part sits directly under the upper part.
        /// </summary>
        /// <param name="upper">The box of the digits at the end of the upper line.</param>
        /// <param name="lower">The box of the digits at the start of the lower line.</param>
        /// <param name="gap">
        /// When this method returns, the vertical distance from the bottom of <paramref name="upper"/> to the top
        /// of <paramref name="lower"/>; negative when the boxes overlap vertically.
        /// </param>
        /// <returns><see langword="true"/> if the two parts can be one wrapped number; otherwise <see langword="false"/>.</returns>
        public static bool IsDirectlyBelow(Box upper, Box lower, out double gap)
        {
            gap = lower.Y0 - upper.Y1;
            double height = Math.Max(1.0, Math.Max(upper.Height, lower.Height));
            if (lower.Y0 < upper.Y0 + upper.Height / 2 || gap > MaxGapFactor * height)
            {
                return false;
            }
            double tolerance = MaxAlignFactor * height;
            bool leftAligned = Math.Abs(lower.X0 - upper.X0) <= tolerance;
            bool rightAligned = Math.Abs(lower.X1 - upper.X1) <= tolerance;
            return leftAligned || rightAligned;
        }

        /// <summary>
        /// Joins two digit runs and returns the longest card number that crosses the join point.
        /// </summary>
        /// <param name="upper">The upper line.</param>
        /// <param name="upperRun">The digits at the end of <paramref name="upper"/>.</param>
        /// <param name="lower">The lower line.</param>
        /// <param name="lowerRun">The digits at the start of <paramref name="lower"/>.</param>
        /// <param name="checksum"><see langword="true"/> to require a valid Luhn check digit.</param>
        /// <returns>The wrapped card number, or <see langword="null"/> when no card number crosses the join point.</returns>
        private static WrappedCardMatch? Join(TextLine upper, TextSpan upperRun, TextLine lower, TextSpan lowerRun, bool checksum)
        {
            string upperDigits = upper.Text[upperRun.Start..upperRun.End];
            string lowerDigits = lower.Text[lowerRun.Start..lowerRun.End];
            string joined = upperDigits + lowerDigits;
            int join = upperDigits.Length;

            TextSpan? longest = null;
            foreach (TextSpan span in CardRule.FindSpans(joined, checksum))
            {
                if (span.Start < join && span.End > join && (longest is null || span.Length > longest.Value.Length))
                {
                    longest = span;
                }
            }
            if (longest is null)
            {
                return null;
            }

            var upperSpan = new TextSpan(upperRun.Start + longest.Value.Start, upperRun.End);
            var lowerSpan = new TextSpan(lowerRun.Start, lowerRun.Start + longest.Value.End - join);
            Box? upperBox = upper.SpanBox(upperSpan.Start, upperSpan.End);
            Box? lowerBox = lower.SpanBox(lowerSpan.Start, lowerSpan.End);
            if (upperBox is null || lowerBox is null)
            {
                return null;
            }
            return new WrappedCardMatch(upper.LineId, upperSpan, lower.LineId, lowerSpan,
                joined[longest.Value.Start..longest.Value.End], upperBox.Value.Union(lowerBox.Value));
        }

        /// <summary>
        /// Determines whether two character ranges share at least one character.
        /// </summary>
        /// <param name="a">The first range.</param>
        /// <param name="b">The second range.</param>
        /// <returns><see langword="true"/> if the ranges overlap; ranges that only touch do not overlap.</returns>
        public static bool Overlaps(TextSpan a, TextSpan b) => a.Start < b.End && b.Start < a.End;
    }
}
