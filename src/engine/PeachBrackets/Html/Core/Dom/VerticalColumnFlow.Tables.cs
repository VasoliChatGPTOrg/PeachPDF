using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Dom
{
    internal static partial class VerticalColumnFlow
    {
        /// <summary>
        /// Pieces no break may fall between: a table's header with its first row, its footer with the last one, and the rows one cell spans (css-tables-3 section 6).
        /// </summary>
        internal sealed record KeptRun(double From, double To, bool HoldsFooter);

        /// <summary>The header and footer of a table, which every strip that holds rows of it shows.</summary>
        internal sealed class RepeatedGroups(Node? header, Node? footer, double lead, double tail, double longestRow)
        {
            internal Node? Header { get; } = header;
            internal Node? Footer { get; } = footer;

            /// <summary>The block extent from the start of the header to the first row, and from the end of the last row to the end of the footer.</summary>
            internal double Lead { get; } = lead;

            internal double Tail { get; } = tail;

            /// <summary>Whether the groups were repeated in the last packing: a strip has to have room for them and a row.</summary>
            internal bool IsRepeated { get; private set; }

            internal void Settle(double blockSize) => IsRepeated = Lead + Tail + longestRow <= blockSize + Epsilon;
        }

        private static bool IsVerticalTable(CssBox box) =>
            box.DerivedStyle.ActualDisplay == Keywords.Table && box.WritingMode.Value.IsVertical() && !MonolithicContent.IsMonolithic(box);

        /// <summary>The rows of a table, which are cut between (css-tables-3 section 6), under the groups that hold them.</summary>
        private static void FillTable(Node node, BlockAxis axis, FragmentationContext context)
        {
            var pieces = new List<Node>();

            foreach (var child in node.Box.Boxes)
            {
                if (child.IsTableGridDecorationBox)
                {
                    node.Backdrop = WholeBlock(child, axis, context);
                    continue;
                }

                if (child is CssSpacingBox || child.IsOutOfFlow || child.DerivedStyle.ActualDisplay is Keywords.None or Keywords.TableColumn or Keywords.TableColumnGroup) continue;

                var kid = WholeBlock(child, axis, context);
                node.Kids.Add(kid);

                if (child is not CssProxyBox && child.DerivedStyle.ActualDisplay is Keywords.TableRowGroup or Keywords.TableHeaderGroup or Keywords.TableFooterGroup)
                {
                    foreach (var row in child.Boxes)
                    {
                        if (row.DerivedStyle.ActualDisplay == Keywords.TableRow) kid.Kids.Add(WholeBlock(row, axis, context));
                    }

                    kid.Kids.Sort(static (a, b) => a.Start.CompareTo(b.Start));
                }
            }

            node.Kids.Sort(static (a, b) => a.Start.CompareTo(b.Start));
            foreach (var kid in node.Kids) pieces.AddRange(kid.Kids.Count > 0 ? kid.Kids : [kid]);

            var header = pieces.Find(static piece => piece.Box is CssProxyBox && piece.Box.DerivedStyle.ActualDisplay == Keywords.TableHeaderGroup);
            var footer = pieces.Find(static piece => piece.Box is CssProxyBox && piece.Box.DerivedStyle.ActualDisplay == Keywords.TableFooterGroup);
            var rows = pieces.FindAll(static piece => piece.Box.DerivedStyle.ActualDisplay == Keywords.TableRow);
            if (rows.Count == 0) return;

            KeepRunsTogether(pieces, footer, axis);
            if (header is null && footer is null) return;

            var lead = header is null ? 0 : Math.Max(0, rows[0].Start - header.Start);
            var tail = footer is null ? 0 : Math.Max(0, footer.End - rows[^1].End);
            var groups = new RepeatedGroups(header, footer, lead, tail, rows.Max(static row => row.End - row.Start));

            node.Groups = groups;
            foreach (var kid in node.Kids)
            {
                if (kid.Kids.Count > 0) kid.Groups = groups;
            }

            foreach (var row in rows) row.Groups = groups;
        }

        private static void KeepRunsTogether(List<Node> pieces, Node? footer, BlockAxis axis)
        {
            var lastRow = pieces.FindLastIndex(static piece => piece.Box.DerivedStyle.ActualDisplay == Keywords.TableRow);
            var first = 0;
            var spannedTo = double.NegativeInfinity;

            for (var i = 0; i < pieces.Count; i++)
            {
                var isRow = pieces[i].Box.DerivedStyle.ActualDisplay == Keywords.TableRow;
                if (isRow)
                {
                    foreach (var cell in pieces[i].Box.Boxes) spannedTo = Math.Max(spannedTo, axis.Logical(cell.Location.X, cell.ActualRight).End);
                }

                // A caption or header before the rows goes with the first of them, what follows the rows with the last.
                if (i + 1 < pieces.Count && (!isRow && i < lastRow || i >= lastRow || spannedTo > pieces[i + 1].Start + 0.5)) continue;

                if (i > first)
                {
                    var run = new KeptRun(pieces[first].Start, pieces[i].End, footer is not null && pieces.IndexOf(footer) is var at && at >= first && at <= i);
                    for (var j = first; j <= i; j++) pieces[j].Kept = run;
                }

                first = i + 1;
            }
        }

        /// <summary>
        /// Moves a table that is cut: its rows with their strips, its header and footer to each strip that shows them, and the lines of its collapsed borders with the rows they are between.
        /// </summary>
        private static void MoveTable(Node node, BlockAxis axis, List<Strip> strips)
        {
            var groups = node.Groups is { IsRepeated: true } repeated ? repeated : null;
            var last = node.Pieces.Keys.Last();
            var own = new Dictionary<int, (double Start, double End)>();

            foreach (var kid in node.Kids)
            {
                foreach (var (strip, range) in kid.Pieces)
                    own[strip] = own.TryGetValue(strip, out var held) ? (Math.Min(held.Start, range.Start), Math.Max(held.End, range.End)) : range;
            }

            if (groups is not null)
            {
                foreach (var strip in node.Pieces.Keys.ToList())
                {
                    var piece = node.Pieces[strip];

                    if (groups.Header is { Box: CssProxyBox header } first && strip != first.Strip)
                    {
                        node.Shown.Add((strip, header.ShowAgain(axis.Displacement(first.Start - first.Displaced - strips[strip].Origin), strips[strip].Dy)));
                        piece.Start = Math.Min(piece.Start, strips[strip].Start);
                    }

                    if (groups.Footer is { Box: CssProxyBox footer } end && strip != last)
                    {
                        var at = own[strip].End + groups.Tail - (end.End - end.Start);
                        node.Shown.Add((strip, footer.ShowAgain(axis.Displacement(end.Start - end.Displaced - at + strips[strip].Shift), strips[strip].Dy)));
                        piece.End = Math.Max(piece.End, own[strip].End + groups.Tail);
                    }

                    node.Pieces[strip] = piece;
                }
            }

            if (node.Box.CollapsedBorderSegments is { } segments) node.Box.CollapsedBorderSegments = CutLines(segments, own, axis, strips, node.Displaced);
        }

        private static List<CollapsedBorderSegment> CutLines(
            List<CollapsedBorderSegment> segments, Dictionary<int, (double Start, double End)> own, BlockAxis axis, List<Strip> strips, double displaced)
        {
            var result = new List<CollapsedBorderSegment>(segments.Count);

            foreach (var segment in segments)
            {
                var (start, end) = axis.Logical(segment.Rect.X, segment.Rect.Right);
                (start, end) = (start + displaced, end + displaced);
                var isAlongTheRows = !segment.IsHorizontal || end - start <= segment.Width + Epsilon;
                var middle = (start + end) / 2;

                foreach (var (strip, range) in own)
                {
                    var (from, to) = (start, end);

                    if (isAlongTheRows)
                    {
                        // The line between two rows closes the one strip and opens the other.
                        if (middle < range.Start - 0.5 || middle > range.End + 0.5) continue;
                    }
                    else
                    {
                        // A line across the rows ends in the corner it makes with the line that closes the strip.
                        (from, to) = (Math.Max(start, range.Start - segment.Width / 2), Math.Min(end, range.End + segment.Width / 2));
                        if (to - from <= segment.Width / 2 + Epsilon) continue;
                    }

                    var (left, right) = axis.Physical(from - strips[strip].Shift, to - strips[strip].Shift);
                    result.Add(segment with { Rect = new Rect(left, segment.Rect.Y + strips[strip].Dy, right - left, segment.Rect.Height) });
                }
            }

            return result;
        }

        /// <summary>The part of a captioned table's border and background that strip <paramref name="strip"/> shows.</summary>
        private static (double Start, double End)? BackdropIn(Node node, int strip)
        {
            if (node.Backdrop is not { } backdrop || !node.Pieces.TryGetValue(strip, out var piece)) return null;

            var isFirst = strip == node.Pieces.Keys.First();
            var isLast = strip == node.Pieces.Keys.Last();
            var start = isFirst ? backdrop.Start : piece.Start;
            var end = isLast ? backdrop.End : piece.End;
            return end > start ? (start, end) : null;
        }
    }
}
