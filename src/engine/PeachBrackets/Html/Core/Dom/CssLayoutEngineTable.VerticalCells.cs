using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PeachDrawing.Core;

namespace PeachBrackets.Html.Dom
{
    /// <summary>How long the cells of a table in vertical text are along their lines, which run down the page as its columns do.</summary>
    internal sealed partial class CssLayoutEngineTable
    {
        /// <summary>Longer than any line, so that a cell laid out against it breaks its lines nowhere.</summary>
        private const double UnboundedLineRoom = 1e6;

        private Dictionary<CssBox, (double Min, double Max)>? _verticalCellSizes;

        /// <summary>
        /// The border-box extent along the lines the vertical box around this table gives it: what it fills when it states a height, and what it may not outgrow when it does not.
        /// It is stated without the borders and padding the table had then, which are other ones once its borders are collapsed.
        /// </summary>
        private readonly double? _verticalRoom;

        private static double? VerticalRoomOf(CssBox table) => (table.StripInlineExtent ?? table.VerticalInlineRoom) is { } content
            ? content + table.ActualPaddingTop + table.ActualPaddingBottom + table.ActualBorderTopWidth + table.ActualBorderBottomWidth
            : null;

        /// <summary>
        /// Measures every cell of a vertical table by laying it out twice, against no room (its longest unbreakable piece) and against unlimited room (its longest line):
        /// the minimum and maximum content widths of <see href="https://www.w3.org/TR/CSS21/tables.html#auto-table-layout">CSS 2.1 section 17.5.2.2</see> along the other axis.
        /// </summary>
        private async ValueTask MeasureVerticalCells(Canvas g)
        {
            _verticalCellSizes = [];

            foreach (var row in _allRows)
            {
                foreach (var cell in row.Boxes)
                {
                    if (cell is CssSpacingBox || !cell.WritingMode.Value.IsVertical()) continue;

                    var min = await MeasureVerticalCell(g, cell, 0);
                    _verticalCellSizes[cell] = (min, Math.Max(min, await MeasureVerticalCell(g, cell, UnboundedLineRoom)));
                }
            }
        }

        private async ValueTask<double> MeasureVerticalCell(Canvas g, CssBox cell, double room)
        {
            StateVerticalCellRoom(cell, room, isExtent: false);
            cell.Location = _tableBox.Location;
            cell.ActualBottom = cell.Location.Y;
            cell.PositionAssignedByEngine = true;

            try
            {
                await cell.PerformLayout(g);
            }
            finally
            {
                cell.PositionAssignedByEngine = false;
            }

            return cell.ActualBottom - cell.Location.Y;
        }

        /// <summary>States how long the lines of a cell of a vertical table are: its column less its own edges, as an extent it fills or as the room it is measured against.</summary>
        private static void StateVerticalCellRoom(CssBox cell, double borderBoxExtent, bool isExtent)
        {
            var content = Math.Max(1, borderBoxExtent - cell.ActualPaddingTop - cell.ActualPaddingBottom - cell.ActualBorderTopWidth - cell.ActualBorderBottomWidth);
            cell.StripInlineExtent = isExtent ? content : null;
            cell.VerticalInlineRoom = isExtent ? null : content;
        }

        private (double Min, double Max) CellContentInlineSize(CssBox cell)
        {
            if (!_isVertical)
            {
                cell.GetMinMaxWidth(_graphics, out var min, out var max);
                return (min, max);
            }

            return _verticalCellSizes?.GetValueOrDefault(cell) ?? default;
        }
    }
}
