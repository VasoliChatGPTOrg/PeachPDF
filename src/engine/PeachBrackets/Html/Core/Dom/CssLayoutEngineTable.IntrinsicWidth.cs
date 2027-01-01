using PeachBrackets.Css;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using PeachDrawing.Core;

namespace PeachBrackets.Html.Dom
{
    /// <summary>How wide a table is for a box that is sized to its content.</summary>
    internal sealed partial class CssLayoutEngineTable
    {
        /// <summary>
        /// The narrowest and the widest <paramref name="table"/> can be with its cells side by side, without its border, its padding and the spacing
        /// <see cref="GetTableSpacing"/> counts. A column is as wide as the widest of its cells (CSS 2.1 section 17.5.2.2), whichever rows they are in, so the table can be wider
        /// than each of its rows. A caption counts with its narrowest width only: its lines are broken to the width of the table (section 17.4).
        /// </summary>
        /// <returns>false when the table has no cells, or holds a box that is no part of a table.</returns>
        internal static bool TryMeasureIntrinsicWidth(Canvas g, CssBox table, out double min, out double max)
        {
            min = max = 0;
            if (table.WritingMode.Value.IsVertical()) return false;

            var (rows, columns, captions) = (new List<CssBox>(), new List<CssBox>(), new List<CssBox>());
            if (!CollectParts(table, rows, columns, captions)) return false;

            var (placements, count) = TableGrid.ComputeColumnPlacements(rows, columns.Count, GetRowSpan, GetColSpan, (row, _, span) => Math.Min(row + span, rows.Count) - 1);
            if (placements.Count == 0) return false;

            var isCollapsing = table.BorderCollapse.Value == BorderCollapseMode.Collapse;
            var spacing = isCollapsing ? 0 : table.ActualBorderSpacingHorizontal;
            // The lines at the two edges are part of the table's border whole and of its outer cells by half.
            var shared = isCollapsing ? (table.ActualBorderLeftWidth + table.ActualBorderRightWidth) / 2 : 0;
            var basis = table.CellPercentageBasis;
            table.CellPercentageBasis = 0;

            var needs = MeasureColumns(
                cell =>
                {
                    cell.GetMinMaxWidth(g, out var narrowest, out var widest);
                    return (narrowest, widest);
                },
                false, columns, placements, count, (_, span) => (span - 1) * spacing);

            table.CellPercentageBasis = basis;

            min = needs.Sum(static column => column.Min);
            max = WidestTable(needs, CountsPercentages(table));

            var border = table.ActualBoxSizeIncludedWidth + (count + 1) * spacing - shared;
            foreach (var caption in captions)
            {
                caption.GetMinMaxWidth(g, out var narrowest, out _);
                min = Math.Max(min, narrowest + caption.ActualMarginLeft + caption.ActualMarginRight - border);
            }

            max = Math.Max(max, min);

            var uncounted = (count + 1) * spacing - GetTableSpacing(table) - shared;
            min += uncounted;
            max += uncounted;
            return true;
        }

        /// <summary>
        /// Gives a table with collapsed borders that is not laid out yet, and its cells, the widths of the lines around them. The box it is in is sized
        /// before the table is laid out, and with the declared borders a line between two cells would count twice, or not at all for a cell without one.
        /// </summary>
        internal static void SettleCollapsedBordersBeforeMeasuring(CssBox table)
        {
            if (table.BorderCollapse.Value != BorderCollapseMode.Collapse || table.DerivedStyle.HasCollapsedUsedBorderWidths || table.WritingMode.Value.IsVertical()) return;

            var (rows, columns, captions) = (new List<CssBox>(), new List<CssBox>(), new List<CssBox>());
            if (!CollectParts(table, rows, columns, captions)) return;

            // A table with collapsed borders has no padding (CSS 2.1 section 17.6.2).
            table.PaddingLeft = table.PaddingTop = table.PaddingRight = table.PaddingBottom = "0";

            var (placements, count) = TableGrid.ComputeColumnPlacements(rows, columns.Count, GetRowSpan, GetColSpan, (row, _, span) => Math.Min(row + span, rows.Count) - 1);
            if (placements.Count == 0) return;

            var isRtl = table.Direction.Value == DirectionMode.Rtl;
            var grid = TableGrid.Build(rows, columns, placements, count);
            var model = CollapsedBorderModel.Resolve(
                grid, table, column => column < columns.Count && columns[column].Visibility.Value == Visibility.Collapse, leftToRight: true,
                Border.Top, Border.Bottom, isRtl ? Border.Right : Border.Left, isRtl ? Border.Left : Border.Right);

            Take(table, model.HorizontalLineWidth[0], model.HorizontalLineWidth[grid.RowCount], model.VerticalLineWidth[0], model.VerticalLineWidth[grid.ColumnCount]);

            foreach (var cell in placements.Keys)
            {
                if (!grid.TryGetSpan(cell, out var span)) continue;

                var lines = HalfLinesAround(span, grid, model);
                Take(cell, lines.BlockStart, lines.BlockEnd, lines.InlineStart, lines.InlineEnd);
            }

            void Take(CssBox box, double top, double bottom, double start, double end) =>
                box.DerivedStyle.SetCollapsedUsedBorderWidths(top, isRtl ? start : end, bottom, isRtl ? end : start);
        }

        /// <summary>
        /// Whether the percentages of the columns make the table wider than its content where its box is sized to it. They do not where the box around it measures it for a width of its own again, a table cell
        /// or a flex or grid item, as in browsers: a column of 10% in a nested table would make its cell ten times as wide.
        /// </summary>
        private static bool CountsPercentages(CssBox table)
        {
            for (var box = table.ParentBox; box is not null; box = box.ParentBox)
            {
                if (box.IsTableCell || box.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid) return false;
            }

            return true;
        }

        /// <summary>The rows of <paramref name="box"/>, a table or a group of rows, its columns and its captions; false when it holds something else.</summary>
        private static bool CollectParts(CssBox box, List<CssBox> rows, List<CssBox> columns, List<CssBox> captions)
        {
            foreach (var child in box.Boxes)
            {
                // The header that is repeated is out of the tree while a proxy stands for it on each page.
                var part = child is CssProxyBox proxy ? proxy.SourceBox : child;
                if (part != child && part.Boxes.Count > 0 && rows.Contains(part.Boxes[0])) continue;

                switch (part.DerivedStyle.ActualDisplay)
                {
                    case Keywords.None:
                        break;
                    case Keywords.TableRow:
                        rows.Add(part);
                        break;
                    case Keywords.TableRowGroup or Keywords.TableHeaderGroup or Keywords.TableFooterGroup:
                        if (!CollectParts(part, rows, columns, captions)) return false;
                        break;
                    case Keywords.TableColumnGroup when part.Boxes.Count > 0:
                        if (!CollectParts(part, rows, columns, captions)) return false;
                        break;
                    case Keywords.TableColumn or Keywords.TableColumnGroup:
                        for (var i = GetSpan(part); i > 0; i--) columns.Add(part);
                        break;
                    case Keywords.TableCaption:
                        captions.Add(part);
                        break;
                    default:
                        // What an earlier layout of a table with a caption draws its frame with is no part of it either.
                        if (part.IsAbsolutelyPositioned || part.IsTableGridDecorationBox) break;
                        return false;
                }
            }

            return true;
        }
    }
}
