using MSMask.Core.Lines;
using MSMask.Core.Models;
using MSMask.Core.Patterns;
using MSMask.Core.Tests.Fakes;
using SkiaSharp;

namespace MSMask.Core.Tests
{
    /// <summary>
    /// Unit tests for <see cref="WrappedCardMatcher"/> and for how <see cref="Pipeline"/> uses it.
    /// </summary>
    /// <remarks>
    /// Every word box is 20 pixels high. Two lines of the same cell are 30 pixels apart (a 10-pixel gap),
    /// which is how a narrow table cell wraps a long number.
    /// </remarks>
    public class WrappedCardMatcherTests
    {
        /// <summary>
        /// Builds the lines of two rows of words.
        /// </summary>
        /// <param name="upper">The words of the upper row.</param>
        /// <param name="lower">The words of the lower row.</param>
        /// <param name="lowerX">The left edge of the lower row.</param>
        /// <param name="lowerY">The top edge of the lower row.</param>
        /// <returns>The lines built from both rows.</returns>
        private static List<TextLine> TwoRows(string upper, string lower, double lowerX = 10, double lowerY = 40) =>
            LineBuilder.Build([
                .. FakeOcrEngine.Words(upper, y: 10),
                .. FakeOcrEngine.Words(lower, x: lowerX, y: lowerY),
            ]);

        /// <summary>
        /// A valid card number wrapped as 13 + 3 digits is found as one number that covers both parts.
        /// </summary>
        [Fact]
        public void FindMatches_NumberWrappedInCell_JoinsBothParts()
        {
            List<TextLine> lines = TwoRows("5571135571135", "575");

            WrappedCardMatch match = Assert.Single(WrappedCardMatcher.FindMatches(lines));

            Assert.Equal("5571135571135575", match.Text);
            Assert.Equal(new TextSpan(0, 13), match.UpperSpan);
            Assert.Equal(new TextSpan(0, 3), match.LowerSpan);
            Assert.Equal(new Box(10, 10, 140, 60), match.Box);
        }

        /// <summary>
        /// A number written in groups keeps its groups; the part before the number is not included.
        /// </summary>
        [Fact]
        public void FindMatches_GroupedNumberAfterLabel_StartsAtFirstGroup()
        {
            List<TextLine> lines = TwoRows("Kart 5571 1355 7113", "5575", lowerX: 60);

            WrappedCardMatch match = Assert.Single(WrappedCardMatcher.FindMatches(lines));

            Assert.Equal("5571 1355 71135575", match.Text);
            Assert.Equal(new TextSpan(5, 19), match.UpperSpan);
            Assert.Equal(60, match.Box.X0);
        }

        /// <summary>
        /// A wrapped number that fails the Luhn check is ignored, unless validation is switched off.
        /// </summary>
        [Fact]
        public void FindMatches_InvalidLuhn_IsIgnoredOnlyWithChecksum()
        {
            List<TextLine> lines = TwoRows("4546711234567", "890");

            Assert.Empty(WrappedCardMatcher.FindMatches(lines));
            Assert.Single(WrappedCardMatcher.FindMatches(lines, checksum: false));
        }

        /// <summary>
        /// Digits in the next table row are too far below to be the rest of the number.
        /// </summary>
        [Fact]
        public void FindMatches_LowerPartTooFarBelow_IsIgnored()
        {
            List<TextLine> lines = TwoRows("5571135571135", "575", lowerY: 110);

            Assert.Empty(WrappedCardMatcher.FindMatches(lines));
        }

        /// <summary>
        /// Digits in another column are neither left- nor right-aligned with the upper part.
        /// </summary>
        [Fact]
        public void FindMatches_LowerPartInAnotherColumn_IsIgnored()
        {
            List<TextLine> lines = TwoRows("5571135571135", "575", lowerX: 300);

            Assert.Empty(WrappedCardMatcher.FindMatches(lines));
        }

        /// <summary>
        /// A right-aligned cell wraps with the lower part under the end of the upper part.
        /// </summary>
        [Fact]
        public void FindMatches_RightAlignedCell_JoinsBothParts()
        {
            // The upper part ends at x = 140, so "575" (30 pixels wide) ends there too.
            List<TextLine> lines = TwoRows("5571135571135", "575", lowerX: 110);

            Assert.Equal("5571135571135575", Assert.Single(WrappedCardMatcher.FindMatches(lines)).Text);
        }

        /// <summary>
        /// When the first part alone passes the Luhn check, the pipeline reports the whole number once
        /// instead of the first part, so the last digits are masked too.
        /// </summary>
        [Fact]
        public async Task Pipeline_FirstPartPassesLuhn_ReportsWholeNumberOnly()
        {
            Assert.Equal(Kinds.KrediKarti, Assert.Single(PatternMatcher.FindMatches("4355084355084")).Kind);
            List<Token> tokens =
            [
                .. FakeOcrEngine.Words("4355084355084", y: 10),
                .. FakeOcrEngine.Words("358", y: 40),
            ];
            using var image = new SKBitmap(200, 80);

            PipelineResult result = await new Pipeline(new FakeOcrEngine(tokens)).AnalyzeAsync(image);

            Detection detection = Assert.Single(result.Detections);
            Assert.Equal(Kinds.KrediKarti, detection.Kind);
            Assert.Equal("4355084355084358", detection.Text);
            Assert.Equal(new Box(10, 10, 140, 60), detection.Box);
        }

        /// <summary>
        /// Two complete cards listed one under the other stay two cards, even when the end of the first and
        /// the start of the second happen to form a Luhn-valid number.
        /// </summary>
        [Fact]
        public async Task Pipeline_TwoCardsInColumn_AreNotJoined()
        {
            // "9350 1145" + "5419 7729" gives 9350 11455419 7729, which passes the Luhn check.
            List<TextLine> lines = TwoRows("9792 4303 9350 1145", "5419 7729 2378 4639");
            Assert.Equal("9350 11455419 7729", Assert.Single(WrappedCardMatcher.FindMatches(lines)).Text);
            List<Token> tokens =
            [
                .. FakeOcrEngine.Words("9792 4303 9350 1145", y: 10),
                .. FakeOcrEngine.Words("5419 7729 2378 4639", y: 40),
            ];
            using var image = new SKBitmap(300, 80);

            PipelineResult result = await new Pipeline(new FakeOcrEngine(tokens)).AnalyzeAsync(image);

            Assert.Equal(["5419 7729 2378 4639", "9792 4303 9350 1145"], result.Detections.Select(d => d.Text).Order());
        }

        /// <summary>
        /// Digits that another rule already claimed, such as the end of an IBAN, are not joined into a card.
        /// </summary>
        [Fact]
        public async Task Pipeline_IbanAbove_IsNotJoinedIntoCard()
        {
            // "1978 6457 8413 26" + "05" passes the Luhn check, but those digits belong to the IBAN.
            List<TextLine> lines = TwoRows("TR33 0006 1005 1978 6457 8413 26", "05", lowerX: 30);
            Assert.Equal("1978 6457 8413 2605", Assert.Single(WrappedCardMatcher.FindMatches(lines)).Text);
            List<Token> tokens =
            [
                .. FakeOcrEngine.Words("TR33 0006 1005 1978 6457 8413 26", y: 10),
                .. FakeOcrEngine.Words("05", x: 30, y: 40),
            ];
            using var image = new SKBitmap(500, 80);

            PipelineResult result = await new Pipeline(new FakeOcrEngine(tokens)).AnalyzeAsync(image);

            Assert.Equal([Kinds.Iban], result.Detections.Select(d => d.Kind));
        }
    }
}
