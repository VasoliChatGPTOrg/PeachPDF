using PeachBrackets.Css;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// First-baseline discovery shared by the flex (<see cref="CssLayoutEngineFlex"/>) and grid
    /// (<see cref="CssLayoutEngineGrid"/>) engines for <c>baseline</c> box alignment. An item's baseline is
    /// the first font baseline of its content (CSS Box Alignment §9 / Flexbox §8.5) — the first in-flow line
    /// box in document order.
    /// </summary>
    internal static class BaselineAlignment
    {
        /// <summary>
        /// The first baseline within <paramref name="box"/>'s subtree, in document order (depth-first, skipping out-of-flow and <c>display:none</c> descendants): that of
        /// a line, or of a table's first row. A picture on a block of its own has none, unless it is an item itself.
        /// </summary>
        private static double? FindFirstBaseline(CssBox box)
        {
            if (box.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.InlineTable && CssLayoutEngine.FirstRowBaselineOf(box) is { } ofItsRow) return ofItsRow;

            if (box.LineBoxes.Count > 0)
            {
                var word = CssBox.FirstWordOccurence(box, box.LineBoxes[0]);
                return word is null or { IsImage: true } ? box.LineBoxes[0].BaselineY : word.Top + word.OwnerBox.ActualFont.Ascent;
            }

            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsOutOfFlow) continue;
                if (child.IsReplacedBlockWrapper && !CssBox.IsFlexOrGridItem(child)) continue;

                if (FindFirstBaseline(child) is { } found) return found;
            }

            return null;
        }

        /// <summary>
        /// Computes an item's baseline offset from its own start (top) edge — the first font baseline of its
        /// content. Returns null if the item has no line-box content anywhere, in which case the caller falls
        /// back to start alignment.
        /// </summary>
        /// <remarks>
        /// Deliberately reconstructs the baseline from the first word rather than reading the line's own
        /// <see cref="CssLineBox.BaselineY"/>: the flex and grid engines ask this during their own sizing
        /// passes, before the item's line boxes have been through
        /// <c>CssLayoutEngine.ApplyVerticalAlignment</c> and had a baseline resolved, so the stored value
        /// would be missing (or, on a re-laid-out box tree, left over from an earlier pass). The word is
        /// positioned by the flow itself and is available either way. A line that begins with a box or a picture is asked for the baseline it was made around.
        /// </remarks>
        public static double? GetItemBaselineOffset(CssBox box) => FindFirstBaseline(box) - box.Location.Y;
    }
}
