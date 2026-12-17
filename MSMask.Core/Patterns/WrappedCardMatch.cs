using MSMask.Core.Models;

namespace MSMask.Core.Patterns
{
    /// <summary>
    /// Represents a card number that is split over two lines.
    /// </summary>
    /// <param name="UpperLineId">The <see cref="Lines.TextLine.LineId"/> of the line that holds the first part.</param>
    /// <param name="UpperSpan">The character range of the first part inside the upper line's text.</param>
    /// <param name="LowerLineId">The <see cref="Lines.TextLine.LineId"/> of the line that holds the rest.</param>
    /// <param name="LowerSpan">The character range of the rest inside the lower line's text.</param>
    /// <param name="Text">The card number as written, both parts joined without a separator.</param>
    /// <param name="Box">The box that covers both parts.</param>
    public record WrappedCardMatch(int UpperLineId, TextSpan UpperSpan, int LowerLineId, TextSpan LowerSpan, string Text, Box Box);
}
