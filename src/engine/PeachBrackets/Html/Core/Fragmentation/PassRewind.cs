using PeachBrackets.Html.Dom;
using System.Collections.Generic;

namespace PeachBrackets.Html.Fragmentation
{
    /// <summary>
    /// Undoes the layout produced <i>after</i> a fragmentainer pass was entered, so that pass can be run
    /// again from the record it was entered with
    /// (<see href="https://www.w3.org/TR/css-break-3/#possible-breaks">css-break-3 §4.3</see>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Three callers re-run a pass and so need the same rollback: the multi-column engine, which abandons a
    /// fill attempt when <c>column-fill: balance</c> has to try another target; the driver, which re-enters
    /// the pass that placed a keep-with-next run's head; and the driver again, which re-enters the pass
    /// that has just ended to give <c>widows</c> the lines it asks for. All three hand back a box tree that
    /// must look the way it did when that pass began, and "the way it looked" is stated entirely by the
    /// resumption record itself — one link per ancestor, down to the box that stopped.
    /// </para>
    /// <para>
    /// A pass entered with <b>no</b> record laid everything out from the start, so everything goes back:
    /// each of the children it was going to lay out is reset outright, which is what lets its prologue —
    /// the owner of <c>RectanglesReset</c> — run again.
    /// </para>
    /// <para>
    /// A resumed pass divides a container's children in three, and that division is the whole of it.
    /// Children below the resume point were placed in fragmentainers already filled and still hold the
    /// geometry those fragments were built from: resetting one blanks a fragment already emitted.
    /// Children above it are laid out by the pass from the start, exactly as on a starting pass, and need
    /// the full reset — without it the abandoned attempt's per-line rectangles stay on the box, keyed by
    /// line boxes nothing points at any more. And the child <i>at</i> it is neither: it is continuing, so
    /// only what the abandoned attempt added to it may go
    /// (<see cref="CssBox.DiscardLineBoxesFrom"/>).
    /// </para>
    /// <para>
    /// Skipping the lot is what let a retry re-finalize the abandoned attempt's own line boxes and throw
    /// out of <see cref="CssLineBox.AssignRectanglesToBoxes"/> — once from the columns engine, and once
    /// from the driver's own re-entry.
    /// </para>
    /// </remarks>
    internal static class PassRewind
    {
        /// <summary>
        /// Rolls the box tree back to the state it was in when the pass entered with
        /// <paramref name="resume"/> began.
        /// </summary>
        /// <param name="resume">the record that pass was entered with, or null where it began the flow.</param>
        /// <param name="fromTheStart">
        /// the children that pass was going to lay out from the start, used only where
        /// <paramref name="resume"/> is null: the fragmentation-context root's for the driver, the
        /// container's own in-flow children for an engine driving fragmentainers of its own.
        /// </param>
        /// <remarks>
        /// Walks the same chain the resumption itself walks, so at every level the boundary child is told
        /// to discard only what it added while its later siblings, which the pass laid out from the start,
        /// are reset outright. Which child is the boundary is settled by <i>identity</i> rather than by the
        /// index: the record names its own box, and between the pass that recorded it and the pass being
        /// re-run a child list can be restructured (a repeating <c>&lt;thead&gt;</c> is detached and
        /// replaced by proxies), so an index alone could name a different box than the one continuing.
        /// </remarks>
        /// <param name="rearm">
        /// whether the boxes put back also decide their breaks afresh (<see cref="CssBox.RearmBreakDecisions"/>): for a pass that is run again with
        /// another amount of room, where the breaks fall elsewhere and the corrections the discarded run spent are needed again. A re-entry that a
        /// correction itself asked for must not do so, or the correction would be asked for without end.
        /// </param>
        internal static void RollBackTo(BreakToken? resume, IReadOnlyList<CssBox> fromTheStart, bool rearm = false)
        {
            if (resume is null)
            {
                foreach (var child in fromTheStart)
                {
                    PutBack(child, rearm);
                }

                return;
            }

            switch (resume)
            {
                case InlineBreakToken inline:
                    inline.Box.DiscardLineBoxesFrom(inline.CompletedLineCount);
                    break;

                // Only the floats a column deferred are owed: every child after the float was placed there and is not laid out again by this pass, so
                // resetting it would leave its words awaiting a fragmentainer nothing gives them (#2318).
                case BlockBreakToken { OwesOnlyDeferredFloats: true } owed:
                    PutBackTheFloats(owed, rearm);
                    break;

                // A break-before names a child the pass lays out from the start, so it is reset like any
                // other rather than descended into: there is no deeper link to follow.
                case BlockBreakToken block:
                    PutBackTheFloats(block, rearm);

                    for (var i = block.ResumeChildIndex; i < block.Box.Boxes.Count; i++)
                    {
                        var child = block.Box.Boxes[i];

                        if (block.ChildToken is { } childToken && ReferenceEquals(child, childToken.Box))
                        {
                            RollBackTo(childToken, fromTheStart, rearm);
                        }
                        else
                        {
                            PutBack(child, rearm);
                        }
                    }

                    break;

                // The cells of a row and the items of a grid or flexbox go on beside one another, each from its own record. What comes after them is placed by its engine,
                // which begins it afresh.
                default:
                    foreach (var continuation in resume.FanOutContinuations)
                    {
                        RollBackTo(continuation, fromTheStart, rearm);
                    }

                    break;
            }
        }

        private static void PutBackTheFloats(BlockBreakToken stopped, bool rearm)
        {
            if (stopped.Floats is null) return;

            foreach (var (floated, from, _) in stopped.Floats.Floats) RollBackTo(from, [floated], rearm);
        }

        private static void PutBack(CssBox box, bool rearm)
        {
            // Asked before the reset: a box the discarded passes never came to has spent nothing, and after the reset it looks like one that they did.
            if (rearm && !box.IsPutBack && !box.NeverTouchedThisLayout) box.RearmBreakDecisions();

            box.ResetForRefill();
        }
    }
}
