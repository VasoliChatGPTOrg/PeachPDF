using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The sizes a preferred <c>aspect-ratio</c> gives a box that is not a replaced element (css-sizing-4 section 4).</summary>
    internal static partial class CssLayoutEngine
    {
        /// <summary>A preferred aspect ratio, and whether it is that of the content box, whatever <c>box-sizing</c> says.</summary>
        internal readonly record struct PreferredRatio(double Value, bool IsOfTheContentBox)
        {
            /// <summary>The width that goes with <paramref name="height"/>, both as <c>box-sizing</c> counts them.</summary>
            internal double WidthOf(CssBox box, double height)
            {
                if (!IsOfTheContentBox || box.BoxSizing.Value is not BoxSizingMode.BorderBox) return height * Value;

                var (horizontal, vertical) = EdgesOf(box);
                return Math.Max(0, height - vertical) * Value + horizontal;
            }

            /// <summary>The height that goes with <paramref name="width"/>, both as <c>box-sizing</c> counts them.</summary>
            internal double HeightOf(CssBox box, double width)
            {
                if (!IsOfTheContentBox || box.BoxSizing.Value is not BoxSizingMode.BorderBox) return width / Value;

                var (horizontal, vertical) = EdgesOf(box);
                return Math.Max(0, width - horizontal) / Value + vertical;
            }
        }

        /// <summary>
        /// The ratio <c>aspect-ratio</c> states for <paramref name="box"/>, or null where it states none: <c>auto</c> alone, or a ratio with a zero term. Beside a ratio,
        /// <c>auto</c> makes it that of the content box for a box that is not replaced (css-sizing-4 section 4.1).
        /// </summary>
        internal static PreferredRatio? PreferredRatioOf(CssBox box)
        {
            if (string.IsNullOrEmpty(box.AspectRatio) || box.AspectRatio == Keywords.Auto) return null;

            using var pooledTokens = CssValueParser.GetCssTokensPooled(box.AspectRatio);
            List<Token> tokens = pooledTokens;
            return AspectRatioGrammar.TryParse(tokens, out var ratio, out var hasAuto) && ratio is > 0 ? new PreferredRatio(ratio.Value, hasAuto) : null;
        }

        /// <summary>
        /// The border-box height the preferred ratio of <paramref name="box"/> makes of its used width; the caller asks only where the height is not stated.
        /// </summary>
        internal static bool TryGetAspectRatioHeight(CssBox box, out double height)
        {
            height = 0;
            if (box.Size.Width <= 0 || PreferredRatioOf(box) is not { } ratio) return false;

            height = ratio.HeightOf(box, box.Size.Width) + box.ActualBoxSizeIncludedHeight;
            return true;
        }

        /// <summary>
        /// The width the preferred ratio of <paramref name="box"/> makes of its definite height, where its own width is <c>auto</c>: as <c>box-sizing</c> counts it, so
        /// <see cref="CssBox.ActualBoxSizeIncludedWidth"/> more is the border box. The height is the one left by <c>min-height</c> and <c>max-height</c>.
        /// </summary>
        internal static bool TryGetAspectRatioWidth(CssBox box, out double width)
        {
            width = 0;
            if (box.Width != Keywords.Auto && !string.IsNullOrEmpty(box.Width)) return false;
            if (PreferredRatioOf(box) is not { } ratio || !HasDefiniteHeight(box)) return false;

            return TryGetWidthOfTheRatio(box, ratio, CssValueParser.ParseLength(box.Height, ContentHeightOf(PercentageBase(box)), box), out width);
        }

        private static bool TryGetWidthOfTheRatio(CssBox box, PreferredRatio ratio, double height, out double width)
        {
            width = 0;
            if (LimitOfTheHeight(box, box.MaxHeight) is { } highest) height = Math.Min(height, highest);
            if (LimitOfTheHeight(box, box.MinHeight) is { } lowest) height = Math.Max(height, lowest);
            if (height <= 0) return false;

            width = ratio.WidthOf(box, height);
            return true;
        }

        /// <summary>
        /// The used width of a box in a vertical writing mode whose <c>width</c> is <c>auto</c> but whose <c>height</c> is
        /// definite and which has a preferred <c>aspect-ratio</c>: its width is its <i>block size</i>, which the ratio
        /// derives from the definite inline size (CSS Box Sizing 4 section 5.1; css-writing-modes-4 section 3 maps
        /// width and height onto the box's block and inline sizes).
        /// </summary>
        /// <remarks>
        /// Clamped by <c>min-width</c> and <c>max-width</c> (css-sizing-3 section 5.1, max first so min wins), in the same
        /// box-sizing terms as <see cref="TryGetAspectRatioWidth"/>'s result: the value the caller adds
        /// <see cref="CssBox.ActualBoxSizeIncludedWidth"/> to.
        /// </remarks>
        /// <param name="box">the box</param>
        /// <param name="width">the width, in the terms <see cref="TryGetAspectRatioWidth"/> uses</param>
        /// <returns>whether the ratio fixes the width</returns>
        internal static bool TryGetVerticalAspectRatioWidth(CssBox box, out double width)
        {
            width = 0;

            if (!box.WritingMode.Value.IsVertical() || !TryGetAspectRatioWidth(box, out width)) return false;

            var basis = PercentageBase(box).AvailableWidth;

            if (CssValueParser.IsValidLength(box.MaxWidth))
                width = Math.Min(width, CssValueParser.ParseLength(box.MaxWidth, basis, box));

            if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
                width = Math.Max(width, CssValueParser.ParseLength(box.MinWidth, basis, box));

            return true;
        }

        /// <summary>
        /// Whether the <c>auto</c> width of <paramref name="box"/> is its ratio's to give. Not that of a replaced element, which is measured with its picture, of a table or its parts, of a
        /// box of vertical text, whose width is what its lines need, nor of an item that a column of a flex container stretches to its own width.
        /// </summary>
        private static bool TakesItsWidthFromItsHeight(CssBox box)
        {
            if (string.IsNullOrEmpty(box.AspectRatio) || box.AspectRatio == Keywords.Auto) return false;
            if (box.IsImage || box.IsLaidOutAsItsOwnWord || box.WritingMode.Value.IsVertical()) return false;
            if (box.DerivedStyle.ActualDisplay is Keywords.Inline or Keywords.Table or Keywords.InlineTable or Keywords.TableCell or Keywords.TableCaption
                or Keywords.TableRow or Keywords.TableRowGroup or Keywords.TableHeaderGroup or Keywords.TableFooterGroup)
                return false;

            return box.Position.Value is PositionMode.Absolute or PositionMode.Fixed || !IsStretchedAcrossAFlexColumn(box);
        }

        private static bool IsStretchedAcrossAFlexColumn(CssBox box)
        {
            if (box.ParentBox is not { } parent || parent.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex)) return false;
            if (parent.FlexDirection.Value is not (Css.FlexDirection.Column or Css.FlexDirection.ColumnReverse)) return false;

            var align = box.AlignSelf.Value == AlignItem.Auto ? parent.AlignItems.Value : box.AlignSelf.Value;
            return align is AlignItem.Stretch or AlignItem.Normal && !box.MarginLeft.Value.IsKeyword && !box.MarginRight.Value.IsKeyword;
        }

        /// <summary>
        /// The width that the definite height of <paramref name="box"/> gives it through its preferred ratio, as <c>box-sizing</c> counts it, or null where it gives none. It is
        /// no narrower than the longest word unless the box scrolls or states a <c>min-width</c> of its own (css-sizing-4 section 4.3).
        /// </summary>
        internal static async ValueTask<double?> WidthFromHeightAsync(Canvas g, CssBox box)
        {
            if (!TryGetAspectRatioWidth(box, out var width)) return null;
            if (!box.MinWidth.Isi(Keywords.Auto) || MonolithicContent.IsScrollContainer(box)) return width;

            return Math.Max(width, await GetMinContentWidth(g, box) - box.ActualBoxSizeIncludedWidth);
        }

        /// <summary>
        /// Holds the <c>auto</c> width of <paramref name="box"/> between what its ratio makes of its <c>min-height</c> and <c>max-height</c> (css-sizing-4 section 4.4), both
        /// as <c>box-sizing</c> counts them; the width as it is where the box has no ratio.
        /// </summary>
        internal static double WithinTheHeightLimits(CssBox box, double width)
        {
            if (PreferredRatioOf(box) is not { } ratio) return width;

            if (LimitOfTheHeight(box, box.MaxHeight) is { } highest) width = Math.Min(width, ratio.WidthOf(box, highest));
            if (LimitOfTheHeight(box, box.MinHeight) is { } lowest) width = Math.Max(width, ratio.WidthOf(box, lowest));
            return width;
        }

        /// <summary>
        /// The height, as <c>box-sizing</c> counts it, that the only line of a row of a flex container with a definite height stretches <paramref name="box"/> to: it counts as
        /// definite (css-flexbox-1 section 9.8), so a ratio makes a width of it. Null where the item is not stretched, or to a height nobody knows yet.
        /// </summary>
        private static double? StretchedHeightInARow(CssBox box)
        {
            if (box.ParentBox is not { } row || row.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex)) return null;
            if (row.FlexDirection.Value is not (Css.FlexDirection.Row or Css.FlexDirection.RowReverse) || row.FlexWrap.Value is not Css.FlexWrap.NoWrap) return null;
            if (row.WritingMode.Value.IsVertical() || box.IsOutOfFlow || CssValueParser.IsValidLength(box.Height)) return null;
            if (box.MarginTop.Value.IsKeyword || box.MarginBottom.Value.IsKeyword) return null;

            var align = box.AlignSelf.Value == AlignItem.Auto ? row.AlignItems.Value : box.AlignSelf.Value;
            if (align is not (AlignItem.Stretch or AlignItem.Normal) || DefiniteContentHeightOf(row) is not { } height) return null;

            return Math.Max(0, height - box.ActualMarginTop - box.ActualMarginBottom - box.ActualBoxSizeIncludedHeight);
        }

        /// <summary>
        /// The widths, as border boxes, that <paramref name="box"/> gives to a box sized to its content where its width is <c>auto</c> and it has a ratio: what its height
        /// makes through the ratio, or its content within what the limits of its height make (css-sizing-4 section 4.2).
        /// </summary>
        internal static void ContributeThroughTheRatio(CssBox box, ref double min, ref double max)
        {
            if (!TakesItsWidthFromItsHeight(box)) return;

            var included = box.ActualBoxSizeIncludedWidth;
            if (TryGetAspectRatioWidth(box, out var width)
                || StretchedHeightInARow(box) is { } height && TryGetWidthOfTheRatio(box, PreferredRatioOf(box)!.Value, height, out width))
            {
                var narrowest = box.MinWidth.Isi(Keywords.Auto) && !MonolithicContent.IsScrollContainer(box) ? min : 0;
                min = max = Math.Max(width + included, narrowest);
                return;
            }

            min = WithinTheHeightLimits(box, min - included) + included;
            max = WithinTheHeightLimits(box, max - included) + included;
        }

        /// <summary>
        /// The width of the content of <paramref name="box"/>, whose text is vertical, when its content takes <paramref name="content"/> and its content box is
        /// <paramref name="lengthOfTheLines"/> along the lines: what its ratio makes of that length, and no less than the content unless the box scrolls or states a <c>min-width</c>.
        /// </summary>
        private static double WidthOfVerticalTextThroughTheRatio(CssBox box, double content, double lengthOfTheLines)
        {
            if (PreferredRatioOf(box) is not { } ratio) return content;

            var (across, along) = EdgesOf(box);
            var width = ratio.WidthOf(box, lengthOfTheLines + along - box.ActualBoxSizeIncludedHeight) + box.ActualBoxSizeIncludedWidth - across;
            return box.MinWidth.Isi(Keywords.Auto) && !MonolithicContent.IsScrollContainer(box) ? Math.Max(content, width) : width;
        }

        /// <summary>How long the content box of <paramref name="box"/>, whose text is vertical, is along its lines through its ratio, where it states a width and no height.</summary>
        internal static double? LengthOfTheLinesThroughTheRatio(CssBox box) =>
            PreferredRatioOf(box) is { } ratio && CssValueParser.IsValidLength(box.Width) ? LengthOfTheLinesFor(box, ratio, box.Size.Width) : null;

        /// <summary>The least and the most <paramref name="box"/>, whose text is vertical, is long along its lines through its ratio and its <c>min-width</c> and <c>max-width</c>.</summary>
        internal static (double Least, double Most)? LimitsOfTheLinesThroughTheRatio(CssBox box)
        {
            if (PreferredRatioOf(box) is not { } ratio) return null;

            return (Limit(box.MinWidth) ?? 0, Limit(box.MaxWidth) ?? double.PositiveInfinity);

            double? Limit(string stated) =>
                CssValueParser.IsValidLength(stated) && !CssValueParser.DependsOnPercentage(stated) ? LengthOfTheLinesFor(box, ratio, CssValueParser.ParseLength(stated, 0, box)) : null;
        }

        private static double LengthOfTheLinesFor(CssBox box, PreferredRatio ratio, double width) =>
            Math.Max(0, ratio.HeightOf(box, width) + box.ActualBoxSizeIncludedHeight - EdgesOf(box).Along);

        private static (double Across, double Along) EdgesOf(CssBox box) =>
            (box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth,
                box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderTopWidth + box.ActualBorderBottomWidth);

        /// <summary>Whether the ratio of <paramref name="box"/> makes its <c>auto</c> width of its height, or keeps it within the limits of that.</summary>
        private static bool HasAWidthOfItsHeight(CssBox box) =>
            box.Width == Keywords.Auto && TakesItsWidthFromItsHeight(box) && HasAHeightOrALimitOfIt(box);

        private static bool HasAHeightOrALimitOfIt(CssBox box) =>
            HasDefiniteHeight(box) || LimitOfTheHeight(box, box.MaxHeight) is not null || LimitOfTheHeight(box, box.MinHeight) is > 0;

        /// <summary>The length a <c>min-height</c> or <c>max-height</c> comes to, or null where it is none or a percentage of a height that is not known.</summary>
        private static double? LimitOfTheHeight(CssBox box, string limit)
        {
            if (!CssValueParser.IsValidLength(limit)) return null;
            if (!CssValueParser.DependsOnPercentage(limit)) return CssValueParser.ParseLength(limit, 0, box);

            return DefiniteContentHeightOf(PercentageBase(box)) is { } basis ? CssValueParser.ParseLength(limit, basis, box) : null;
        }

        /// <summary>
        /// Whether the height of <paramref name="box"/> is the one its ratio makes of its width, and its content is the least it is tall: <c>min-height: auto</c> of a box that does not
        /// scroll (css-sizing-4 section 4.3). Text that needs more room makes the box higher instead of running over what follows.
        /// </summary>
        private static bool HasAutomaticMinimumHeight(CssBox box) =>
            !string.IsNullOrEmpty(box.AspectRatio) && box.AspectRatio != Keywords.Auto
            && box.MinHeight.Isi(Keywords.Auto)
            && !box.IsImage && !box.IsLaidOutAsItsOwnWord
            && !MonolithicContent.IsScrollContainer(box)
            && !HasDefiniteHeight(box)
            && !(box.Position.Value is PositionMode.Absolute or PositionMode.Fixed && box.Top.Value.IsValue && box.Bottom.Value.IsValue)
            && PreferredRatioOf(box) is not null;
    }
}
