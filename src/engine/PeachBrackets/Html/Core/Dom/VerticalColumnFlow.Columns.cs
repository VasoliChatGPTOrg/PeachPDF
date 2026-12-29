using PeachBrackets.Html.Fragmentation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Dom
{
    internal static partial class VerticalColumnFlow
    {
        /// <summary>The columns of a vertical multi-column box whose flow is cut only when it is known what each page leaves for it.</summary>
        internal sealed record UncutColumns(int Count, double ColumnSize, double Gap, double Inline, bool StartsAtBottom, bool Balances);

        /// <summary>
        /// The content of a multi-column box in a vertical flow that is cut into pages: on every page the box has a row of its columns, which are filled one after another
        /// before the next page is (css-multicol-1 section 8.2). To the flow around it the box is a block that is cut where its rows end.
        /// </summary>
        internal sealed class ColumnRows(UncutColumns columns, Node root, BlockAxis axis, double startEdge, double endEdge)
        {
            private readonly List<double> _rooms = [];

            internal UncutColumns Columns { get; } = columns;
            internal Node Root { get; } = root;
            internal BlockAxis Axis { get; } = axis;

            /// <summary>The padding and border of the box before its first line and after its last one.</summary>
            internal double StartEdge { get; } = startEdge;

            internal double EndEdge { get; } = endEdge;

            internal List<Strip> Strips { get; private set; } = [];

            /// <summary>How much of the block axis the box takes on each page, without its edges: all of it on every page but the last.</summary>
            internal List<double> Extents { get; } = [];

            /// <summary>
            /// The margin before the first lines or the first thing that is not cut, and these with what is kept with them - the header of a table with its first row: a page that has no room for them,
            /// of the <paramref name="most"/> a page has, does not begin the box.
            /// </summary>
            internal double Least(double most)
            {
                var (first, parent) = (Root, Root);
                while (first.Kids.Count > 0) (first, parent) = (first.Kids[0], first);

                first.Groups?.Settle(most);
                var tail = first.Groups is { IsRepeated: true } groups && first.Kept is not { HoldsFooter: true } ? groups.Tail : 0;
                var end = first.Line is null ? first.Kept?.To ?? first.End : parent.Kids[Math.Min(parent.Orphans, parent.Kids.Count) - 1].End;
                return end + tail - Math.Min(0, first.Start);
            }

            /// <summary>Fills the pages, the first of which leaves <paramref name="first"/> of its block axis, and the later ones what <paramref name="later"/> says.</summary>
            internal void Cut(double first, double most, Func<int, double> later)
            {
                double RoomOn(int page) => page == 0 ? first : later(page);

                if (_rooms.Count > 0 && Enumerable.Range(0, _rooms.Count).All(page => Math.Abs(_rooms[page] - RoomOn(page)) < Epsilon)) return;

                _rooms.Clear();
                Extents.Clear();
                Strips = [];
                var (page, origin, previousEnd, segment) = (0, 0d, 0d, 0);
                var run = new List<Node>();

                foreach (var kid in Root.Kids)
                {
                    if (!kid.IsSpanning)
                    {
                        run.Add(kid);
                        continue;
                    }

                    FillRows();
                    origin += Math.Max(0, kid.Start - previousEnd);
                    if (origin > 0 && origin + kid.End - kid.Start > RoomOn(page) + Epsilon) NextPage();

                    AssignAll(kid, Strips.Count);
                    Strips.Add(new Strip(segment++, 0, isSpan: true, kid.Start) { Page = page, Origin = origin, Extent = kid.End - kid.Start });
                    origin += kid.End - kid.Start;
                    previousEnd = kid.End;
                }

                FillRows();
                AssignAnchored(Root, Strips);
                Extents.Add(origin);
                for (var i = 0; i <= page; i++) _rooms.Add(RoomOn(i));

                void NextPage()
                {
                    Extents.Add(RoomOn(page));
                    page++;
                    origin = 0;
                }

                void FillRows()
                {
                    if (run.Count == 0) return;

                    // A margin before the run takes room of its first column, unless the run begins a page.
                    var start = Math.Min(previousEnd, run[0].Start);
                    if (origin > 0 && origin + run[0].Start - start >= RoomOn(page) - Epsilon)
                    {
                        NextPage();
                        start = run[0].Start;
                    }

                    var (firstPage, before) = (page, origin);
                    double SizeOf(int strip) => strip < Columns.Count ? RoomOn(firstPage) - before : RoomOn(firstPage + strip / Columns.Count);

                    var strips = Pack(run, most, 0, SizeOf, Columns.Count, start);
                    var lastRow = (strips.Count - 1) / Columns.Count;

                    if (Columns.Balances)
                    {
                        // Only the last row is balanced: the others are followed by more of the same content.
                        var (low, high) = (0d, SizeOf(lastRow * Columns.Count));
                        for (var i = 0; i < 28 && high - low > 0.05; i++)
                        {
                            var middle = (low + high) / 2;
                            if ((PackWithLastRowOf(middle).Count - 1) / Columns.Count <= lastRow) high = middle;
                            else low = middle;
                        }

                        strips = PackWithLastRowOf(high);
                    }

                    List<Strip> PackWithLastRowOf(double size) => Pack(run, most, 0, strip => strip < lastRow * Columns.Count ? SizeOf(strip) : size, Columns.Count, start);

                    var by = Strips.Count;
                    foreach (var node in run) Rebase(node, by);
                    foreach (var node in run) MeasureExtents(node, strips, by);

                    for (var i = 0; i < strips.Count; i++)
                    {
                        if (i > 0 && i % Columns.Count == 0) NextPage();

                        Strips.Add(new Strip(segment + i / Columns.Count, i % Columns.Count, isSpan: false, strips[i].Start)
                        {
                            Page = page, Origin = origin, Extent = strips[i].Extent, Opener = strips[i].Opener
                        });
                    }

                    origin += strips.Skip(lastRow * Columns.Count).Max(static strip => strip.Extent);
                    segment += lastRow + 1;
                    previousEnd = run[^1].End;
                    run.Clear();
                }
            }

            /// <summary>Where strip <paramref name="strip"/> begins, in the coordinates of the flow that <paramref name="holder"/>, the node of the box, is in.</summary>
            internal double StartOf(Node holder, Strip strip) => holder.Splits![strip.Page].Start + (strip.Page == 0 ? StartEdge : 0) + strip.Origin;
        }

        /// <summary>A line or block of the flow, which may stand in the columns of a box in it.</summary>
        internal readonly record struct Anchor(Node Node, Node? Holder)
        {
            private Strip? Column => Holder?.Rows is { } rows ? rows.Strips[Node.Strip] : null;

            /// <summary>The page the line is on.</summary>
            internal int Page => Column is { } column ? Holder!.Splits![column.Page].Strip : Node.Strip;

            internal double Start => Column is { } column ? Holder!.Rows!.StartOf(Holder, column) + Node.Start - column.Start : Node.Start;

            internal double End => Start + Node.End - Node.Start;
        }

        /// <summary>The nodes of <paramref name="root"/> whose content is in columns.</summary>
        internal static List<Node> HoldersOfColumns(Node root)
        {
            var holders = new List<Node>();
            Visit(root, node =>
            {
                if (node.Rows is not null) holders.Add(node);
            });
            return holders;
        }

        /// <summary>The tree of a flow whose box has the columns itself: one node that stands for all of its content.</summary>
        internal static Node BuildInColumns(CssBox container, BlockAxis axis, UncutColumns columns)
        {
            var rows = new ColumnRows(columns, Build(container, axis), axis, 0, 0);
            var root = new Node(container, null, 0, rows.Root.Kids[^1].End) { HoldsRows = true };
            root.Kids.Add(new Node(container, null, 0, root.End) { Rows = rows, HoldsRows = true });
            return root;
        }

        private static ColumnRows RowsOf(CssBox box, UncutColumns columns, bool blockStartIsRight)
        {
            var axis = new BlockAxis(box.ClientLeft, box.ClientRight, blockStartIsRight);
            var (before, after) = (box.ClientLeft - box.Location.X, box.ActualRight - box.ClientRight);
            var (startEdge, endEdge) = blockStartIsRight ? (after, before) : (before, after);
            return new ColumnRows(columns, Build(box, axis), axis, startEdge, endEdge);
        }

        /// <summary>Moves everything that follows <paramref name="node"/> in <paramref name="nodes"/> by <paramref name="by"/>, now that the size of the node is known.</summary>
        /// <returns>whether the node is there</returns>
        private static bool ShiftWhatFollows(IReadOnlyList<Node> nodes, Node node, double by)
        {
            var found = false;

            foreach (var other in nodes)
            {
                if (found) Shift(other, by);
                else if (ReferenceEquals(other, node)) found = true;
                else if (other.HoldsRows && ShiftWhatFollows(other.Kids, node, by))
                {
                    other.End += by;
                    foreach (var floated in other.Anchored.Where(floated => floated.Start >= node.End - Epsilon)) Shift(floated, by);
                    found = true;
                }
            }

            return found;
        }

        private static void Shift(Node node, double by) => Visit(node, moved =>
        {
            moved.Start += by;
            moved.End += by;
            moved.Displaced += by;
            foreach (var floated in moved.Anchored) Shift(floated, by);
            if (moved.Backdrop is { } backdrop) Shift(backdrop, by);
            // The pieces of a run share it, and each of them sees it move once.
            if (moved.Kept is { } run) moved.Kept = run with { From = run.From + by, To = run.To + by };
        });

        /// <summary>Moves the content of a multi-column box to the columns of the pages <paramref name="strips"/> are.</summary>
        internal static void MoveToColumns(Node node, BlockAxis axis, List<Strip> strips)
        {
            var rows = node.Rows!;
            var columns = rows.Columns;

            foreach (var strip in rows.Strips)
            {
                var page = strips[node.Splits![strip.Page].Strip];
                var (target, _) = axis.Physical(rows.StartOf(node, strip) - page.Shift, rows.StartOf(node, strip) - page.Shift);
                var (from, _) = rows.Axis.Physical(strip.Start, strip.Start);

                strip.Origin = strip.Start - (axis.BlockStartIsRight ? target - from : from - target);
                strip.Height = strip.IsSpan ? columns.Inline : columns.ColumnSize;

                var pitch = columns.ColumnSize + columns.Gap;
                strip.Dy = page.Dy + (strip.IsSpan ? 0 : columns.StartsAtBottom ? columns.Inline - columns.ColumnSize - strip.Index * pitch : strip.Index * pitch);
            }

            Move(rows.Root, rows.Axis, rows.Strips);
        }
    }
}
