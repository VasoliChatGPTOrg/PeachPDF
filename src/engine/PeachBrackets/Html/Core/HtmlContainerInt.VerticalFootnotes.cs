using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Html
{
    // The notes of a vertical flow that is cut into pages. They stand beside its text on each page (VerticalFootnotePlan), which the flow settles itself while it is cut,
    // so that nothing here takes part in the room at the foot of a page.
    internal sealed partial class HtmlContainerInt
    {
        /// <summary>The notes of one page of a vertical flow: the line before them, and the bodies that are on the page, whole or in part.</summary>
        private sealed record VerticalFootnotes(CssBox Flow, Rect Divider, string? DividerColor, List<(CssBox Body, IReadOnlySet<CssBox> Cut)> Bodies);

        private readonly Dictionary<int, List<VerticalFootnotes>> _verticalFootnotesBySlot = [];

        private readonly HashSet<CssBox> _flowsWithNotesBesideTheText = [];

        private bool HasItsNoteBesideTheText(CssBoxFootnoteCall call)
        {
            if (_flowsWithNotesBesideTheText.Count == 0) return false;

            for (var box = call.ParentBox; box is not null; box = box.ParentBox)
            {
                if (_flowsWithNotesBesideTheText.Contains(box)) return true;
            }

            return false;
        }

        /// <summary>The calls in <paramref name="flow"/> that are shown, in document order.</summary>
        internal List<CssBoxFootnoteCall> FootnoteCallsIn(CssBox flow) =>
            FootnoteCalls.FindAll(call => FootnoteStack.IsIn(call, flow) && IsInRenderedTree(call));

        /// <summary>Forgets the notes placed beside the text of <paramref name="flow"/>, which is laid out again.</summary>
        internal void ForgetNotesBesideTheTextOf(CssBox flow)
        {
            if (!_flowsWithNotesBesideTheText.Remove(flow)) return;
            foreach (var areas in _verticalFootnotesBySlot.Values) areas.RemoveAll(area => area.Flow == flow);
        }

        /// <summary>
        /// Lays the notes of <paramref name="calls"/> out with lines as long as those of the text, at the start of the axis of their flow, and shares the pages between them
        /// and the text of <paramref name="root"/>.
        /// </summary>
        internal async ValueTask<VerticalFootnotePlan> PlanNotesBesideTheText(
            Canvas g, VerticalColumnFlow.Node root, VerticalColumnFlow.BlockAxis axis, List<CssBoxFootnoteCall> calls,
            double available, double lineTop, double lineLength, int firstSlot)
        {
            var anchors = VerticalColumnFlow.NodesOf(root);
            var notes = new List<VerticalFootnotePlan.Note>(calls.Count);

            foreach (var call in calls)
            {
                if (VerticalColumnFlow.NodeOf(call, anchors) is not { } anchor) continue;

                await FootnoteBodyLayout.LayoutFootnoteBodyBesideTheText(g, call.Body, axis, available, lineTop, lineLength, this);
                notes.Add(new VerticalFootnotePlan.Note(call, VerticalColumnFlow.BuildBlock(call.Body, axis), anchor));
            }

            // Which page is which slot is known only when blank pages before a chapter are; the first page's rule decides for all of them before that.
            var plan = new VerticalFootnotePlan(root, available, FootnoteBodySpacing, page => ResolveFootnoteAreaRule(firstSlot + page, available));
            plan.Settle(notes);
            return plan;
        }

        /// <summary>Moves the notes of <paramref name="plan"/> to their pages, whose strips are <paramref name="pages"/>.</summary>
        internal void PlaceNotesBesideTheText(
            CssBox flow, VerticalFootnotePlan plan, VerticalColumnFlow.BlockAxis axis, List<VerticalColumnFlow.Strip> pages, double available, double lineTop)
        {
            _flowsWithNotesBesideTheText.Add(flow);
            var strips = new Dictionary<VerticalFootnotePlan.Note, List<VerticalColumnFlow.Strip>>();
            var areas = new Dictionary<VerticalFootnotePlan.Note, List<VerticalFootnotes>>();

            for (var i = 0; i < plan.Pages.Count; i++)
            {
                if (plan.Pages[i].Parts.Count == 0) continue;

                var slot = SlotStartingAt(lineTop + pages[i].Dy);
                var rule = ResolveFootnoteAreaRule(slot, available);
                var start = available - plan.Pages[i].Extent;
                var (left, right) = axis.Physical(start - rule.DividerToBodyGap - rule.DividerThickness, start - rule.DividerToBodyGap);
                var area = new VerticalFootnotes(flow, new Rect(left, lineTop + pages[i].Dy, right - left, pages[i].Height), rule.DividerColor, []);

                if (!_verticalFootnotesBySlot.TryGetValue(slot, out var bySlot)) _verticalFootnotesBySlot[slot] = bySlot = [];
                bySlot.Add(area);

                foreach (var part in plan.Pages[i].Parts)
                {
                    if (!strips.TryGetValue(part.Note, out var cut)) strips[part.Note] = cut = part.Note.Cut();
                    if (!areas.TryGetValue(part.Note, out var shownIn)) areas[part.Note] = shownIn = [];
                    shownIn.Add(area);

                    cut[part.Strip].Origin = start + part.Start;
                    cut[part.Strip].Dy = pages[i].Dy;
                    cut[part.Strip].Height = pages[i].Height;
                }
            }

            foreach (var (note, cut) in strips)
            {
                VerticalColumnFlow.Move(note.Body, axis, cut);
                var inPieces = VerticalColumnFlow.BoxesInPieces(note.Body);
                foreach (var area in areas[note]) area.Bodies.Add((note.Call.Body, inPieces));
            }
        }

        /// <summary>The notes beside the text of <paramref name="slot"/>, in the space of its page.</summary>
        private void AddNotesBesideTheText(int slot, double localOriginY, List<FootnoteAreaFragment> fragments)
        {
            if (!_verticalFootnotesBySlot.TryGetValue(slot, out var areas)) return;

            foreach (var area in areas)
            {
                var bodies = area.Bodies
                    .Select(body => MarginBoxContentFragmentBuilder.BuildPage(body.Body, PageTopOf(slot), PageTopOf(slot + 1), localOriginY, body.Cut))
                    .OfType<BoxFragment>()
                    .ToList();

                if (bodies.Count == 0) continue;

                var divider = area.Divider;
                fragments.Add(new FootnoteAreaFragment(
                    new Rect(divider.X, divider.Y - localOriginY, divider.Width, divider.Height), bodies, area.DividerColor, FootnoteAreaScope.Page));
            }
        }
    }
}
