using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Dom
{
    /// <summary>Percentage widths in vertical text, whose width is its block size.</summary>
    internal partial class CssBox
    {
        /// <summary>
        /// In vertical text the width of a box is its block size, which follows from its lines unless it is stated. A percentage of one that is not behaves as <c>auto</c>, as <c>none</c> for
        /// <c>max-width</c> and as <c>0</c> for <c>min-width</c> (CSS 2.1 section 10.5 and css-sizing-3 section 5.2.1, along the axis CSS Writing Modes 4 section 7.1 gives them). Written
        /// over the property like <c>calc-size()</c>, for one layout, so that every engine sees it.
        /// </summary>
        internal void DropPercentagesOfAnUnknownBlockSize()
        {
            RestoreCalcSizes();
            if (!CssValueParser.DependsOnPercentage(Width) && !CssValueParser.DependsOnPercentage(MinWidth) && !CssValueParser.DependsOnPercentage(MaxWidth)) return;
            if (ParentBox is null || IsAbsolutelyPositioned || (ParentBox.IsReplacedBlockWrapper ? ParentBox : this).ContainingBlock is not { } container || container.HasKnownBlockSizeForPercentages()) return;

            if (CssValueParser.DependsOnPercentage(Width)) ReplaceSize(0, Keywords.Auto);
            if (CssValueParser.DependsOnPercentage(MinWidth)) ReplaceSize(1, "0");
            if (CssValueParser.DependsOnPercentage(MaxWidth)) ReplaceSize(2, Keywords.None);
        }

        private void ReplaceSize(int slot, string value)
        {
            var source = GetCalcSizeSlot(slot);
            SetCalcSizeSlot(slot, value);
            RecordCalcSizeResolution(slot, source);
        }

        /// <summary>Whether a percentage width of a child of this box has something to be a percentage of: always but in a vertical box as wide as its lines.</summary>
        private bool HasKnownBlockSizeForPercentages()
        {
            if (ParentBox is null || !WritingMode.Value.IsVertical()) return true;

            // An item of a grid is as wide as its area.
            if (DerivedStyle.ActualDisplay is Keywords.Grid or Keywords.InlineGrid || ParentBox?.DerivedStyle.ActualDisplay is Keywords.Grid or Keywords.InlineGrid) return true;
            if (IsAbsolutelyPositioned && Left.Value.IsValue && Right.Value.IsValue) return true;
            if (!CssValueParser.IsValidLength(Width)) return IsStretchedItemOfAKnownWidth();
            if (!CssValueParser.DependsOnPercentage(Width)) return true;

            return IsAbsolutelyPositioned || ContainingBlock is not { } container || container.HasKnownBlockSizeForPercentages();
        }

        // An item of a flex container takes its size from one whose own is known (css-flexbox-1 section 9.8).
        private bool IsStretchedItemOfAKnownWidth() =>
            ParentBox is { } parent && parent.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.InlineFlex && parent.HasKnownBlockSizeForPercentages();
    }
}
