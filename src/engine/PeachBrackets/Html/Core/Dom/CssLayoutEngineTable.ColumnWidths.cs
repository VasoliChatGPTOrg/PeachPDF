using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The widths of the columns of a table with <c>table-layout: auto</c> (CSS 2.1 section 17.5.2.2, css-tables-3 section 4).</summary>
    internal sealed partial class CssLayoutEngineTable
    {
        /// <summary>What the cells of a column and its <c>col</c> ask of its width.</summary>
        /// <param name="Min">what its content cannot go below</param>
        /// <param name="Max">what it is with no line broken, or the length it states</param>
        /// <param name="Percent">the part of the table it states, in percent, or 0</param>
        /// <param name="IsFixed">whether it states a length</param>
        private readonly record struct ColumnNeeds(double Min, double Max, double Percent, bool IsFixed)
        {
            internal ColumnNeeds With(ColumnNeeds other) => new(
                Math.Max(Min, other.Min),
                (IsFixed, other.IsFixed) switch
                {
                    (true, false) => Math.Max(Max, other.Min),
                    (false, true) => Math.Max(Min, other.Max),
                    _ => Math.Max(Max, other.Max)
                },
                Math.Max(Percent, other.Percent),
                IsFixed || other.IsFixed);

            /// <summary>The width of the column where the table is <paramref name="room"/> wide and its content takes no part.</summary>
            internal double ShareOf(double room) => Math.Max(Min, Percent / 100 * room);
        }

        /// <summary>Sets the widths of the columns for the room the table has.</summary>
        private void DistributeColumnWidths()
        {
            var room = GetAvailableCellWidth();
            var needs = MeasureColumns(CellContentInlineSize, _isVertical, _columns, _columnPlacements!.Where(cell => !CellOccupiesOnlyCollapsedColumns(cell.Value.Column, cell.Value.ColSpan)), _columnCount, GetInteriorSpacing, IsColumnCollapsed);

            if (!_widthSpecified)
            {
                var widest = WidestTable(needs, withPercentages: true);

                // A box that was made as wide as this table may be narrower by a rounding error.
                if (widest <= room + DomUtils.FloatFitTolerance || HasNoDefiniteExtentToShrinkToward) room = widest;
            }

            var maxWidth = GetMaxTableWidth();
            if (maxWidth < 90999) room = Math.Min(room, CellSpaceFor(maxWidth));

            room = Math.Max(room, CellSpaceFor(LeastTableWidth()));
            _columnWidths = Distribute(needs, room, growsFixed: true);

            if (_columns.Exists(static column => column.Visibility.Value == Visibility.Collapse)) GiveUpCollapsedColumns(needs, room);
        }

        /// <summary>
        /// Leaves the room of the collapsed columns to the others until none of their lines breaks. The table is not wider for it than it is without them (CSS 2.1 section 17.6.1).
        /// </summary>
        private void GiveUpCollapsedColumns(ColumnNeeds[] needs, double room)
        {
            var visible = Enumerable.Range(0, needs.Length).Where(column => !IsColumnCollapsed(column)).ToArray();
            var visibleNeeds = Array.ConvertAll(visible, column => needs[column]);

            room += SumHorizontalSpacing() - SumHorizontalSpacingExcludingCollapsedColumns();
            room = Math.Min(room, Math.Max(visible.Sum(column => _columnWidths![column]), WidestTable(visibleNeeds, withPercentages: false)));

            var widths = Distribute(visibleNeeds, room, growsFixed: true);
            for (var i = 0; i < visible.Length; i++) _columnWidths![visible[i]] = widths[i];
        }

        /// <summary>Measures what every column needs: its <c>col</c>, the cells in it, and then the cells over several columns, the narrow spans first.</summary>
        /// <param name="measure">gives the least and the greatest width of the content of a cell with its padding and border</param>
        /// <param name="isVertical">whether the columns run across vertical text, so that heights are what they state</param>
        /// <param name="columns">the <c>col</c> boxes</param>
        /// <param name="cells">the cells and their places</param>
        /// <param name="count">how many columns there are</param>
        /// <param name="spacing">the spacing inside a cell that starts in a column and spans a number of them</param>
        /// <param name="isCollapsed">whether a column is collapsed, so that a cell over it and others needs nothing of it</param>
        private static ColumnNeeds[] MeasureColumns(
            Func<CssBox, (double Min, double Max)> measure, bool isVertical, List<CssBox> columns, IEnumerable<KeyValuePair<CssBox, CellPlacement>> cells, int count, Func<int, int, double> spacing,
            Func<int, bool>? isCollapsed = null)
        {
            var needs = new ColumnNeeds[count];
            for (var i = 0; i < Math.Min(count, columns.Count); i++) needs[i] = Stated(columns[i], isVertical, 0);

            foreach (var (cell, placement) in cells.OrderBy(static cell => cell.Value.ColSpan))
            {
                if (placement.Column >= count) continue;

                var span = Math.Min(placement.ColSpan, count - placement.Column);
                var own = MeasureCell(measure(cell), isVertical, cell);

                if (span == 1)
                {
                    needs[placement.Column] = needs[placement.Column].With(own);
                    continue;
                }

                var spanned = Enumerable.Range(placement.Column, span).Where(column => isCollapsed?.Invoke(column) is not true).ToArray();
                var widened = SpreadOver(Array.ConvertAll(spanned, column => needs[column]), own, spacing(placement.Column, span));
                for (var i = 0; i < spanned.Length; i++) needs[spanned[i]] = widened[i];
            }

            // Columns that state more than the table together get what is left, from the first one on.
            var percent = 0d;
            for (var i = 0; i < count; i++)
            {
                needs[i] = needs[i] with { Percent = Math.Min(needs[i].Percent, 100 - percent) };
                percent += needs[i].Percent;
            }

            return needs;
        }

        private static ColumnNeeds MeasureCell((double Min, double Max) content, bool isVertical, CssBox cell)
        {
            var (min, max) = content;
            if (!isVertical) min = QuirksNowrapMinimumWidth(cell, min);

            var around = isVertical ? cell.ActualBoxSizeIncludedHeight : cell.ActualBoxSizeIncludedWidth;
            var (least, greatest) = LimitsOf(cell, isVertical, around);
            var stated = StatedWithinPercentage(cell, isVertical, around);

            min = Math.Max(min, least);
            max = Math.Max(min, Math.Min(greatest, stated.IsFixed ? stated.Max : max));

            return stated with { Min = min, Max = max };
        }

        /// <summary>The least and the greatest width a cell states as lengths, with <paramref name="around"/>. A percentage is none there, as in browsers.</summary>
        private static (double Least, double Greatest) LimitsOf(CssBox cell, bool isVertical, double around)
        {
            return (Length(isVertical ? cell.MinHeight : cell.MinWidth) ?? 0, Length(isVertical ? cell.MaxHeight : cell.MaxWidth) ?? double.PositiveInfinity);

            double? Length(string value) =>
                value != "0" && CssValueParser.IsValidLength(value) && !CssValueParser.DependsOnPercentage(value) ? CssValueParser.ParseLength(value, 0, cell) + around : null;
        }

        /// <summary>What a cell states, of which a part of the table is no more than the part its <c>max-width</c> states (css-tables-3 section 4.2.2).</summary>
        private static ColumnNeeds StatedWithinPercentage(CssBox cell, bool isVertical, double around)
        {
            var stated = Stated(cell, isVertical, around);

            return stated.Percent > 0 && Percentage(isVertical ? cell.MaxHeight : cell.MaxWidth) is { } most ? stated with { Percent = Math.Min(stated.Percent, most) } : stated;
        }

        /// <summary>The width a <c>col</c> or a cell states: a length, to which <paramref name="around"/> is added, or a percentage, which is the whole width of the column.</summary>
        private static ColumnNeeds Stated(CssBox box, bool isVertical, double around)
        {
            var size = isVertical ? box.Height : box.Width;
            if (!CssValueParser.IsValidLength(size)) return default;

            if (CssValueParser.DependsOnPercentage(size)) return Percentage(size) is { } percentage ? new(0, 0, percentage, false) : default;

            return CssValueParser.ParseLength(size, 0, box) is > 0 and var length ? new(0, length + around, 0, true) : default;
        }

        /// <summary>The percentage a value is, when it is no more than that and not 0.</summary>
        private static double? Percentage(string value) =>
            CssValueParser.DependsOnPercentage(value) && new CssLength(value) is { IsPercentage: true, Number: > 0 } percentage ? percentage.Number * 100 : null;

        /// <summary>Widens the columns a cell spans to what it needs beyond them (css-tables-3 section 4.2.4).</summary>
        private static ColumnNeeds[] SpreadOver(ColumnNeeds[] columns, ColumnNeeds cell, double spacing)
        {
            var (percent, others, widest) = (0d, 0, 0d);
            foreach (var column in columns)
            {
                percent += column.Percent;
                if (column.Percent > 0) continue;

                others++;
                widest += column.Max;
            }

            if (cell.Percent > percent && others > 0)
            {
                columns = Array.ConvertAll(columns, column => column.Percent > 0 ? column : column with
                {
                    Percent = (cell.Percent - percent) * (widest > 0 ? column.Max / widest : 1d / others)
                });
            }

            var narrow = Distribute(columns, cell.Min - spacing, growsFixed: false);
            var wide = Distribute(columns, Math.Max(cell.Max, cell.Min) - spacing, growsFixed: cell.IsFixed);
            for (var i = 0; i < columns.Length; i++)
            {
                var min = Math.Max(columns[i].Min, narrow[i]);
                columns[i] = columns[i] with { Min = min, Max = Math.Max(min, Math.Max(columns[i].Max, wide[i])) };
            }

            return columns;
        }

        /// <summary>
        /// The <i>fixed</i> layout of a table (<see href="https://www.w3.org/TR/CSS21/tables.html#fixed-table-layout">CSS 2.1 section 17.5.2.1</see>), which asks no cell for its content: a
        /// column has the width its <c>col</c> states, else the one its cell in the first row states, and the others share what is left. Only for a table
        /// with a width of its own.
        /// </summary>
        /// <remarks>
        /// Where the stated widths and the table's differ: percentages give way until the table has room for them beside the lengths, lengths alone make the table wider,
        /// and what is left of a wider table goes to the lengths, or to the percentages where there are none, in proportion.
        /// </remarks>
        private void CalculateFixedColumnWidths()
        {
            var room = CellSpaceFor(GetAvailableTableWidth());

            var maxWidth = GetMaxTableWidth();
            if (maxWidth < 90999) room = Math.Min(room, CellSpaceFor(maxWidth));

            var columns = new FixedColumn?[_columnCount];
            for (var i = 0; i < Math.Min(_columnCount, _columns.Count); i++) columns[i] = Width(Stated(_columns[i], _isVertical, 0), 0);

            // The header rows come first, so this is the first row that is drawn.
            foreach (var cell in _allRows.Count > 0 ? _allRows[0].Boxes : [])
            {
                if (cell.DerivedStyle.ActualDisplay != Keywords.TableCell) continue;

                var around = _isVertical ? cell.ActualBoxSizeIncludedHeight : cell.ActualBoxSizeIncludedWidth;
                var stated = StatedWithinPercentage(cell, _isVertical, around);
                if (stated.IsFixed) stated = stated with { Max = Math.Min(LimitsOf(cell, _isVertical, around).Greatest, stated.Max) };

                // A percentage is of the content of a cell, and its padding and border come to it. Browsers leave them out for a cell over several columns.
                var span = ColSpanOf(cell);
                if (Width(stated, span == 1 ? around : 0) is not { } width) continue;

                var first = GetCellRealColumnIndex(cell);
                for (var i = first; i < Math.Min(first + span, _columnCount); i++) columns[i] ??= width with { Width = width.Width / span };
            }

            var (percentages, lengths, others) = (0d, 0d, 0);
            foreach (var column in columns)
            {
                if (column is not { } stated) others++;
                else if (stated.IsPercentage) percentages += stated.Width;
                else lengths += stated.Width;
            }

            var percentageScale = percentages > 0 ? Math.Min(1, Math.Max(0, room - lengths) / percentages) : 1;
            var left = Math.Max(0, room - lengths - percentages * percentageScale);
            var lengthScale = 1d;

            if (others == 0 && lengths > 0) lengthScale += left / lengths;
            else if (others == 0 && percentages > 0) percentageScale += left / percentages;

            _columnWidths = Array.ConvertAll(columns, column => column is { } stated ? stated.Width * (stated.IsPercentage ? percentageScale : lengthScale) : left / others);

            FixedColumn? Width(ColumnNeeds stated, double around) =>
                stated.Percent > 0 ? new(stated.Percent / 100 * room + around, true) : stated.IsFixed ? new(stated.Max, false) : null;
        }

        /// <summary>The width a column of a table with fixed layout states.</summary>
        private readonly record struct FixedColumn(double Width, bool IsPercentage);

        /// <summary>
        /// Divides <paramref name="room"/> among columns (css-tables-3 section 4.4.3). They all begin with their least width. The columns with a percentage grow to it first, then those with a length, then the
        /// others until none of their lines breaks. What is left goes to the others by their width, or where there are none to the ones with a length, or to the ones with a percentage.
        /// </summary>
        private static double[] Distribute(ReadOnlySpan<ColumnNeeds> columns, double room, bool growsFixed)
        {
            var widths = new double[columns.Length];
            var left = room;
            for (var i = 0; i < widths.Length; i++) left -= widths[i] = columns[i].Min;

            for (var step = 0; step < 3 && left > 0; step++)
            {
                var wanted = 0d;
                for (var i = 0; i < widths.Length; i++) wanted += Wants(columns[i], step);
                if (wanted <= 0) continue;

                var part = Math.Min(1, left / wanted);
                for (var i = 0; i < widths.Length; i++) widths[i] += part * Wants(columns[i], step);
                left -= part * wanted;
            }

            if (left <= 0.001) return widths;

            // The first group with a width takes part. The empty columns of the last one share equally where no other of it has a width.
            for (var step = 2; step >= 0; step--)
            {
                if (step == 1 && !growsFixed) continue;

                var (total, count) = (0d, 0);
                foreach (var column in columns)
                {
                    if (Group(column) != step) continue;

                    total += Weight(column);
                    count++;
                }

                if (count == 0 || step < 2 && total <= 0) continue;

                for (var i = 0; i < widths.Length; i++)
                {
                    if (Group(columns[i]) == step) widths[i] += total > 0 ? left * (Weight(columns[i]) / total) : left / count;
                }

                return widths;
            }

            for (var i = 0; i < widths.Length; i++) widths[i] += left / widths.Length;
            return widths;

            double Wants(ColumnNeeds column, int step) => Group(column) != step ? 0 : Math.Max(0, (step == 0 ? column.ShareOf(room) : column.Max) - column.Min);

            static double Weight(ColumnNeeds column) => column.Percent > 0 ? column.Percent : column.Max;

            static int Group(ColumnNeeds column) => column.Percent > 0 ? 0 : column.IsFixed ? 1 : 2;
        }

        /// <summary>
        /// The width the columns have together when no line is broken. With percentages the table is so wide that each column that states one has room for its content in it, and so have the others in what
        /// the percentages leave.
        /// </summary>
        private static double WidestTable(ReadOnlySpan<ColumnNeeds> columns, bool withPercentages)
        {
            var (sum, widest, others, percent) = (0d, 0d, 0d, 0d);
            foreach (var column in columns)
            {
                sum += Math.Max(column.Min, column.Max);
                percent += column.Percent;
                if (column.Percent > 0) widest = Math.Max(widest, column.Max * 100 / column.Percent);
                else others += column.Max;
            }

            if (!withPercentages || percent <= 0) return sum;

            if (others > 0) widest = Math.Max(widest, percent < 99.99 ? others * 100 / (100 - percent) : Unbounded);
            return Math.Max(sum, Math.Min(widest, Unbounded));
        }

        /// <summary>Wider than any page: what a table asks for whose columns state all of its width beside one that has content.</summary>
        private const double Unbounded = 1e6;
    }
}
