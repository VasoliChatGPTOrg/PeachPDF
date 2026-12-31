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

            var widths = new (double Min, double Max, double Stated)[count];
            var spacing = table.BorderCollapse.Value == BorderCollapseMode.Collapse ? 0 : table.ActualBorderSpacingHorizontal;
            for (var i = 0; i < columns.Count; i++) widths[i].Stated = StatedWidth(columns[i]);

            foreach (var (cell, (column, span, _)) in placements.OrderBy(static placement => placement.Value.ColSpan))
            {
                var (narrowest, widest) = MeasureCell(g, cell);
                var stated = columns.Count > 0 ? 0 : StatedWidth(cell);
                if (stated > 0) stated += cell.ActualBoxSizeIncludedWidth;

                if (span == 1)
                {
                    ref var width = ref widths[column];
                    width = (Math.Max(width.Min, narrowest), Math.Max(width.Max, widest), Math.Max(width.Stated, stated));
                    continue;
                }

                // The cells over several columns come after the others: they widen their columns by what these lack together.
                var spanned = widths.AsSpan(column, span);
                Spread(spanned, narrowest - (span - 1) * spacing, isWidest: false);
                Spread(spanned, Math.Max(narrowest, stated > 0 ? stated : widest) - (span - 1) * spacing, isWidest: true);
            }

            min = widths.Sum(static width => width.Min);
            max = widths.Sum(WidestOf);

            var border = table.ActualBoxSizeIncludedWidth + (count + 1) * spacing;
            foreach (var caption in captions)
            {
                caption.GetMinMaxWidth(g, out var narrowest, out _);
                min = Math.Max(min, narrowest + caption.ActualMarginLeft + caption.ActualMarginRight - border);
            }

            max = Math.Max(max, min);

            var uncounted = (count + 1) * spacing - GetTableSpacing(table);
            min += uncounted;
            max += uncounted;
            return true;
        }

        private static double WidestOf((double Min, double Max, double Stated) width) => Math.Max(width.Min, width.Stated > 0 ? width.Stated : width.Max);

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

        private static double StatedWidth(CssBox box) =>
            CssValueParser.IsValidLength(box.Width) && !CssValueParser.DependsOnPercentage(box.Width) ? CssValueParser.ParseLength(box.Width, 0, box) : 0;

        private static (double Min, double Max) MeasureCell(Canvas g, CssBox cell)
        {
            cell.GetMinMaxWidth(g, out var min, out var max);
            min = QuirksNowrapMinimumWidth(cell, min, 0);

            if (CssValueParser.IsValidLength(cell.MaxWidth) && !CssValueParser.DependsOnPercentage(cell.MaxWidth))
                max = Math.Min(max, CssValueParser.ParseLength(cell.MaxWidth, 0, cell));
            if (CssValueParser.IsValidLength(cell.MinWidth) && !CssValueParser.DependsOnPercentage(cell.MinWidth))
                min = Math.Max(min, CssValueParser.ParseLength(cell.MinWidth, 0, cell));

            return (min, Math.Max(min, max));
        }

        /// <summary>Widens <paramref name="widths"/> to <paramref name="required"/> together, each in proportion to what it is.</summary>
        private static void Spread(Span<(double Min, double Max, double Stated)> widths, double required, bool isWidest)
        {
            var total = 0d;
            foreach (var width in widths) total += isWidest ? WidestOf(width) : width.Min;
            if (required <= total) return;

            foreach (ref var width in widths)
            {
                var own = isWidest ? WidestOf(width) : width.Min;
                own = total > 0 ? own * required / total : required / widths.Length;
                if (!isWidest) width.Min = own;
                else if (width.Stated > 0) width.Stated = own;
                else width.Max = own;
            }
        }
    }
}
