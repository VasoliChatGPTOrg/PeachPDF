using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The end of a float at the foot of a page.</summary>
    internal partial class CssBox
    {
        /// <summary>
        /// Ends a float at the foot of its last page where only the margins after its content reach over it: a margin beside a page break is cut off there
        /// (<see href="https://www.w3.org/TR/css-break-3/#break-margins">css-break-3 section 5.2</see>), and what is left of it would take room from the text of the next page.
        /// </summary>
        private void EndFloatAtThePageFootWhereOnlyMarginsGoOver()
        {
            if (HtmlContainer is not { } container || WritingMode.Value.IsVertical()) return;

            var foot = FootOfTheContent(this);
            var pageFoot = container.PageBottomOf(container.PageIndexOf(foot - HtmlContainerInt.PageBoundaryEpsilon));

            if (foot > Location.Y && foot <= pageFoot + HtmlContainerInt.PageBoundaryEpsilon && ActualBottom > pageFoot) ActualBottom = pageFoot;

            static double FootOfTheContent(CssBox box) =>
                !CssLayoutEngine.HasDefiniteHeight(box) && !CssValueParser.IsValidLength(box.MinHeight) && box.ActualPaddingBottom + box.ActualBorderBottomWidth <= 0
                && box.LineBoxes.Count == 0 && !box.Boxes.Exists(child => child.IsFloated) && BreakPropagation.LastInFlowChild(box) is { } last && last.IsBlock
                    ? FootOfTheContent(last)
                    : box.ActualBottom;
        }

        /// <summary>The top of the margin box of this float on the page it was placed on first, where it went from there to the next one as a whole.</summary>
        internal double? TopOnThePageItLeft
        {
            get => _rare?.TopOnThePageItLeft;
            set
            {
                if (_rare is not null || value is not null) (_rare ??= new BoxRareState()).TopOnThePageItLeft = value;
            }
        }

        /// <summary>
        /// Whether this float, which ends on page <paramref name="slot"/>, has room there for all but its own bottom margin, which the next page has room for: a float is taken there with its
        /// margins, as browsers do. One that begins the page stays.
        /// </summary>
        internal bool HasNoRoomForTheMarginBelowIt(int slot)
        {
            if (!(ActualMarginBottom > 0) || WritingMode.Value.IsVertical() || HtmlContainer is not { HasRealPageGrid: true } container) return false;

            var (top, bottom) = (StaticTop - ActualMarginTop, StaticBottom + ActualMarginBottom);

            return container.PageIndexOf(StaticTop) == slot
                   && StaticBottom <= container.PageBottomOf(slot) + HtmlContainerInt.PageBoundaryEpsilon
                   && bottom > container.PageBottomOf(slot) + HtmlContainerInt.PageBoundaryEpsilon
                   && top > container.PageTopOf(slot) + HtmlContainerInt.PageBoundaryEpsilon
                   && bottom - top <= container.PageBandHeightOf(slot + 1) + HtmlContainerInt.PageBoundaryEpsilon;
        }
    }
}
