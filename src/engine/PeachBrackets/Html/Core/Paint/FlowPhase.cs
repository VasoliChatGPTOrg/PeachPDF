namespace PeachBrackets.Html.Paint
{
    /// <summary>What the in-flow blocks of one stacking context are painted with in one sweep over them (see <see cref="FragmentPainter.PaintLayer"/>).</summary>
    internal enum FlowPhase
    {
        /// <summary>Everything a block has: its decoration, then its content.</summary>
        Both,

        /// <summary>Only the backgrounds, borders and shadows of the blocks (CSS 2.1 Appendix E step 4).</summary>
        Backgrounds,

        /// <summary>Only what is in the blocks: text, inline boxes and what paints as one unit among them (step 7).</summary>
        Content,
    }
}
