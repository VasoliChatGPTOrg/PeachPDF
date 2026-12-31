using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Paint.Content;
using PeachBrackets.Html.Utils;
using PeachDrawing;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Paint
{
    /// <summary>
    /// The order of blocks, floats and text (<see href="https://www.w3.org/TR/CSS21/zindex.html">CSS 2.1 Appendix E</see> steps 4, 5 and 7): the backgrounds and
    /// borders of all in-flow blocks, however deep, then the floats, then the text and the inline boxes.
    /// </summary>
    /// <remarks>
    /// The three steps are three sweeps over the same boxes. The order shows only where the text of one block meets the background of a later one or a float: text that
    /// runs over the edge of a block with a <c>height</c>, a negative margin. So the sweeps are made only where that happens on the page, and everything else is
    /// painted block by block, which is also the order a reader takes the text in.
    /// </remarks>
    internal sealed partial class FragmentPainter
    {
        /// <summary>A rectangle and the lowest bottom edge among it and those before it, which ends a search backwards.</summary>
        private readonly record struct Painted(Rect Rect, double LowestSoFar);

        private readonly List<Painted> _contentSoFar = [];
        private readonly List<Painted> _floatsSoFar = [];

        /// <summary>
        /// How far two rectangles reach into each other before it shows, in points. A line is as high as its letters only up to rounding, so the box of a word sticks out
        /// a little below its block, where no letter has ink.
        /// </summary>
        private const double MeetingDepth = 0.3;

        private FlowPhase _flowPhase;

        /// <summary>
        /// Whether <paramref name="box"/> is an in-flow block, whose background belongs to one sweep and whose content to another. Everything else paints as one unit
        /// where the text goes.
        /// </summary>
        private static bool IsBlockOfTheFlow(CssBox box) =>
            !box.IsInline && !box.IsMarkerPseudoElement && !StackingOrder.OrdersItsOwnFlow(box) && !HasReflection(box) && !HasMask(box)
            && FragmentContentPainters.For(box) is null;

        /// <summary>Whether the order of the three steps shows among what <paramref name="scope"/> holds.</summary>
        private bool ShowsTheOrderOfItsFlow(BoxFragment scope)
        {
            _contentSoFar.Clear();
            _floatsSoFar.Clear();
            return AnyMeets(scope, inline: false);
        }

        private bool AnyMeets(BoxFragment parent, bool inline)
        {
            foreach (var word in parent.Words)
            {
                if (!word.Word.IsSpaces && !word.Word.IsLineBreak && IsContentOverAFloat(word.Rect)) return true;
            }

            foreach (var child in parent.Children)
            {
                PaintStatistics.Add(ref PaintStatistics.FlowOrderNodes);
                var box = child.Box;
                if (box.Visibility.Value != Visibility.Visible || box.DerivedStyle.ActualDisplay == Keywords.None) continue;

                if (!box.IsMarkerPseudoElement && DomUtils.NeedsStackingHoist(box))
                {
                    if (box.IsOutOfFlow && !box.IsPositioned && !DomUtils.IsStackingContextBox(box) && PaintedExtent(child) is { } floated && IsFloatUnderContent(floated)) return true;
                }
                else if (!inline && IsBlockOfTheFlow(box))
                {
                    if (PaintsADecoration(box) && Meets(_contentSoFar, Inflate(child.Rect, ShadowBleed(box)))) return true;
                    if (AnyMeets(child, inline: false)) return true;
                }
                else if (box.IsInline && !box.IsMarkerPseudoElement && !DomUtils.IsAtomicInline(box) && FragmentContentPainters.For(box) is null)
                {
                    if (PaintsADecoration(box))
                    {
                        foreach (var line in child.Lines)
                        {
                            if (IsContentOverAFloat(line.Rect)) return true;
                        }
                    }

                    if (AnyMeets(child, inline: true)) return true;
                }
                else if (PaintedExtent(child) is { } unit && IsContentOverAFloat(unit))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>An outline is no decoration of this kind: it waits until all of its scope is painted (see FragmentPainter.Outlines.cs).</summary>
        private static bool PaintsADecoration(CssBox box) =>
            box.HasOwnBackground || HasOwnEdges(box) || box.CollapsedBorderSegments is { Count: > 0 };

        private bool IsContentOverAFloat(Rect rect)
        {
            Remember(_contentSoFar, rect);
            return Meets(_floatsSoFar, rect);
        }

        private bool IsFloatUnderContent(Rect rect)
        {
            Remember(_floatsSoFar, rect);
            return Meets(_contentSoFar, rect);
        }

        private static void Remember(List<Painted> painted, Rect rect)
        {
            if (rect.Width > 0 && rect.Height > 0) painted.Add(new Painted(rect, painted.Count == 0 ? rect.Bottom : Math.Max(rect.Bottom, painted[^1].LowestSoFar)));
        }

        /// <summary>Whether <paramref name="rect"/> visibly shares an area with one of <paramref name="painted"/>.</summary>
        private static bool Meets(List<Painted> painted, Rect rect)
        {
            for (var i = painted.Count - 1; i >= 0 && painted[i].LowestSoFar > rect.Top + MeetingDepth; i--)
            {
                var other = painted[i].Rect;
                if (Math.Min(other.Right, rect.Right) - Math.Max(other.Left, rect.Left) > MeetingDepth && Math.Min(other.Bottom, rect.Bottom) - Math.Max(other.Top, rect.Top) > MeetingDepth)
                    return true;
            }

            return false;
        }
    }
}
