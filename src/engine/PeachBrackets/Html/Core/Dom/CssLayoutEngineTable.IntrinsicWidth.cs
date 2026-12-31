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

            var spacing = table.BorderCollapse.Value == BorderCollapseMode.Collapse ? 0 : table.ActualBorderSpacingHorizontal;
            var needs = MeasureColumns(
                cell =>
                {
                    cell.GetMinMaxWidth(g, out var narrowest, out var widest);
                    return (narrowest, widest);
                },
                false, columns, placements, count, 0, (_, span) => (span - 1) * spacing);

            min = needs.Sum(static column => column.Min);
            max = WidestTable(needs, CountsPercentages(table));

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
