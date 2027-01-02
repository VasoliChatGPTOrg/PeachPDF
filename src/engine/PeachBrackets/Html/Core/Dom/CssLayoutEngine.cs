// "Therefore those skilled at the unorthodox
// are infinite as heaven and earth,
// inexhaustible as the great rivers.
// When they come to an end,
// they begin again,
// like the days and months;
// they die and are reborn,
// like the four seasons."
// 
// - Sun Tsu,
// "The Art of War"

#nullable enable

using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Paint;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// Helps on CSS Layout.
    /// </summary>
    internal static partial class CssLayoutEngine
    {
        /// <summary>
        /// Slack, in layout units, a word (or a whole <c>nowrap</c> run) may overshoot the line's limit by
        /// and still count as fitting. The same idiom as the existing <c>+ 0.01</c> fit tests in this file,
        /// and the same order of magnitude as Chrome's 1/64px <c>LayoutUnit</c> (not numerically identical:
        /// one layout unit is a point at a pixel scale of 1). A shrink-wrapped item is exactly its text's
        /// natural width, and the commit pass re-accumulates that line's <c>CurrentX</c> word by word at
        /// a shifted X, so the running sum can land one floating-point ULP past a limit the item was sized
        /// to exactly - which a strict compare would read as overflow and wrap the last word.
        /// </summary>
        private const double LineFitTolerance = 0.01;

        /// <summary>The default object size, 300x150 CSS px, of replaced content with no size of its own (an
        /// iframe, a video with no poster, an svg with no size in an axis).</summary>
        internal const double DefaultObjectWidth = 300, DefaultObjectHeight = 150;

        /// <summary>
        /// Measure image box size by the width\height set on the box and the actual rendered image size.<br/>
        /// If no image exists for the box error icon will be set.
        /// </summary>
        /// <param name="imageWord">the image word to measure</param>
        public static void MeasureImageSize(CssRectImage imageWord)
        {
            ArgumentNullException.ThrowIfNull(imageWord);
            if (imageWord.Image is { } image)
            {
                var (width, height) = ImageResolutionResolver.NaturalSize(imageWord.OwnerBox, image);
                MeasureIntrinsicSize(imageWord, width, height);
            }
            else
            {
                MeasureIntrinsicSize(imageWord, null, null);
            }
        }

        /// <summary>
        /// Measure a replaced-element word's box size by the width/height set on the box and a given
        /// intrinsic size (null components mean "unknown", e.g. an image that failed to load, or an
        /// SVG with no viewBox/width/height). Shared by <see cref="MeasureImageSize"/> (backed by an
        /// <see cref="Image"/>'s pixel size) and <c>CssBoxSvg</c>/<c>CssBoxImage</c>'s SVG-source
        /// sizing (backed by an <c>SvgDocument</c>'s viewBox/width/height). A size with no ratio
        /// (<paramref name="hasIntrinsicRatio"/> false - the 300x150px default of an iframe) leaves the other axis alone
        /// when only one is set.<br/>
        /// <paramref name="ratioOnly"/> is the aspect ratio of content that has one but no size (an svg with a <c>viewBox</c> and no <c>width</c> or
        /// <c>height</c>): with no width or height of the box's own set, it takes the width its containing block has available, as a block-level replaced
        /// element does (CSS 2.1 section 10.3.2), and its height follows the ratio; in a box that is sized to its content it has no width to contribute
        /// (as in Chromium and WebKit), see <see cref="RatioOnlyWidth"/>.
        /// </summary>
        public static void MeasureIntrinsicSize(CssRect word, double? intrinsicWidth, double? intrinsicHeight, bool hasIntrinsicRatio = true, double? ratioOnly = null)
        {
            ArgumentNullException.ThrowIfNull(word);
            ArgumentNullException.ThrowIfNull(word.OwnerBox);

            // What the element asks of a box that is sized to its content does not depend on that box: a percentage of the width that is being worked out is
            // no width, and no limit (css-sizing-3 section 5.2.1), and an element that can be that narrow gives way entirely (section 5.2.2).
            var owner = word.OwnerBox;
            owner.DropPercentagesOfAnUnknownBlockSize();
            var isCompressible = CssValueParser.DependsOnPercentage(owner.Width) || CssValueParser.DependsOnPercentage(owner.MaxWidth);
            if (isCompressible || CssValueParser.DependsOnPercentage(owner.MinWidth) || RefersToAHeightThatFollowsTheWidth(owner))
            {
                MeasureReplacedSize(word, intrinsicWidth, intrinsicHeight, hasIntrinsicRatio, ratioOnly, percentagesAreAutomatic: true);
                var least = !isCompressible ? word.Width : CssValueParser.IsValidLength(owner.MinWidth) && !CssValueParser.DependsOnPercentage(owner.MinWidth)
                    ? Math.Min(word.Width, CssValueParser.ParseLength(owner.MinWidth, 0, owner))
                    : 0;
                owner.ContributionOfAPercentageSizedElement = (least, word.Width);
            }
            else if (!CssValueParser.IsValidLength(owner.Width) && StretchedHeightInARow(owner) is { } stretched)
            {
                // The row of its flex container says how high it is, and that is how wide the container has to be for it.
                var ownHeight = owner.Height;
                owner.Height = CssLayoutEngineFlex.FormatLayoutUnits(stretched, owner);
                MeasureReplacedSize(word, intrinsicWidth, intrinsicHeight, hasIntrinsicRatio, ratioOnly, percentagesAreAutomatic: false);
                owner.Height = ownHeight;
                owner.ContributionOfAPercentageSizedElement = (word.Width, word.Width);
            }
            else
            {
                owner.ContributionOfAPercentageSizedElement = null;
            }

            MeasureReplacedSize(word, intrinsicWidth, intrinsicHeight, hasIntrinsicRatio, ratioOnly, percentagesAreAutomatic: false);
        }

        /// <summary>
        /// Whether a height of <paramref name="element"/> is a percentage of one that its container's ratio makes of the container's width: nothing to go by while that
        /// width is still sought in the element.
        /// </summary>
        private static bool RefersToAHeightThatFollowsTheWidth(CssBox element) =>
            (CssValueParser.DependsOnPercentage(element.Height) || CssValueParser.DependsOnPercentage(element.MaxHeight) || CssValueParser.DependsOnPercentage(element.MinHeight))
            && PositionedBoxOf(element) is null
            && ContainerOfAReplacedElement(element) is var container && PreferredRatioOf(container) is not null && !HasDefiniteHeight(container);

        private static void MeasureReplacedSize(CssRect word, double? intrinsicWidth, double? intrinsicHeight, bool hasIntrinsicRatio, double? ratioOnly,
            bool percentagesAreAutomatic)
        {

            // Every absolute-pixel value this method resolves must land in the box's own internal
            // layout coordinate space, which PixelsPerPoint (PdfGenerateConfig.PixelsPerInch / 72)
            // inflates relative to a true PDF point whenever PixelsPerInch != 72 - see
            // CssValueParser.PixelsPerPointOf's own doc comment (issue #814).
            var pixelsPerPoint = word.OwnerBox.HtmlContainer?.RenderContext?.LayoutUnitsPerPoint ?? 1.0;

            // Size containment (css-contain-2 §3.1): a replaced element has a natural width and height of 0 and no natural ratio, or its contain-intrinsic
            // size; the author's width, height and aspect-ratio still apply.
            var widthContained = word.OwnerBox.AppliesSizeContainmentInAxis(widthAxis: true);
            var heightContained = word.OwnerBox.AppliesSizeContainmentInAxis(widthAxis: false);

            if (widthContained || heightContained)
            {
                var pixelsToUnits = Length.PointsPerPx * pixelsPerPoint;
                if (widthContained) intrinsicWidth = (word.OwnerBox.ContainIntrinsicLength(widthAxis: true) ?? 0) / pixelsToUnits;
                if (heightContained) intrinsicHeight = (word.OwnerBox.ContainIntrinsicLength(widthAxis: false) ?? 0) / pixelsToUnits;
                hasIntrinsicRatio = false;
                ratioOnly = null;
            }

            // Intrinsic sizes arrive in CSS-pixel space (a raster's device pixels / an SVG's user
            // units, both 1px = 1/96in per spec), while word.Width/Height are layout units (points).
            // Convert once here; every px-unit branch below applies the same shared factor.
            intrinsicWidth *= Length.PointsPerPx * pixelsPerPoint;
            intrinsicHeight *= Length.PointsPerPx * pixelsPerPoint;

            double? WidthBasis() => percentagesAreAutomatic ? null : PercentageBasisWidth(word.OwnerBox);
            var width = percentagesAreAutomatic && new CssLength(word.OwnerBox.Width).IsPercentage
                ? new CssLength(Keywords.Auto)
                : SizeOfAReplacedElement(word.OwnerBox.Width, word.OwnerBox, WidthBasis, pixelsPerPoint);
            double? HeightBasis() => percentagesAreAutomatic && RefersToAHeightThatFollowsTheWidth(word.OwnerBox) ? null : PercentageBasisHeight(word.OwnerBox);
            var height = SizeOfAReplacedElement(word.OwnerBox.Height, word.OwnerBox, HeightBasis, pixelsPerPoint);

            var hasImageTagWidth = TryResolveLength(width, word.OwnerBox, pixelsPerPoint, out var widthUnits) || IsWrittenZero(width);
            var hasImageTagHeight = TryResolveLength(height, word.OwnerBox, pixelsPerPoint, out var heightUnits) || IsWrittenZero(height);
            var scaleImageHeight = false;
            var widthIsPercentage = false;

            // The word is the picture itself, and under `box-sizing: border-box` the sizes the author states are those of the border box around it
            // (css-sizing-3 section 3.3), so its borders and padding come off each of them.
            var isBorderBox = word.OwnerBox.BoxSizing.Value is BoxSizingMode.BorderBox;
            var edgesAcross = isBorderBox
                ? word.OwnerBox.ActualPaddingLeft + word.OwnerBox.ActualPaddingRight + word.OwnerBox.ActualBorderLeftWidth + word.OwnerBox.ActualBorderRightWidth
                : 0;
            var edgesDown = isBorderBox
                ? word.OwnerBox.ActualPaddingTop + word.OwnerBox.ActualPaddingBottom + word.OwnerBox.ActualBorderTopWidth + word.OwnerBox.ActualBorderBottomWidth
                : 0;
            widthUnits = Math.Max(0, widthUnits - edgesAcross);
            heightUnits = Math.Max(0, heightUnits - edgesDown);

            // A percentage height refers to the containing block's height, and only where that is definite (CSS 2.1 section 10.5; otherwise it computes to auto).
            // A flex item sized by its container is definite once the algorithm has run, so a photo set to `height: 100%` fills its figure.
            // The containing block of a positioned one always is: its height is settled by the time it counts (CssBox.RefitHeldReplacedElement).
            var heightBasis = height.IsPercentage || new CssLength(word.OwnerBox.MaxHeight).IsPercentage || new CssLength(word.OwnerBox.MinHeight).IsPercentage
                ? HeightBasis()
                : null;
            if (!hasImageTagHeight && height is { IsPercentage: true, Number: > 0 } && heightBasis is { } wholeHeight)
            {
                heightUnits = Math.Max(0, height.Number * wholeHeight - edgesDown);
                hasImageTagHeight = true;
            }

            // The element's natural (intrinsic) width/height ratio, if it has one, combined with any CSS
            // `aspect-ratio` into the effective ratio used to size the missing axis (CSS Box Sizing 4 §5): a
            // bare `<ratio>` overrides the natural ratio, `auto <ratio>` prefers the natural ratio and falls
            // back to the specified one, and `auto`/no `aspect-ratio` uses the natural ratio alone. Null when
            // there is neither a natural ratio nor a usable specified one (the pre-existing behavior).
            double? intrinsicRatio = hasIntrinsicRatio && intrinsicWidth is > 0 && intrinsicHeight is > 0
                ? intrinsicWidth.Value / intrinsicHeight.Value
                : ratioOnly is > 0 && intrinsicWidth is not > 0 && intrinsicHeight is not > 0 ? ratioOnly : null;
            var effectiveRatio = ResolveReplacedRatio(word.OwnerBox.AspectRatio, intrinsicRatio);

            if (hasImageTagWidth)
            {
                word.Width = widthUnits;
            }
            else if (width is { Number: > 0, IsPercentage: true })
            {
                word.Width = Math.Max(0, width.Number * PercentageBasisWidth(word.OwnerBox) - edgesAcross);
                scaleImageHeight = true;
                widthIsPercentage = true;
            }
            else if (intrinsicWidth is > 0)
            {
                word.Width = intrinsicWidth.Value;
            }
            else if (intrinsicRatio is > 0 && ratioOnly is > 0 && !hasImageTagHeight)
            {
                // A ratio and no size: the width the containing block has available, the height following from it below. To a box that is sized to its content it
                // gives the width of an object without a size where it states a percentage of that box: browsers have it fill 300px there.
                word.Width = percentagesAreAutomatic && CssValueParser.DependsOnPercentage(word.OwnerBox.Width)
                    ? DefaultObjectWidth * Length.PointsPerPx * pixelsPerPoint
                    : RatioOnlyWidth(word.OwnerBox);
                scaleImageHeight = true;
            }
            else
            {
                // 20 is the legacy broken-image placeholder size, in CSS pixels like the px branches.
                word.Width = widthContained ? 0 : hasImageTagHeight ? heightUnits / 1.14f : 20 * Length.PointsPerPx * pixelsPerPoint;
            }

            // The limits the width is kept to; -1 when there is none (or a percentage whose containing block has no width to speak of yet).
            double maxWidthVal = -1, minWidthVal = -1;
            var maxWidth = SizeOfAReplacedElement(word.OwnerBox.MaxWidth, word.OwnerBox, () => WidthBasis() is > 0 and var basis ? basis : null, pixelsPerPoint);
            if ((maxWidth.Number > 0 || IsWrittenZero(maxWidth)) && !(percentagesAreAutomatic && maxWidth.IsPercentage))
            {
                if (TryResolveLength(maxWidth, word.OwnerBox, pixelsPerPoint, out var maxWidthUnits) || IsWrittenZero(maxWidth))
                {
                    maxWidthVal = maxWidthUnits;
                }
                else if (maxWidth.IsPercentage && PercentageBasisWidth(word.OwnerBox) is > 0 and var maxBasis)
                {
                    // A percentage of a containing block that has no width yet is no limit at all (CSS Sizing 3: a percentage that cannot be resolved
                    // is treated as none for max-width) rather than a limit of nothing, which would crush the picture.
                    maxWidthVal = maxWidth.Number * maxBasis;
                }

                if (maxWidthVal > -1) maxWidthVal = Math.Max(0, maxWidthVal - edgesAcross);
                if (maxWidthVal > -1 && word.Width > maxWidthVal)
                {
                    word.Width = maxWidthVal;
                    scaleImageHeight = !hasImageTagHeight;
                }
            }

            var minWidth = SizeOfAReplacedElement(word.OwnerBox.MinWidth, word.OwnerBox, WidthBasis, pixelsPerPoint);
            if (minWidth.Number > 0 && !(percentagesAreAutomatic && minWidth.IsPercentage))
            {
                if (TryResolveLength(minWidth, word.OwnerBox, pixelsPerPoint, out var minWidthUnits))
                {
                    minWidthVal = minWidthUnits;
                }
                else if (minWidth.IsPercentage)
                {
                    minWidthVal = minWidth.Number * PercentageBasisWidth(word.OwnerBox);
                }

                if (minWidthVal > -1) minWidthVal = Math.Max(0, minWidthVal - edgesAcross);
                if (minWidthVal > -1 && word.Width < minWidthVal)
                {
                    word.Width = minWidthVal;
                    scaleImageHeight = !hasImageTagHeight;
                }
            }

            if (hasImageTagHeight)
            {
                word.Height = heightUnits;
            }
            else if (intrinsicHeight is > 0)
            {
                word.Height = intrinsicHeight.Value;
            }
            else
            {
                // 22.8 is the legacy placeholder height, in CSS pixels like the px branches.
                word.Height = heightContained ? 0 : word.Width > 0 ? word.Width * 1.14f : 22.8f * Length.PointsPerPx * pixelsPerPoint;
            }

            if (effectiveRatio is > 0)
            {
                // If only the width was set (or width was resolved from a percentage / clamped), ratio the
                // height from it via the effective width/height ratio.
                if (!hasImageTagHeight && (hasImageTagWidth || scaleImageHeight))
                {
                    word.Height = word.Width / effectiveRatio.Value;
                }
                // If only the height was set, ratio the width from it.
                else if (hasImageTagHeight && !hasImageTagWidth && !widthIsPercentage)
                {
                    word.Width = word.Height * effectiveRatio.Value;
                }
            }

            // Apply max-height / min-height constraints, rescaling an automatic width by the image's aspect
            // ratio (mirroring the max-width/min-width handling above). A width the author states is used as
            // it is, and the picture is as wide as that however low the limit makes it (CSS 2.1 section 10.4).
            var widthIsStated = hasImageTagWidth || widthIsPercentage;
            var maxHeight = SizeOfAReplacedElement(word.OwnerBox.MaxHeight, word.OwnerBox, HeightBasis, pixelsPerPoint);
            if (maxHeight.Number > 0 || IsWrittenZero(maxHeight))
            {
                double maxHeightVal = -1;
                if (TryResolveLength(maxHeight, word.OwnerBox, pixelsPerPoint, out var maxHeightUnits) || IsWrittenZero(maxHeight))
                {
                    maxHeightVal = maxHeightUnits;
                }
                else if (maxHeight.IsPercentage && heightBasis is { } maxHeightBasis)
                {
                    maxHeightVal = maxHeight.Number * maxHeightBasis;
                }

                if (maxHeightVal > -1) maxHeightVal = Math.Max(0, maxHeightVal - edgesDown);
                if (maxHeightVal > -1 && word.Height > maxHeightVal)
                {
                    if (effectiveRatio is > 0 && word.Height > 0 && !widthIsStated)
                    {
                        word.Width *= maxHeightVal / word.Height;
                    }
                    word.Height = maxHeightVal;
                }
            }

            var minHeight = SizeOfAReplacedElement(word.OwnerBox.MinHeight, word.OwnerBox, HeightBasis, pixelsPerPoint);
            if (minHeight.Number > 0)
            {
                double minHeightVal = -1;
                if (TryResolveLength(minHeight, word.OwnerBox, pixelsPerPoint, out var minHeightUnits))
                {
                    minHeightVal = minHeightUnits;
                }
                else if (minHeight.IsPercentage && heightBasis is { } minHeightBasis)
                {
                    minHeightVal = minHeight.Number * minHeightBasis;
                }

                if (minHeightVal > -1) minHeightVal = Math.Max(0, minHeightVal - edgesDown);
                if (minHeightVal > -1 && word.Height < minHeightVal)
                {
                    if (effectiveRatio is > 0 && word.Height > 0 && !widthIsStated)
                    {
                        word.Width *= minHeightVal / word.Height;
                    }
                    word.Height = minHeightVal;
                }
            }

            // The height limits above rescaled the width by the ratio, which can carry it past a width limit the earlier steps had already met (a
            // picture raised to its minimum height widens past its maximum width; one lowered to its maximum height narrows past its minimum width).
            // CSS 2.1 section 10.4's constraint violation table resolves both together: the width stays within [min-width, max-width], the height
            // as the height limit left it, and a minimum beats a maximum.
            if (effectiveRatio is > 0)
            {
                if (maxWidthVal > -1 && word.Width > maxWidthVal)
                    word.Width = maxWidthVal;

                if (minWidthVal > -1 && word.Width < minWidthVal)
                    word.Width = minWidthVal;
            }

            // The word is as high as the border box, on a line and where the element is laid out by itself (CssBox.IsLaidOutAsItsOwnWord).
            word.Height += word.OwnerBox.ActualBorderBottomWidth + word.OwnerBox.ActualBorderTopWidth + word.OwnerBox.ActualPaddingTop + word.OwnerBox.ActualPaddingBottom;
            word.NaturalSize = null;
        }

        /// <summary>
        /// The width of a replaced element that has an aspect ratio and no natural size and whose <c>width</c> is <c>auto</c>: the width its containing
        /// block has available for its content less the element's own margins, borders and padding, the block-level equation CSS 2.1 section 10.3.2
        /// suggests for it, and what Chromium and WebKit use (an inline <c>&lt;svg viewBox="0 0 2 1"&gt;</c> in a 200px block is 200px wide).
        /// A containing block that is itself sized to its content (a float, an absolutely positioned box, an inline-block, a table cell, a flex or grid
        /// item with an automatic width) has no width to give: the element contributes nothing to it, and is 0 wide in those browsers.
        /// </summary>
        private static double RatioOnlyWidth(CssBox box)
        {
            var containingBlock = box.ContainingBlock;
            if (IsSizedToContent(containingBlock))
                return 0;

            return Math.Max(0, containingBlock.AvailableWidth - box.ActualBoxSizeIncludedWidth);
        }

        private static bool IsSizedToContent(CssBox block)
        {
            if (!(block.Width == Keywords.Auto || string.IsNullOrEmpty(block.Width)))
                return false;

            if (block.IsFloated || block.IsAbsolutelyPositioned)
                return true;

            if (block.DerivedStyle.ActualDisplay is Keywords.InlineBlock or Keywords.InlineFlex or Keywords.InlineGrid or Keywords.InlineTable or Keywords.TableCell)
                return true;

            return block.ParentBox?.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid;
        }

        /// <summary>
        /// The width a percentage width, <c>min-width</c> or <c>max-width</c> of a replaced element refers to: for an absolutely positioned one, its
        /// containing block, the padding box of its nearest positioned ancestor (CSS 2.1 section 10.1; the same measure the box's <c>left</c>/<c>right</c> and
        /// its auto-width fill use), and for any other the width of its parent block.
        /// </summary>
        private static double PercentageBasisWidth(CssBox box) =>
            PositionedBoxOf(box) is { } positioned
                ? ContainingWidthOfPositioned(positioned, null)
                : ContainerOfAReplacedElement(box).AvailableWidth;

        /// <summary>The height counterpart of <see cref="PercentageBasisWidth"/>, or null when the containing block's height is not definite.</summary>
        private static double? PercentageBasisHeight(CssBox box)
        {
            if (PositionedBoxOf(box) is { } positioned)
                return ContainingHeightOfPositioned(positioned);

            var container = ContainerOfAReplacedElement(box);
            return IsHeightDefinite(container) ? ContentHeightOf(container) : null;
        }

        /// <summary>The containing block of a replaced element in the flow: not the block the parser put around a block-level one, which is sized by the element.</summary>
        private static CssBox ContainerOfAReplacedElement(CssBox box) => box.ParentBox is { IsReplacedBlockWrapper: true } holder ? holder.ContainingBlock : box.ContainingBlock;

        /// <summary>
        /// The absolutely positioned box a replaced element's percentages are resolved for: itself, or the block the parser put around it to take its place
        /// among the positioned boxes (<see cref="CssBox.HoldsAPositionedReplacedElement"/>), which is sized by the element, so that a percentage that
        /// referred to it would refer to the element itself. Null for an element in the flow, whose containing block is its parent block.
        /// </summary>
        private static CssBox? PositionedBoxOf(CssBox box) =>
            box.IsAbsolutelyPositioned ? box
            : box.ParentBox is { HoldsAPositionedReplacedElement: true } holder ? holder
            : null;

        /// <summary>
        /// The width of the containing block of an absolutely positioned <paramref name="box"/> (CSS 2.1 section 10.1): the padding box of its nearest
        /// positioned ancestor, the grid area it is placed in, or, for a fixed one, the page area <paramref name="blockTop"/> is on.
        /// </summary>
        private static double ContainingWidthOfPositioned(CssBox box, double? blockTop) =>
            box.Position.Value is PositionMode.Fixed && box.HtmlContainer is { } container
                ? container.PageContentRightOf(blockTop ?? box.Location.Y) - container.MarginLeft
                : AbsolutePaddingBoxWidth(box) ?? PercentageBase(box).AvailableWidth;

        /// <summary>
        /// The inline size of the containing block of an absolutely positioned <paramref name="box"/>, which the percentages of its margins and padding refer to
        /// (CSS Box 3): that of its positioned ancestor, not of the block it is written in.
        /// </summary>
        internal static double ContainingInlineSizeOfPositioned(CssBox box) =>
            PercentageBase(box).WritingMode.Value.IsVertical() ? ContainingHeightOfPositioned(box) : ContainingWidthOfPositioned(box, null);

        /// <summary>The height counterpart of <see cref="ContainingWidthOfPositioned"/>.</summary>
        private static double ContainingHeightOfPositioned(CssBox box)
        {
            if (box.Position.Value is PositionMode.Fixed && box.HtmlContainer is { } container)
                return container.FirstPageBandHeight ?? 0;

            var containingBlock = PercentageHeightBase(box);
            return AbsolutePaddingBoxHeight(box) ?? ContentHeightOf(containingBlock);
        }

        /// <summary>
        /// Resolves the effective width/height ratio for a replaced element from its CSS <c>aspect-ratio</c>
        /// and its natural (intrinsic) ratio, per CSS Box Sizing 4 §5. A bare <c>&lt;ratio&gt;</c> overrides the
        /// natural ratio; <c>auto &lt;ratio&gt;</c> prefers the natural ratio and falls back to the specified one
        /// when the element has none; <c>auto</c>, an absent property, or a zero-term ratio use the natural
        /// ratio alone. Returns null when neither a natural nor a usable specified ratio exists.
        /// </summary>
        private static double? ResolveReplacedRatio(string aspectRatio, double? intrinsicRatio)
        {
            if (string.IsNullOrEmpty(aspectRatio) || aspectRatio == Keywords.Auto)
                return intrinsicRatio;

            bool parsed;
            double? ratio;
            bool hasAuto;
            using (var pooledTokens = CssValueParser.GetCssTokensPooled(aspectRatio))
            {
                List<Token> tokens = pooledTokens;
                parsed = AspectRatioGrammar.TryParse(tokens, out ratio, out hasAuto);
            }

            if (!parsed || ratio is not (> 0))
                return intrinsicRatio; // bare `auto`, or a zero-term ratio: natural ratio only

            // `auto <ratio>` prefers the natural ratio; a bare `<ratio>` overrides it.
            return hasAuto ? intrinsicRatio ?? ratio.Value : ratio.Value;
        }

        /// <summary>
        /// The size <paramref name="declared"/> states for a replaced element: a <c>calc()</c>, <c>min()</c>, <c>max()</c> or <c>clamp()</c> as the length it comes to, and as no size at
        /// all where a percentage in it has nothing to refer to (css-values-4 section 10.11: it is then treated as the percentage is).
        /// </summary>
        /// <param name="declared">the value of the property</param>
        /// <param name="box">the element</param>
        /// <param name="percentageBasis">what a percentage is of, or null when that is not known; asked only when it counts</param>
        /// <param name="unitsPerPoint">layout units in a point</param>
        private static CssLength SizeOfAReplacedElement(string declared, CssBox box, Func<double?> percentageBasis, double unitsPerPoint)
        {
            if (!declared.Contains('(') || !CssValueParser.IsCalcFunction(declared)) return new CssLength(declared);

            double? basis = CssValueParser.DependsOnPercentage(declared) ? percentageBasis() : 0;
            if (basis is null) return new CssLength(Keywords.Auto);

            var points = Math.Max(0, CssValueParser.ParseLength(declared, basis.Value, box)) / unitsPerPoint;
            return new CssLength(string.Create(CultureInfo.InvariantCulture, $"{points:0.######}pt"));
        }

        /// <summary>Whether <paramref name="length"/> is a zero that was written (<c>0</c>, <c>0px</c>): a size of nothing, which a replaced element is drawn at, not an absent size that falls back to its intrinsic one.</summary>
        private static bool IsWrittenZero(CssLength length) =>
            !length.HasError && !length.IsPercentage && length.Number == 0 && !string.IsNullOrEmpty(length.Length);

        /// <summary>
        /// Resolves an explicit absolute width/height/min/max on a replaced element to layout units
        /// through the shared CSS-OM <see cref="Length"/> conversion — any absolute unit, spec-correct px
        /// (1px = 0.75pt) included — then, since that conversion assumes the internal layout unit is a
        /// true PDF point, scales by <paramref name="pixelsPerPoint"/> to land correctly in the box's real
        /// (possibly <c>PixelsPerInch</c>-inflated) internal coordinate space, the same catch-up
        /// <see cref="Parse.CssValueParser.ParseLength(Length, double, StyleCarrier)"/> applies (issue #814).
        /// </summary>
        internal static bool TryResolveAbsolute(CssLength length, double pixelsPerPoint, out double layoutUnits)
        {
            layoutUnits = 0;
            if (length.HasError || length.IsPercentage || !(length.Number > 0))
                return false;

            if (!Length.TryParse(length.Length.Trim().ToLowerInvariant(), out var parsed) || !parsed.IsAbsolute)
                return false;

            layoutUnits = parsed.ToPixels(0, 0, 0) * pixelsPerPoint;
            return true;
        }

        /// <summary>
        /// <see cref="TryResolveAbsolute"/> for every length a size can be written in: also the font-relative units (<c>em</c>, <c>rem</c>, <c>ex</c>, <c>ch</c>),
        /// the viewport units and the container units, which need <paramref name="box"/> to say what they are of. A utility-class style sheet writes the size of an
        /// icon as <c>1rem</c>, and a replaced element whose size is read only when it is in absolute units is drawn at its intrinsic size instead. A percentage is
        /// not resolved here (it refers to a containing block the callers know), and neither is <c>auto</c> or a <c>calc()</c>.
        /// </summary>
        internal static bool TryResolveLength(CssLength length, CssBox box, double pixelsPerPoint, out double layoutUnits)
        {
            if (TryResolveAbsolute(length, pixelsPerPoint, out layoutUnits))
                return true;

            layoutUnits = 0;
            if (length.HasError || length.IsPercentage || !(length.Number > 0))
                return false;

            if (!Length.TryParse(length.Length.Trim().ToLowerInvariant(), out var parsed) || parsed.IsAbsolute || parsed.Type == Length.Unit.Percent)
                return false;

            layoutUnits = Parse.CssValueParser.ParseLength(parsed, 0, box);
            return layoutUnits > 0;
        }

        /// <summary>
        /// Creates line boxes for the specified block-box
        /// </summary>
        /// <param name="g"></param>
        /// <param name="blockBox"></param>
        /// <param name="resume">
        /// where an earlier fragmentainer's flow stopped, or null to lay the block's inline content out
        /// from the start.
        /// </param>
        public static async ValueTask<InlineBreakToken?> CreateLineBoxes(Canvas g, CssBox blockBox, InlineBreakToken? resume = null)
        {
            ArgumentNullException.ThrowIfNull(g);
            ArgumentNullException.ThrowIfNull(blockBox);

            var token = await CreateLineBoxesPass(g, blockBox, resume, 0);

            if (token is null && resume is null && blockBox.TextWrapStyle.Value == TextWrapStyle.Balance
                && blockBox.WhiteSpacePermitsWrapping)
            {
                await BalanceLines(g, blockBox);
            }

            return token;
        }

        /// <summary>
        /// <c>text-wrap-style: balance</c> (css-text-4 section 5.3): after the greedy pass has fixed how many lines
        /// the paragraph needs, narrows the wrap boundary as far as it can go without adding a line, so the lines
        /// come out close to equal in length. Browsers balance only short paragraphs (six lines in Chromium), and so
        /// does this; a paragraph that breaks across fragmentainers keeps its greedy lines.
        /// </summary>
        private static async ValueTask BalanceLines(Canvas g, CssBox blockBox)
        {
            const int MaxBalancedLines = 6;

            var lineCount = blockBox.LineBoxes.Count;
            if (lineCount < 2 || lineCount > MaxBalancedLines) return;

            var full = LineContentRightOf(blockBox, blockBox.ClientTop) - blockBox.ClientLeft;
            if (full <= 0) return;

            // The largest narrowing that still fits the same number of lines. The greedy result (inset 0) is known
            // good; each probe is a whole flow, restored by the next one's own undo.
            double good = 0, bad = full;
            for (var i = 0; i < 8 && bad - good > 0.5; i++)
            {
                var probe = (good + bad) / 2;
                var token = await CreateLineBoxesPass(g, blockBox, null, probe);
                if (token is null && blockBox.LineBoxes.Count == lineCount) good = probe; else bad = probe;
            }

            // Leave the layout of the best inset found (the last probe may have been a failing one).
            var final = await CreateLineBoxesPass(g, blockBox, null, good);
            if (final is not null || blockBox.LineBoxes.Count != lineCount)
            {
                await CreateLineBoxesPass(g, blockBox, null, 0);
            }
        }

        private static async ValueTask<InlineBreakToken?> CreateLineBoxesPass(Canvas g, CssBox blockBox, InlineBreakToken? resume, double balanceInset)
        {

            var context = blockBox.HtmlContainer?.CurrentFragmentainer;
            var fragmenting = context is { IsFragmenting: true };

            // A resumed flow continues the same block: its earlier lines live in a fragmentainer that
            // has already been filled, so they are neither cleared nor re-finalized.
            var completedLines = resume?.CompletedLineCount ?? 0;

            if (resume is not null)
            {
                // The record says this block had produced exactly `completedLines` lines when the break was
                // taken. Holding more than that means an attempt that has since been abandoned added them,
                // and re-finalizing a line that already carries its per-line rectangles throws
                // `An item with the same key has already been added` out of
                // CssLineBox.AssignRectanglesToBoxes. Conservative in both directions: a record naming line
                // n was written by the pass that finalized lines 0..n-1, so nothing an earlier
                // fragmentainer emitted can be inside the range this drops.
                //
                // Reachable since the table engine stopped running behind a detached fragmentainer
                // (issue #464): a multi-column container drives fragmentainers of its own and can abandon a
                // fill attempt, so a table inside one is laid out again over cells that still hold the
                // abandoned attempt's lines while the record still names the earlier count.
                blockBox.DiscardLineBoxesFrom(completedLines);
            }
            else
            {
                RestoreWordSplits(blockBox);
                RestoreLineClampMutations(blockBox);

                // The text a block begins with, before a block in it, is in a box made after the styles were resolved.
                if (blockBox is { IsAnonymousBox: true, ResolvedFirstLineStyle: null, ParentBox: { ResolvedFirstLineStyle: { } firstLineStyle } parent }
                    && Parse.DomParser.BeginsWithBlock(parent, blockBox))
                {
                    blockBox.ResolvedFirstLineStyle = firstLineStyle;
                }

                // The flow resets the inlines it reaches. Those behind a break it stops at are reached by a resumed pass, which resets nothing:
                // it would add their parts to those of an abandoned layout, and an underline would be painted where the line no longer is.
                foreach (var line in blockBox.LineBoxes)
                {
                    foreach (var hosted in line.Rectangles.Keys) hosted.RectanglesReset();
                }

                blockBox.LineBoxes.Clear();

                // A word carries no position of its own until the flow reaches it, and the position it
                // carries instead — document Y 0, or whatever an earlier layout of the same box left on
                // it — describes nothing. Y 0 lies inside the *first* slot's own band, so the first page's
                // fragment claimed every word a stopped flow never got to (issue #433). Saying up front
                // that this layout has placed none of them, and letting being positioned clear it
                // (CssRect.Top's setter), makes what survives the flow exactly what the flow did not
                // reach — the rule §4.1's own discarded line already follows, asked of the whole block.
                //
                // Only on the pass that opens the block: a resumed pass would otherwise take back the
                // words an earlier fragmentainer has already placed and frozen a fragment around.
                blockBox.AwaitPlacement();
            }

            //Get the start x and y of the blockBox
            var startX = blockBox.ClientLeft;

            // Resumed content starts at the new fragmentainer's own content edge, below any border and padding
            // a `box-decoration-break: clone` box re-opens with there (css-break-3 §6.2). `text-indent`
            // applies to the first formatted line only (CSS Text §5), so it is not re-applied where an earlier fragmentainer kept a line.
            //
            // Below the room a page float pinned to this fragmentainer's head (css-page-floats `float: top`)
            // has claimed, too. A block-level box is kept off that strip by ResolveBlockChildOffset's floor,
            // but a paragraph that started on an earlier page is not placed by it: its lines continue from
            // the content edge, which is inside the strip (issue #1273). The same floor, taken the same way,
            // so a document with no page float reads zero here.
            var startY = resume is not null && context is not null
                ? Math.Max(
                    context.ResumeContentTop + (blockBox.HtmlContainer is { HasCloneDecorations: true }
                        ? DomUtils.ClonedBlockStart(blockBox, stopAt: null)
                        : 0),
                    context.BandTop + context.BandStartInsetOf(context.SlotIndex))
                : blockBox.IsLaidOutAsItsOwnWord ? blockBox.Location.Y : blockBox.ClientTop;

            // The last line an earlier fragmentainer kept, read before the seed line joins the list.
            var lineBeforeResume = resume is not null && blockBox.LineBoxes.Count > 0 ? blockBox.LineBoxes[^1] : null;

            // A resumed pass's seed line rebuilds whole the line-in-progress the previous pass discarded
            // (a line box is monolithic, css-break-3 §4.1) - carrying its FollowsForcedBreak bit forward
            // is what lets `text-indent: each-line` (CSS Text 3 §3) still recognize a resumed line that
            // follows a forced break in the source, not just one born mid-fragmentainer.
            var seedLine = new CssLineBox(blockBox)
            {
                FollowsForcedBreak = resume?.FollowsForcedBreak ?? false,
                // css-break-3 §5.1: this line begins in whatever fragmentainer startY falls in, and a
                // stretch-fit/auto-width main-column box recalculates its inline size per fragmentainer -
                // asked here, at the one moment the line's own Y is known and before a single word of it
                // has been measured against a boundary, which is why no retry loop is needed for text:
                // line-breaking is already Y-sequential. Falls back to blockBox.ClientRight (the box's own,
                // start-page-fixed measure) for a box not eligible for per-fragmentainer re-wrap - see
                // LineContentRightOf's own remarks.
                ContentRight = LineContentRightOf(blockBox, startY),
                ContentLeft = startX
            };

            // text-indent's line-start-side placement (CSS Text 3 §3) is physical-left for LTR, so it is
            // added to the flow's starting X here; for RTL the line-start side is physical-right, which
            // FlowBox instead reserves by narrowing the wrap boundary (see its own `isRtl` handling) -
            // adding it here too would double-reserve the space and can make ApplyRightAlignment's
            // indent-aware flush target unreachable by a mere shift.
            var isRtl = blockBox.Direction.Value == DirectionMode.Rtl;

            blockBox.HangingFirstWidth = MeasureHangingFirst(g, blockBox);

            seedLine.StartOrdinal = resume?.ResumeWordIndex ?? 0;
            CssLineBoxCoordinates coordinates = new()
            {
                Line = seedLine,
                CurrentX = startX + (!isRtl
                    ? GetLineTextIndent(blockBox, isFirstLine: ReferenceEquals(blockBox.LineBoxes[0], seedLine), seedLine.FollowsForcedBreak)
                    : 0),
                CurrentY = startY,
                MaxRight = startX,
                MaxBottom = startY,
                Fragmentainer = fragmenting ? context : null,
                ResumeOrdinal = resume?.ResumeWordIndex ?? 0,
                // Until a word says so itself: the line may begin with a box.
                LineStartOrdinal = resume?.ResumeWordIndex ?? 0,
                BalanceInset = balanceInset,
                OutsideMarkerExtent = await OutsideMarkerExtentOf(g, blockBox),
                EmptyInlinesBeforeResume = lineBeforeResume?.EmptyInlines,
                SuppressLeadingWrap = resume is not null,
                // hyphenate-limit-lines (CSS Text 4 §6.3.5): a run of consecutive hyphenated lines that
                // straddles this boundary keeps counting rather than restarting at 0 - see
                // InlineBreakToken.ConsecutiveHyphenatedLines.
                ConsecutiveHyphenatedLines = resume?.ConsecutiveHyphenatedLines ?? 0
            };

            coordinates.FloatsAlreadyPlacedAtTheResumePoint = resume is not null ? blockBox.FloatsKeptAtTheStop : null;
            blockBox.FloatsOfTheDiscardedLine = null;
            blockBox.FloatsKeptAtTheStop = null;

            //Flow words and boxes
            var activeFlows = blockBox.HtmlContainer?.ActiveInlineFlows;
            activeFlows?.Add(coordinates);

            try
            {
                await FlowBox(g, blockBox, blockBox, 0, startX, coordinates);
                LowerFloatsDeferredBelowTheLine(coordinates);
            }
            finally
            {
                activeFlows?.RemoveAt(activeFlows.Count - 1);
            }

            // Empty inlines still held for a word that never came sit on the flow's last line. A break
            // discards the line being built and a line-clamp stop hides what follows, so then they are on no
            // line this pass keeps.
            if (coordinates is { Break: null, ClampedStop: false, PendingEmptyInlineExtent: { } trailing })
            {
                HandHeldEmptyInlinesToTheLine(coordinates);
                GrowLineForEmptyInlines(blockBox, coordinates, trailing);
            }

            BreakBeforeALastLineWithoutItsEdge(blockBox, coordinates, isTheOnlyLineOfThePass: resume is not null && blockBox.LineBoxes.Count <= completedLines + 1);

            // A resumed flow's seed line is abandoned when its first word forces a wrap - a <br>, or
            // content that no longer fits. Leaving it behind would put an empty line box in the middle
            // of the block's line list, which every count-based rule downstream reads: orphans/widows
            // counts lines either side of a boundary, and ::first-line matches by index.
            if (resume is not null && seedLine is { Words.Count: 0, Rectangles.Count: 0 })
            {
                blockBox.LineBoxes.Remove(seedLine);
            }

            if (coordinates.Break is { } stopped)
            {
                // The line being built when the break was taken belongs to the next fragmentainer, so
                // it is discarded here and rebuilt whole by the resumed pass - a line box never
                // straddles a fragmentainer (css-break-3 §4.1). Everything still in the list is
                // complete, which is what the resumed pass must not re-finalize.
                blockBox.LineBoxes.Remove(coordinates.Line);

                // The floats placed while building it go with it: the resumed pass places them again, in the next
                // fragmentainer, and the one this pass is leaving must not still claim them.
                blockBox.FloatsOfTheDiscardedLine = coordinates.FloatsPlacedOnThisLine;
                blockBox.FloatsKeptAtTheStop = coordinates.FloatsOnTheLastClosedLine;

                // hyphenate-limit-last (CSS Text 4 §6.3.5): the line CreateLineBoxes just kept - now the
                // last one before this break - may not end in a hyphen the property forbids. Unlike
                // widows this is knowable the moment the break itself is discovered, synchronously: the
                // "last line" in question is the one this same pass just finished, not one that has yet
                // to be laid out.
                stopped = EnforceHyphenateLimitLastBeforeBreak(blockBox, coordinates.Line, context, stopped, completedLines);
                stopped = LeaveLinesForTheNextColumn(blockBox, context, stopped, completedLines);

                // Discarding the line leaves its words where they were being built, which is inside the
                // fragmentainer being left - and that fragmentainer's fragments are frozen at the end of this
                // pass, before the resumed pass re-places them. §4.1 has already decided they belong to the
                // next fragmentainer, so mark them as such; being positioned again clears it.
                UndoAbandonedHyphenationSplits(coordinates.Line);
                UndoAbandonedOverflowWrapSplits(coordinates.Line);

                foreach (var word in coordinates.Line.Words)
                {
                    word.AwaitsTheNextFragmentainer = true;
                }

                SetAsideAtomicLineUnitsOf(coordinates.Line);
                AnchorSetAsideBoxes(coordinates);
                FinalizeLineBoxes(g, blockBox, completedLines, blockFinished: false);

                // The ones on the discarded line are reached again by the resumed pass.
                await LayoutAbsolutelyPositioned(g, coordinates, stopped.ResumeWordIndex);

                return stopped with
                {
                    CompletedLineCount = blockBox.LineBoxes.Count,
                    LinesKeptHere = blockBox.LineBoxes.Count - completedLines
                };
            }

            // if width is not restricted we need to lower it to the actual width
            if (blockBox.ActualRight >= 90999)
            {
                blockBox.ActualRight = coordinates.MaxRight + blockBox.ActualPaddingRight + blockBox.ActualBorderRightWidth;
            }

            DropATrailingForcedBreaksOwnLine(blockBox, coordinates);

            AnchorSetAsideBoxes(coordinates);
            FinalizeLineBoxes(g, blockBox, completedLines);

            blockBox.ActualBottom = blockBox.IsLaidOutAsItsOwnWord
                ? coordinates.MaxBottom
                : coordinates.MaxBottom + blockBox.ActualPaddingBottom + blockBox.ActualBorderBottomWidth;

            // handle limiting block height when overflow is hidden
            if (blockBox.Height != Keywords.Auto && blockBox.Overflow.Value == Overflow.Hidden && blockBox.ActualBottom - blockBox.Location.Y > blockBox.ActualHeight)
            {
                blockBox.ActualBottom = blockBox.Location.Y + blockBox.ActualHeight + blockBox.ActualPaddingBottom + blockBox.ActualPaddingTop;
            }

            await LayoutAbsolutelyPositioned(g, coordinates, int.MaxValue);

            // The inlines have all their fragments now: the boxes a break laid out against some of them go where the last one puts them.
            if (blockBox.BoxesAwaitingTheInlinesLastFragment is { } awaiting)
            {
                blockBox.BoxesAwaitingTheInlinesLastFragment = null;
                foreach (var box in awaiting) box.PlaceAgainstTheInlinesFinalFragments();
            }

            return null;
        }

        /// <summary>Whether the box's <c>right</c> or <c>bottom</c> is measured from a positioned inline's last fragment, which a page break may not have produced yet.</summary>
        private static bool NeedsTheInlinesLastFragment(CssBox box) =>
            ((box.Left.Value.IsKeyword && box.Right.Value.IsValue) || (box.Top.Value.IsKeyword && box.Bottom.Value.IsValue))
            && DomUtils.GetNearestPositionedAncestor(box) is { IsInline: true } ancestor && !DomUtils.IsAtomicInline(ancestor);

        /// <summary>
        /// Lays out the absolutely positioned boxes <see cref="FlowBox"/> set aside among the block's inline
        /// content, through the same frame entry a block-level child takes, so the containing block
        /// resolution and positioning are the ones <see cref="CssBox.LayoutBlockChild"/> gives any
        /// absolutely positioned box.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Run after the lines are final: the box's containing block can be an inline ancestor, which
        /// CSS Positioned Layout 3 §2.1 forms from that inline's first and last fragments (CSS 2.1 §10.1
        /// for one on a single line), and those only exist once every line holding the inline has been
        /// built and aligned.
        /// </para>
        /// <para>
        /// Laid out with breaking detached, as <c>CssBox.LayoutEngineContent</c> lays out an engine
        /// container's absolutely positioned children: nothing up this inline flow resumes a record such a
        /// box leaves behind, so a break inside it would drop the content after the break. Its lines are
        /// still distributed over the pages they reach, as the block-flow path's are.
        /// </para>
        /// </remarks>
        /// <param name="g">the device context</param>
        /// <param name="coordinates">the flow that set the boxes aside</param>
        /// <param name="beforeOrdinal">only boxes the flow reached before this word ordinal are laid out</param>
        private static async ValueTask LayoutAbsolutelyPositioned(Canvas g, CssLineBoxCoordinates coordinates, int beforeOrdinal)
        {
            if (coordinates.AbsolutelyPositioned is not { } boxes) return;

            foreach (var setAside in boxes)
            {
                if (setAside.Ordinal >= beforeOrdinal) continue;

                var box = setAside.Box;
                var emptyInline = EmptyInlineContainingBlockFor(setAside);

                // Its static position is its place on the final line: the inline position the walk passed it at, carried
                // through alignment and bidi reordering, and the line's top. CssBox.StaticPositionIn reads it for a
                // box whose offsets on an axis are both auto.
                box.InlineStaticPosition = (PlaceOnFinalLine(setAside, out var placeIsRtl), FinalLineEdgesOf(setAside.Line, setAside.Y).Top);
                box.InlineStaticPlaceIsRtl = placeIsRtl;

                // A box that was block-level is where a block would be (CSS 2.1 section 10.6.4): at the start of the line after what comes before it, since a
                // block ends the line it interrupts - never at the point on the line it was passed at, and not at the start of the first line's text-indent.
                if (box.WasBlockLevelBeforeBlockification == true && setAside.Line.OwnerBox is { } lineOwner)
                {
                    var (lineTop, lineBottom) = FinalLineEdgesOf(setAside.Line, setAside.Y);
                    var edge = lineOwner.Direction.Value == DirectionMode.Rtl ? lineOwner.ClientRight : lineOwner.ClientLeft;
                    box.InlineStaticPosition = (edge, setAside.WordIndex > 0 ? lineBottom : lineTop);
                }

                // The box is left to run as passes of its own: LayoutBlockChild resumes the record its break leaves,
                // which is what detaching here was written to avoid depending on, and unbroken the box's last line
                // crossed the page foot and was clipped away. That holds inside a column as well: the box's containing
                // block is the multi-column container, not a column (css-multicol-1 §2). Only a measurement pass, which
                // has no fragmentainer, has nothing to break against.
                var detach = box.HtmlContainer?.CurrentFragmentainer is null;
                var previous = detach ? box.HtmlContainer?.DetachFragmentainer() : null;

                try
                {
                    await box.ParentBox!.LayoutBlockChild(g, box);

                    // Laid out at a page break, against the inline's fragments so far: its later ones place the box again once the flow is done (#1336).
                    if (beforeOrdinal != int.MaxValue && setAside.Line.OwnerBox is { } flowOwner && NeedsTheInlinesLastFragment(box))
                    {
                        var waiting = flowOwner.BoxesAwaitingTheInlinesLastFragment ??= [];
                        if (!waiting.Contains(box)) waiting.Add(box);
                    }
                }
                finally
                {
                    if (detach) box.HtmlContainer?.RestoreFragmentainer(previous);
                    if (emptyInline is not null) emptyInline.EmptyInlineContainingBlock = null;
                    box.KeptInlineStaticPosition = box.InlineStaticPosition;
                    box.InlineStaticPosition = null;
                }
            }
        }

        /// <summary>
        /// Records <paramref name="box"/> as passed at the flow's cursor, to be laid out once the lines are
        /// final. Held once: a box a float's or inline-block's layout reaches on several passes (a
        /// measurement, then the real one) replaces its earlier entry rather than being laid out twice.
        /// </summary>
        private static void SetAsideAtTheCursor(CssLineBoxCoordinates coordinates, CssBox box, int ordinal)
        {
            var words = coordinates.Line.Words;
            var preceding = words.Count > 0 ? words[^1] : null;
            var setAside = new SetAsideBox(
                box, ordinal, coordinates.Line, coordinates.CurrentX, coordinates.CurrentY,
                words.Count, preceding, preceding?.Left ?? 0);

            var boxes = coordinates.AbsolutelyPositioned ??= [];
            var existing = boxes.FindIndex(s => ReferenceEquals(s.Box, box));

            if (existing >= 0) boxes[existing] = setAside;
            else boxes.Add(setAside);
        }

        /// <summary>
        /// Hands an absolutely positioned <paramref name="box"/> to the inline flow that owns its containing
        /// block when that block is a positioned <i>inline</i> whose lines the flow is still building, and
        /// says so; false when the box can be laid out now.
        /// </summary>
        /// <remarks>
        /// A box inside a float, or inside an inline-block holding block-level content, is laid out as part
        /// of that box's own content, mid-walk of the flow around it. Its nearest positioned ancestor can be
        /// an inline outside that content, and an inline's containing block is formed from its first and last
        /// line fragments (<see href="https://www.w3.org/TR/css-position-3/#def-cb">CSS Positioned Layout 3
        /// §2.1</see>, <see href="https://www.w3.org/TR/CSS21/visudet.html#containing-block-details">CSS 2.1
        /// §10.1</see>) - which do not exist until the flow has finished and aligned every line. Read
        /// early, they gave nothing and the box was placed at the sheet's origin (issue #1304). Where the box
        /// sits inside the inline does not change its containing block, so the flow holding the inline is
        /// the one to lay it out, as it does a box directly among its content. The flows are found by
        /// box-tree ancestry, never by nesting depth: the one owned by the block the inline's run sits in.
        /// </remarks>
        internal static bool TryDeferToEnclosingInlineFlow(CssBox box)
        {
            // A fixed box's containing block is the page (or a transformed ancestor), never a positioned inline.
            if (box.Position.Value != PositionMode.Absolute) return false;
            if (box.HtmlContainer?.ActiveInlineFlows is not { Count: > 0 } flows) return false;

            var ancestor = DomUtils.GetNearestPositionedAncestor(box);
            if (!ancestor.IsInline || DomUtils.IsAtomicInline(ancestor)) return false;

            // The flow that lays the inline's own lines out is the one owned by the block its inline run sits
            // in. Any flow further out merely contains that block (a float inside an outer flow holds a whole
            // inline flow of its own), and handing the box to it would lay the box out before the inline's
            // fragments exist there too.
            var linesOwner = ancestor.ParentBox;
            while (linesOwner is { IsInline: true } && !DomUtils.IsAtomicInline(linesOwner))
            {
                linesOwner = linesOwner.ParentBox;
            }

            for (var i = flows.Count - 1; i >= 0; i--)
            {
                var flow = flows[i];
                if (!ReferenceEquals(flow.Line.OwnerBox, linesOwner)) continue;

                SetAsideAtTheCursor(flow, box, flow.WordOrdinal);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Gives <paramref name="setAside"/>'s nearest positioned ancestor a zero-width containing block at
        /// the box's place on the line when that ancestor is an inline with no fragment of its own, and
        /// returns it so the caller can take it back; null for any other ancestor.
        /// </summary>
        /// <remarks>
        /// <para>
        /// An inline holding nothing but absolutely positioned boxes places no word, so it has no line
        /// fragments to form a containing block from (<see cref="DomUtils.InlineContainingBlockOf"/>), and
        /// its descendants fell back to its line-local <see cref="CssBox.Location"/>: the sheet origin. An
        /// empty inline element still generates an inline box in its line box
        /// (<see href="https://www.w3.org/TR/CSS21/visuren.html#inline-formatting">CSS 2.1 §9.4.2</see>,
        /// CSS Inline 3), and browsers anchor the descendants to that zero-width box.
        /// </para>
        /// <para>
        /// Its inline position is where the walk passed the box, carried through alignment and bidi
        /// reordering by an adjacent word (<see cref="PlaceOnFinalLine(SetAsideBox)"/>, which is right within a bidi run
        /// but not at a run boundary). Its block extent is the content
        /// area a word in the inline's own font has on the line (baseline less ascent, one font height),
        /// plus the inline's padding; on a line with no word, it starts at the line's top. The inline's own
        /// <c>vertical-align</c> is applied as <see cref="ApplyVerticalAlignment"/> applies it to a box with
        /// fragments of its own (<see cref="VerticalAlignDeltaOf"/>). Held
        /// only for the duration of the box's layout: nothing later reads it, and the line it describes is
        /// moved afterwards (a table cell's alignment, say) without it.
        /// </para>
        /// </remarks>
        /// <param name="setAside">the set-aside box about to be laid out</param>
        /// <returns>the inline given the containing block, or null</returns>
        private static CssBox? EmptyInlineContainingBlockFor(SetAsideBox setAside)
        {
            var ancestor = DomUtils.GetNearestPositionedAncestor(setAside.Box);
            var line = setAside.Line;

            // An atomic inline is let through: DomUtils.InlineContainingBlockOf never reads this off one.
            if (!ancestor.IsInline || ancestor.RectangleCount > 0) return null;

            // Only an inline in this flow is known to be empty. One outside it - the box sits in a float or
            // inline-block inside that inline - merely has not got its fragments yet, since its own line is
            // still being built, and the box's place in the inner flow is not a place on that line.
            if (!DomUtils.IsSelfOrDescendantOf(ancestor, line.OwnerBox)) return null;

            var x = PlaceOnFinalLine(setAside);
            var font = ancestor.ActualFont;
            var contentTop = line.Words.Count > 0 && line.BaselineY is { } baseline
                ? baseline - font.Ascent
                : setAside.Y;

            var block = Rect.FromLTRB(
                x - ancestor.ActualPaddingLeft,
                contentTop - ancestor.ActualPaddingTop,
                x + ancestor.ActualPaddingRight,
                contentTop + font.Height + ancestor.ActualPaddingBottom);

            // The inline's own vertical-align moves it off the baseline exactly as it would move a box with
            // fragments of its own: the same arithmetic ApplyVerticalAlignment applies.
            if (line.Words.Count > 0 && line.BaselineY is { } lineBaseline)
            {
                var (lineTop, lineBottom) = FinalLineEdgesOf(line, setAside.Y);
                var align = EffectiveVerticalAlignOf(ancestor, line, out var styledBox);
                var delta = VerticalAlignDeltaOf(line, align, styledBox, block, 0, lineTop, lineBottom, lineBaseline)
                            - EnclosingRaiseOf(styledBox, line.OwnerBox);
                block = new Rect(block.X, block.Y + delta, block.Width, block.Height);
            }

            ancestor.EmptyInlineContainingBlock = block;

            return ancestor;
        }

        /// <summary>
        /// The top and bottom of a finished line as <see cref="ApplyVerticalAlignment"/> measured them
        /// before it aligned anything: the line box itself, widened to every rectangle on it, since
        /// edge-aligned content can reach past the baseline extent.
        /// </summary>
        /// <param name="line">the finished line</param>
        /// <param name="fallbackTop">the line's top when it holds no rectangle and has no flow top</param>
        private static (double Top, double Bottom) FinalLineEdgesOf(CssLineBox line, double fallbackTop)
        {
            var top = line.FlowTop ?? double.MaxValue;
            var bottom = line.FlowTop is { } flowTop && line.BaselineExtent is { } extent
                ? flowTop + extent.Height
                : double.MinValue;

            foreach (var (box, rect) in line.Rectangles)
            {
                // An inline-block the lines are in is registered on its first one with its border box, which is not something on the line.
                if (ReferenceEquals(box, line.OwnerBox)) continue;

                top = Math.Min(top, rect.Top);
                bottom = Math.Max(bottom, rect.Bottom);
            }

            return top == double.MaxValue ? (fallbackTop, fallbackTop) : (top, Math.Max(top, bottom));
        }

        /// <summary>
        /// Gives each set-aside box that had no word before it on its line the word after it as its anchor,
        /// with that word's position before <see cref="FinalizeLineBoxes"/> moves it.
        /// </summary>
        /// <remarks>
        /// Run just before the lines are finalized: the word after a box is only placed once the walk has
        /// passed it, and alignment and bidi reordering move it straight after. Without it, a badge at the
        /// start of a centred line stayed at the line's left edge while the words moved to the middle. The
        /// word after is also preferred when a space separates the word before from the place, since
        /// <c>text-align: justify</c> widens that space and so moves the place as far as the word after.
        /// </remarks>
        /// <param name="coordinates">the flow that set the boxes aside</param>
        private static void AnchorSetAsideBoxes(CssLineBoxCoordinates coordinates)
        {
            if (coordinates.AbsolutelyPositioned is not { } boxes) return;

            for (var i = 0; i < boxes.Count; i++)
            {
                var setAside = boxes[i];

                // A space between the word before and the place is widened by justification, which moves
                // the place with the word after it, not with the word before.
                var spaceBefore = setAside.Anchor is { } preceding
                                  && setAside.X - (setAside.AnchorLeft + preceding.Width) > 0.001;

                if ((setAside.Anchor is not null && !spaceBefore) || setAside.WordIndex >= setAside.Line.Words.Count) continue;

                var following = setAside.Line.Words[setAside.WordIndex];
                boxes[i] = setAside with { Anchor = following, AnchorLeft = following.Left };
            }
        }

        /// <summary>
        /// Where the place <paramref name="setAside"/> was passed at on its line ends up once the line is
        /// final: moved as its anchor word was, which is a translation for text-align and a left-to-right
        /// run, and a reflection within the run for a right-to-left one (<see cref="ApplyBidiReordering"/>
        /// reverses such a run within its span). So a place just after a word in an <c>rtl</c> run lands on
        /// that word's left edge, where the next word in reading order begins.
        /// </summary>
        /// <remarks>
        /// Right within a run only. The place has no bidi level of its own, so at the boundary between two
        /// runs of opposite direction it goes with its anchor's run, and lands at that run's far end rather
        /// than between the runs (#1309).
        /// </remarks>
        /// <param name="setAside">the set-aside box</param>
        /// <returns>the place's inline position on the final line</returns>
        private static double PlaceOnFinalLine(SetAsideBox setAside) => PlaceOnFinalLine(setAside, out _);

        /// <summary>
        /// <see cref="PlaceOnFinalLine(SetAsideBox)"/>, also saying whether the place's resolved bidi level is odd: a box placed there starts at its inline-start edge in
        /// that direction, so an rtl place has the box's right edge on it and an ltr one the left edge (as Chrome does, in an rtl paragraph too).
        /// </summary>
        private static double PlaceOnFinalLine(SetAsideBox setAside, out bool rtlLevel)
        {
            if (setAside.Anchor is not { } word)
            {
                rtlLevel = EmbeddingLevelOf(setAside) % 2 == 1;
                return PlaceOnWordlessLine(setAside);
            }

            var offset = setAside.X - setAside.AnchorLeft;
            var anchorLevel = ReorderedLevelOf(word, setAside.Line);

            if (PlaceAtABidiRunBoundary(setAside, anchorLevel, out var placeLevel) is { } atBoundary)
            {
                rtlLevel = placeLevel % 2 == 1;
                return atBoundary;
            }

            rtlLevel = anchorLevel % 2 == 1;
            return anchorLevel % 2 == 1
                ? word.Left + word.Width - offset
                : word.Left + offset;
        }

        /// <summary>
        /// Where a place lands when its own bidi level is not its anchor's, or null when it is in its anchor's run (UAX #9 section 3.3.5, #1309). The place is a
        /// zero-width neutral: between two words of one direction it takes that direction, anywhere else the embedding direction of the inline it sits in.
        /// Reordering then puts it in a run of its own beside the higher-level run it follows or precedes in reading order: on the left of that run at an odd
        /// level (the run reversed with the rest of its level), on the right of it at an even one.
        /// </summary>
        /// <param name="setAside">the set-aside box</param>
        /// <param name="anchorLevel">the level the anchor word was reordered at</param>
        /// <param name="placeLevel">the level the place itself resolves to, whether or not it is in its anchor's run</param>
        /// <returns>the place's inline position on the final line, or null to let the caller place it in its anchor's run</returns>
        private static double? PlaceAtABidiRunBoundary(SetAsideBox setAside, byte anchorLevel, out byte placeLevel)
        {
            placeLevel = anchorLevel;
            var line = setAside.Line;
            var words = line.Words;
            var before = setAside.WordIndex > 0 && setAside.WordIndex <= words.Count ? words[setAside.WordIndex - 1] : null;
            var after = setAside.WordIndex < words.Count ? words[setAside.WordIndex] : null;
            if (before is null && after is null) return null;

            var embedding = EmbeddingLevelOf(setAside);

            var beforeLevel = before is null ? (byte?)null : ReorderedLevelOf(before, line);
            var afterLevel = after is null ? (byte?)null : ReorderedLevelOf(after, line);

            // N1: between two words of one direction the place takes that direction (at the lower of their levels); otherwise N2, the embedding direction.
            var level = beforeLevel is { } b && afterLevel is { } a && b % 2 == a % 2 ? Math.Min(b, a) : embedding;

            placeLevel = level;
            if (level == anchorLevel) return null;

            // The run of higher-level words the place follows (or, failing that, precedes) in reading order.
            int first, last;
            if (beforeLevel > level)
            {
                last = setAside.WordIndex - 1;
                first = last;
                while (first > 0 && ReorderedLevelOf(words[first - 1], line) > level) first--;
            }
            else if (afterLevel > level)
            {
                first = setAside.WordIndex;
                last = first;
                while (last < words.Count - 1 && ReorderedLevelOf(words[last + 1], line) > level) last++;
            }
            else
            {
                return null;
            }

            double left = double.MaxValue, right = double.MinValue;
            for (var i = first; i <= last; i++)
            {
                left = Math.Min(left, words[i].Left);
                right = Math.Max(right, words[i].Left + words[i].Width);
            }

            var rtlLevel = level % 2 == 1;
            return beforeLevel > level == rtlLevel ? left : right;
        }

        /// <summary>
        /// Where the place <paramref name="setAside"/> was passed at ends up on a line holding no word, which
        /// nothing in <see cref="FinalizeLineBoxes"/> moves: the walk's cursor starts at the left edge
        /// whatever the line's direction and alignment. The line's content is taken as the zero-width place
        /// plus whatever the walk put before it (a <c>text-indent</c>, the inline's own start spacing), on
        /// the start side, and aligned as the line would align words: flush left, flush right or centred.
        /// </summary>
        /// <param name="setAside">the set-aside box, on a line with no word</param>
        /// <returns>the place's inline position on the line</returns>
        private static byte EmbeddingLevelOf(SetAsideBox setAside)
        {
            var ownerRtl = setAside.Line.OwnerBox.Direction.Value == DirectionMode.Rtl;
            var embeddingRtl = (setAside.Box.ParentBox ?? setAside.Line.OwnerBox).Direction.Value == DirectionMode.Rtl;
            return (byte)((ownerRtl ? 1 : 0) + (embeddingRtl == ownerRtl ? 0 : 1));
        }

        private static double PlaceOnWordlessLine(SetAsideBox setAside)
        {
            var line = setAside.Line;
            var isRtl = line.OwnerBox.Direction.Value == DirectionMode.Rtl;
            var towardStart = isRtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var towardEnd = isRtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;

            // A line with no word has no justification opportunity, so it takes text-align-last, as the
            // last line of a paragraph does.
            var declared = ResolveLogicalAlignment(line.OwnerBox.ActualTextAlignAll, towardStart, towardEnd);
            var (alignment, _) = ResolveUsedAlignment(line, endsAParagraph: true, declared, towardStart, towardEnd);

            // The walk put an ltr line's text-indent into the cursor, but reserves an rtl one on the right
            // edge instead (see ApplyJustifyAlignment), so it is added back there.
            var lead = setAside.X - line.ContentLeft;
            var rtlIndent = isRtl
                ? GetLineTextIndent(line.OwnerBox, line.Equals(line.OwnerBox.LineBoxes[0]), line.FollowsForcedBreak)
                : 0d;
            var flushLeft = isRtl ? line.ContentLeft : setAside.X;
            var flushRight = isRtl ? line.ContentRight - lead - rtlIndent : line.ContentRight;

            return alignment switch
            {
                HorizontalAlignment.Left => flushLeft,
                HorizontalAlignment.Right => flushRight,
                HorizontalAlignment.Center => (flushLeft + flushRight) / 2,
                _ => isRtl ? flushRight : flushLeft
            };
        }

        /// <summary>
        /// The bidi level <see cref="ApplyBidiReordering"/> reordered <paramref name="word"/> at: its own,
        /// except in the run of space words that ends the line, which UAX #9 L1 resets to the paragraph's
        /// level. That reset is applied to the reordering's local copy of the levels only, so the word's
        /// own <see cref="CssRect.BidiLevel"/> still says rtl for a trailing space after rtl text.
        /// </summary>
        /// <param name="word">a word on <paramref name="line"/></param>
        /// <param name="line">the line holding it</param>
        /// <returns>the level the word was placed at</returns>
        private static byte ReorderedLevelOf(CssRect word, CssLineBox line)
        {
            for (var i = line.Words.Count - 1; i >= 0 && line.Words[i].IsSpaces; i--)
            {
                if (ReferenceEquals(line.Words[i], word))
                    return line.OwnerBox.Direction.Value == DirectionMode.Rtl ? (byte)1 : (byte)0;
            }

            return word.BidiLevel;
        }

        /// <summary>
        /// Real <c>vertical-rl</c>/<c>vertical-lr</c> line flow for a block box holding only inline
        /// content: lines ("columns") stack along the block axis, text within a line runs along the
        /// inline axis, using <see cref="WritingModeFrame"/> to convert the logical placement to physical
        /// coordinates. <see cref="FlowBox"/>'s counterpart, written fresh rather than made
        /// writing-mode-aware in place, because a vertical box is
        /// <see cref="MonolithicContent.IsUnresumableOrthogonalFlow">monolithic w.r.t. its parent's
        /// fragmentation</see> and so never needs <see cref="CssLineBoxCoordinates"/>'s fragmentation-resume
        /// machinery (word ordinals, a fragmentainer, an in-progress break) at all - this lays out the
        /// whole box in one pass, always.
        /// </summary>
        /// <remarks>
        /// Real vertical line flow with real feature parity to <see cref="FlowBox"/> (issue #768): floats,
        /// absolute/fixed positioning, <c>hyphens</c>, Unicode Bidi Algorithm reordering, and
        /// <c>text-align</c> are all honored now. Glyphs are painted rotated 90° regardless of
        /// <c>text-orientation</c> (the "everything rotates" interim simplification - real per-character
        /// upright/rotated splitting is a later phase), so each word's own natural (horizontal)
        /// <see cref="CssRect.Width"/>/<see cref="CssRect.Height"/> already are its inline-size/block-size;
        /// only their arrangement, not their own measurement, needs to change here. Width auto-sizing
        /// (fill-available, unaware of writing-mode) is unchanged; only auto height becomes genuinely
        /// content-driven, mirroring <see cref="CreateLineBoxes"/>'s own auto-height growth. A nested inline
        /// box reserves its inline-start/-end margin, border and padding at its true ends
        /// (<see cref="VerticalInlineBoxEvents"/>) and an atomic inline-level box is one item of its column
        /// (<see cref="LayOutVerticalAtomicInline"/>). Still scoped down: no
        /// <c>box-decoration-break: clone</c> - see the no-vertical-writing-mode-layout accepted gap. A float
        /// among the box's own inline content is placed by <see cref="CssBox.PlaceVerticalFloat"/> at the
        /// block-axis position of the column the word stream has reached (issue #796); one in its
        /// <em>block-level</em> content is placed the same way by <c>CssBox.LayoutVerticalBlockChildren</c>.
        /// </remarks>
        internal static async ValueTask CreateVerticalLineBoxes(Canvas g, CssBox blockBox)
        {
            var (used, contentDependsOnTheLength) = await FillVerticalLines(g, blockBox);
            if (used is not > 0 || !contentDependsOnTheLength) return;

            // What is a percentage of the length of the lines counted for nothing while that length followed from the content; now it is known (css-sizing-3 section 5.2.1).
            blockBox.StripInlineExtent = blockBox.FitInlineExtent(used.Value);
            await FillVerticalLines(g, blockBox);
            blockBox.StripInlineExtent = null;
        }

        /// <summary>
        /// One layout of the lines of <paramref name="blockBox"/>. Gives how long the longest of them is where nothing but them says how long the box is, and whether something in them
        /// is a percentage of that.
        /// </summary>
        private static async ValueTask<(double? Used, bool ContentDependsOnTheLength)> FillVerticalLines(Canvas g, CssBox blockBox)
        {
            RestoreWordSplits(blockBox);
            RestoreLineClampMutations(blockBox);
            blockBox.LineBoxes.Clear();

            var words = new List<CssRect>();
            var outOfFlowDescendants = new List<(CssBox Box, int WordIndex)>();
            // The thickness an empty inline element obliges the column it sits in, keyed by the index of the word that follows it
            // (the word count for one after the last word).
            var emptyInlineThickness = new Dictionary<int, double>();
            var inlineEvents = new VerticalInlineBoxEvents();
            await MeasureAndCollectWordsInDocumentOrder(g, blockBox, words, outOfFlowDescendants, emptyInlineThickness, inlineEvents);

            // The word of a replaced element laid out by itself is as high as its border box (CssBox.IsLaidOutAsItsOwnWord).
            var holdsItsOwnWord = blockBox.IsLaidOutAsItsOwnWord;
            var edgesInTheWord = holdsItsOwnWord ? blockBox.ActualPaddingTop + blockBox.ActualPaddingBottom + blockBox.ActualBorderTopWidth + blockBox.ActualBorderBottomWidth : 0;
            var edgesBelow = holdsItsOwnWord ? 0 : blockBox.ActualPaddingBottom + blockBox.ActualBorderBottomWidth;
            var clientTop = holdsItsOwnWord ? blockBox.Location.Y : blockBox.ClientTop;
            var clientLeft = blockBox.ClientLeft;
            var clientRight = blockBox.ClientRight;

            // The inline axis's own extent (physical height, for vertical-rl/vertical-lr) is what content
            // wraps against. A definite height is resolved directly from the box's own CSS Height string
            // via DefiniteContentHeight rather than IsHeightDefinite/ResolveDefiniteHeightValue - those
            // exist for a DESCENDANT's percentage resolution against this box, a different question from
            // this box's own wrap limit, and DefiniteContentHeight's own percentage basis is a pre-existing,
            // narrower approximation this change does not extend. An auto height has nothing else to
            // consult (height is resolved bottom-up), so it falls back to one full page's own depth -
            // deliberately NOT "whatever
            // remains between this box's own (document-continuous, not page-relative) ClientTop and the
            // bottom of whichever page it currently lands on": that would make an auto-height box near the
            // bottom of a page self-limit to a sliver of remaining space instead of the fresh page's worth
            // the monolithic-content mover (CssBox.PerformLayoutEpilogue) would otherwise relocate it to.
            // A position-independent fallback keeps sizing consistent regardless of where the box lands,
            // so that mover's own "does this fit here, else move to the next page" check still gets a
            // real chance to fire.
            //
            // A box laid out in a multi-column strip (CssBox.StripInlineExtent) has the strip's inline extent
            // as its definite one: it wraps against it and fills it, as a block-level box fills its column.
            var stripExtent = blockBox.StripInlineExtent;
            // A percentage of a height nothing states is auto (CSS 2.1 section 10.5).
            var heightIsAuto = stripExtent is null
                && (!CssValueParser.IsValidLength(blockBox.Height) || CssValueParser.DependsOnPercentage(blockBox.Height) && !IsHeightDefinite(blockBox));
            var wrapLimit = edgesInTheWord + (stripExtent is { } strip
                ? Math.Max(1, strip)
                : heightIsAuto
                    ? blockBox.VerticalLineRoom()
                    : Math.Max(1, DefiniteContentHeight(blockBox)));

            var frame = WritingModeFrame.ForContentBox(
                clientLeft, clientTop, clientRight, clientTop + wrapLimit, blockBox.WritingMode.Value, blockBox.Direction.Value);

            // Auto width (block axis) shrinks to the content's own extent, the direct counterpart of
            // auto height (inline axis) shrinking above - CSS Writing Modes doesn't special-case either
            // axis, so a vertical box's auto block-size shrinking to content is exactly as spec-required
            // as horizontal-tb's auto height already shrinking is (issue #761). Block-start (physical
            // Right for vertical-rl, physical Left for vertical-lr) is the edge every word position below
            // is already anchored to (frame.ToPhysical's own BlockStartIsRight branch), so it stays fixed
            // exactly the way ClientTop stays fixed for auto height, and only the block-end edge moves -
            // Location.X for vertical-rl (mirroring ActualBottom's own "move the end edge" shape flipped
            // onto the other physical axis), ActualRight for vertical-lr (identical shape to the height
            // case, just on X). Reads frame.BlockStartIsRight rather than re-deriving
            // LogicalPropertyResolver.BlockStart a second time for the same box.
            // An absolutely positioned box with both `left` and `right` fills the space between them (CSS 2.1 section 10.3.7), which GetBoxWidth resolved:
            // its content does not size it.
            var widthIsAuto = !CssValueParser.IsValidLength(blockBox.Width)
                              && !(blockBox.Position.Value is PositionMode.Absolute or PositionMode.Fixed && blockBox.Left.Value.IsValue && blockBox.Right.Value.IsValue);

            var placedFloats = new List<CssBox>();
            var bottomFloats = new List<(CssBox Box, double InlineFromBottom)>();
            var nextFloat = 0;
            var floatsInOrder = outOfFlowDescendants.Where(o => o.Box.IsFloated
                && o.Box.DerivedStyle.ActualDisplay != Keywords.None).ToList();

            // Places every float the word stream has reached by <paramref name="wordIndex"/>, at the block-axis
            // position of the column being built (or of the box's block-start, before any column exists).
            async ValueTask<bool> PlaceFloatsUpTo(int wordIndex, double atBlockOffset)
            {
                var placedAny = false;

                while (nextFloat < floatsInOrder.Count && floatsInOrder[nextFloat].WordIndex <= wordIndex)
                {
                    await CssBox.PlaceVerticalFloat(g, floatsInOrder[nextFloat].Box, frame, clientTop, atBlockOffset, bottomFloats, heightIsAuto ? null : wrapLimit);
                    placedFloats.Add(floatsInOrder[nextFloat].Box);
                    nextFloat++;
                    placedAny = true;
                }

                return placedAny;
            }

            // A word split in two (hyphenation, overflow-wrap) puts one more word in the stream, so the floats that
            // follow it in the source now follow one word further on.
            void ShiftFloatsAfter(int splitIndex)
            {
                for (var f = nextFloat; f < floatsInOrder.Count; f++)
                {
                    if (floatsInOrder[f].WordIndex > splitIndex)
                        floatsInOrder[f] = (floatsInOrder[f].Box, floatsInOrder[f].WordIndex + 1);
                }

                // Everything else keyed by word index follows the stream the same way.
                inlineEvents.Split(splitIndex);
                ShiftEmptyInlineThickness(emptyInlineThickness, splitIndex);
            }

            // The room along the column the inline boxes opening and closing at the word at <paramref name="wordIndex"/> take: the
            // physical-top side leads in a top-to-bottom column and trails in a bottom-to-top one (direction: rtl, sideways-lr).
            (double Open, double Close) InlineSpacingAt(int wordIndex)
            {
                var open = inlineEvents.EmptySpacingBefore(wordIndex);
                var close = 0d;

                foreach (var opening in inlineEvents.OpeningAt(wordIndex))
                    open += InlineAxisSpacing(opening, top: !frame.InlineStartIsBottom);

                foreach (var closing in inlineEvents.ClosingAt(wordIndex))
                    close += InlineAxisSpacing(closing, top: frame.InlineStartIsBottom);

                return (open, close);
            }

            if (words.Count == 0)
            {
                await PlaceFloatsUpTo(int.MaxValue, 0);
                blockBox.SetPendingBottomFloats(bottomFloats);

                // Nothing but floats: they stand side by side as far as there is room, and a box of the size of its content is as long as all of them.
                var (floatsAlong, longest) = (default(CssBox.FloatsAlongALine), 0d);
                if (heightIsAuto)
                {
                    foreach (var (floated, _) in floatsInOrder) longest = Math.Max(longest, floatsAlong.With(floated));
                }

                if (heightIsAuto) blockBox.ActualBottom = clientTop + Math.Min(longest, wrapLimit) + edgesBelow;
                if (widthIsAuto) ShrinkAutoWidthTo(blockBox, frame, 0, stripExtent is null && heightIsAuto ? Math.Min(longest, wrapLimit) : wrapLimit);
                await LayoutOutOfFlowDescendants(g, blockBox, outOfFlowDescendants);
                return (longest, longest > 0);
            }

            var line = new CssLineBox(blockBox);
            double inlineOffset = 0;
            double blockOffset = 0;
            double lineThickness = 0;
            var lineExtent = default(LineBoxExtent);
            var isCentral = AlignsLinesOnTheCentralBaseline(blockBox);

            // line-height-step (CSS Rhythmic Sizing 1 section 3.1) rounds a column's block-axis thickness up to a multiple of the step.
            var lineHeightStep = blockBox.DerivedStyle.ActualLineHeightStep;
            double SteppedThickness(double thickness) =>
                lineHeightStep > 0 && thickness > 0 ? Math.Ceiling(thickness / lineHeightStep - 1e-9) * lineHeightStep : thickness;
            double maxInlineExtentUsed = 0;
            var consecutiveHyphenatedColumns = 0;
            var currentColumnHyphenated = false;
            var trailingRegionalIndicatorCount = 0;
            var trailingGraphemeContext = string.Empty;
            // Where the current column's content starts along the inline axis and how far it may run: a float
            // pinned to the line-left or line-right side (physical top or bottom) takes that end of the column
            // (CSS Writing Modes 4 section 7.5), so words start after it and stop before the one on the other side.
            // The block-axis thickness the column about to start will have at least: the strut's line-height or
            // the first word's own line-box extent, whichever is larger (CSS 2.1 10.8.1). Float avoidance tests
            // this whole span, not just the column's leading edge.
            double ProspectiveColumnExtent(int wordIndex) =>
                words.Count == 0 ? blockBox.ActualLineHeight
                    : Math.Max(blockBox.ActualLineHeight, LineBoxExtentOf(words[Math.Min(wordIndex, words.Count - 1)], blockBox));

            await PlaceFloatsUpTo(0, 0);

            blockBox.HangingFirstWidth = MeasureHangingFirst(g, blockBox);

            // The room along the column the word at `wordIndex` needs when it opens one.
            double FirstWordExtentAt(int wordIndex) =>
                wordIndex >= words.Count || words[wordIndex].IsLineBreak || words[wordIndex].IsSpaces ? 0 : InlineSpacingAt(wordIndex).Open + NaturalWordSize(g, words[wordIndex]).Width;

            // The span of the column being started: what floats leave of it, less the indent of the line at its start (css-text-3 section 8.1), which alignment keeps clear of as well.
            (double StartInset, double WrapLimit, double TopInset, double BottomInset) SpanOfColumn(int wordIndex)
            {
                var indent = IndentOfColumn();

                // A column the floats beside it leave no room for its first word starts after the one that ends first, until the word fits or no float is left
                // (CSS 2.1 section 9.5, the axes swapped).
                while (true)
                {
                    var span = ComputeColumnInlineSpan(blockBox, frame, clientTop, wrapLimit, blockOffset, ProspectiveColumnExtent(wordIndex), placedFloats);
                    if (span.ToTheEndOfAFloat is not > 0.01 || span.StartInset + indent + FirstWordExtentAt(wordIndex) <= span.WrapLimit + LineFitTolerance) return WithIndent(span, indent);

                    blockOffset += span.ToTheEndOfAFloat.Value;
                }
            }

            double IndentOfColumn() => GetLineTextIndent(blockBox, isFirstLine: ReferenceEquals(line, blockBox.LineBoxes[0]), line.FollowsForcedBreak);

            (double StartInset, double WrapLimit, double TopInset, double BottomInset) WithIndent(
                (double StartInset, double WrapLimit, double TopInset, double BottomInset, double? ToTheEndOfAFloat) span, double indent)
            {
                var start = span.StartInset + indent;

                return frame.InlineStartIsBottom
                    ? (start, Math.Max(start, span.WrapLimit), span.TopInset, span.BottomInset + indent)
                    : (start, Math.Max(start, span.WrapLimit), span.TopInset + indent, span.BottomInset);
            }

            var (columnStartInset, effectiveWrapLimit, columnTopInset, columnBottomInset) = SpanOfColumn(0);
            inlineOffset = columnStartInset;
            line.VerticalTopInset = columnTopInset;
            line.VerticalBottomInset = columnBottomInset;

            // Whether blockBox's own white-space permits a column break anywhere in its content at all -
            // FlowBox's own `blockBoxPermitsWrap` counterpart (issue #841). Read once: if blockBox itself
            // is nowrap/pre, no line break is legal anywhere in its content, so the nested-nowrap-run
            // atomic-move check below (mirroring FlowBox's own wrapNoWrapBox) must never fire - it exists
            // only for a *nested* nowrap run inside otherwise-wrapping content.
            var blockBoxPermitsWrap = blockBox.WhiteSpacePermitsWrapping;

            var currentWordIndex = 0;

            // The floats at the far end of the column stand beside its words, so a box of the size of its content is long enough for both.
            double RoomOfFloatsAtTheEnd() => !heightIsAuto ? 0 : frame.InlineStartIsBottom ? columnTopInset : columnBottomInset;

            async ValueTask StartNewLine()
            {
                AlignVerticalLine(line, frame, lineExtent, SteppedThickness(lineThickness), blockOffset, isCentral);
                lineExtent = default;

                // The column about to close is being abandoned for a new one - fold whether it ended in a
                // hyphen into the running consecutive-hyphenated-columns count before that state resets.
                consecutiveHyphenatedColumns = currentColumnHyphenated ? consecutiveHyphenatedColumns + 1 : 0;
                currentColumnHyphenated = false;

                maxInlineExtentUsed = Math.Max(maxInlineExtentUsed, inlineOffset + RoomOfFloatsAtTheEnd());
                blockOffset += SteppedThickness(lineThickness);
                lineThickness = 0;
                trailingRegionalIndicatorCount = 0;
                trailingGraphemeContext = string.Empty;

                // A float the word stream reached while the closing column held words goes beside the next one,
                // placed now that this column's thickness is final: a taller word arriving mid-column could
                // otherwise have reached into a float placed against the thickness so far.
                await PlaceFloatsUpTo(currentWordIndex, blockOffset);

                // What follows a <br clear> starts after the floats it clears.
                if (line.ClosingBreak is { } closingBreak && ElementOf(closingBreak) is { } br && blockBox.EndOfTheVerticalFloatsClearedBy(br, frame, clientTop, heightIsAuto ? null : wrapLimit) is { } cleared)
                    blockOffset = Math.Max(blockOffset, cleared);

                line = new CssLineBox(blockBox) { FollowsForcedBreak = line.PrecedesForcedBreak };
                (columnStartInset, effectiveWrapLimit, columnTopInset, columnBottomInset) = SpanOfColumn(currentWordIndex);
                inlineOffset = columnStartInset;
                line.VerticalTopInset = columnTopInset;
                line.VerticalBottomInset = columnBottomInset;
            }

            // Places the floats the word stream has reached beside the words the column already holds, as far as it has the room (CSS 2.1 section 9.5.1 rule 8: as far toward block-start as
            // possible), and moves the words out of the way of one at the start of the column. The others wait for the next column.
            async ValueTask PlaceFloatsBesideTheWords(int wordIndex)
            {
                while (nextFloat < floatsInOrder.Count && floatsInOrder[nextFloat].WordIndex <= wordIndex)
                {
                    var floated = floatsInOrder[nextFloat].Box;
                    await CssBox.PlaceVerticalFloat(g, floated, frame, clientTop, blockOffset, bottomFloats, heightIsAuto ? null : wrapLimit);
                    placedFloats.Add(floated);

                    var span = WithIndent(ComputeColumnInlineSpan(blockBox, frame, clientTop, wrapLimit, blockOffset, ProspectiveColumnExtent(wordIndex), placedFloats), IndentOfColumn());
                    var shift = span.StartInset - columnStartInset;

                    if (inlineOffset + shift > span.WrapLimit + LineFitTolerance)
                    {
                        placedFloats.RemoveAt(placedFloats.Count - 1);
                        bottomFloats.RemoveAll(f => ReferenceEquals(f.Box, floated));
                        floated.VerticalFloatOccupancy = null;
                        return;
                    }

                    foreach (var placed in line.Words) placed.Top += frame.InlineStartIsBottom ? -shift : shift;

                    (columnStartInset, effectiveWrapLimit, columnTopInset, columnBottomInset) = span;
                    line.VerticalTopInset = columnTopInset;
                    line.VerticalBottomInset = columnBottomInset;
                    inlineOffset += shift;
                    nextFloat++;
                }
            }

            var pendingWordSeparator = false;
            CssBox? pendingWordSeparatorStyle = null;

            // The box whose space stands before a word when the word before it does not carry one: the word's own, whose text begins with it, or one that holds nothing else.
            // There is none before the word that opens a column, where the space was removed (css-text-3 phase II).
            CssBox? BoxOfSpaceBefore(int index) =>
                pendingWordSeparator || line.Words.TrueForAll(static w => w.IsLineBreak || IsEmptyInline(w)) ? null
                : words[index].HasSpaceBefore ? words[index].FirstLineStyle ?? words[index].OwnerBox
                : inlineEvents.SeparatorBefore(index);

            // How far along the column the words after one reach that the line may not end before; no further than a column holds.
            double GluedRunLengthAfter(int index)
            {
                var length = 0d;
                for (var next = index + 1; next < words.Count && length <= wrapLimit; next++)
                {
                    if (words[next].IsSpaces || words[next].IsLineBreak || HasOrdinaryWrapOpportunityBefore(words[next - 1], words[next])) break;

                    var (open, close) = InlineSpacingAt(next);
                    length += open + NaturalWordSize(g, words[next]).Width + close;
                }

                return length;
            }

            for (var i = 0; i < words.Count; i++)
            {
                currentWordIndex = i;

                // A float the word stream has just reached is no higher than the column being built (CSS 2.1
                // section 9.5.1 rule 6, axes swapped): at its block-axis position while the column is still empty.
                // Once words are on the column it goes beside them when the column has the room, and else waits for the next one (StartNewLine).
                if (nextFloat < floatsInOrder.Count && floatsInOrder[nextFloat].WordIndex <= i)
                {
                    if (line.Words.Count > 0)
                    {
                        await PlaceFloatsBesideTheWords(i);
                    }
                    else if (await PlaceFloatsUpTo(i, blockOffset))
                    {
                        (columnStartInset, effectiveWrapLimit, columnTopInset, columnBottomInset) = SpanOfColumn(currentWordIndex);
                        inlineOffset = columnStartInset;
                        line.VerticalTopInset = columnTopInset;
                        line.VerticalBottomInset = columnBottomInset;
                    }
                }

                var word = words[i];

                if (word.IsLineBreak)
                {
                    // A <br> can be the only word an inline box holds, or its last: the box still opens and closes on this column.
                    foreach (var opening in inlineEvents.OpeningAt(i)) opening.FirstHostingLineBox = line;
                    foreach (var closing in inlineEvents.ClosingAt(i)) closing.LastHostingLineBox = line;

                    // See CssLineBox.PrecedesForcedBreak: the column this break closes is the last one of
                    // its paragraph, so text-align-last governs it (css-text-3 §6.1/§6.3).
                    line.PrecedesForcedBreak = true;
                    line.ClosingBreak = word;
                    word.Line = line;
                    var placeOfTheBreak = frame.ToPhysical(new Rect(columnStartInset, blockOffset, 0, NaturalWordSize(g, word).Height));
                    (word.Left, word.Top, word.Width, word.Height) = (placeOfTheBreak.X, placeOfTheBreak.Y, placeOfTheBreak.Width, placeOfTheBreak.Height);

                    // A line that holds nothing but its break is as high as one of text (CSS 2.1 section 9.4.2: a preserved newline makes it a line).
                    if (emptyInlineThickness.TryGetValue(i, out var emptyBeforeTheBreak)) lineThickness = Math.Max(lineThickness, emptyBeforeTheBreak);
                    if (line.Words.TrueForAll(IsEmptyInline))
                    {
                        lineExtent = lineExtent.Union(LineBoxContributionOf(word, blockBox, pixelsPerPoint: 0, reserveDoubleOverlineReach: false, isCentral, line));
                        lineThickness = Math.Max(lineThickness, lineExtent.Height);
                        if (line.Words.Count == 0) line.ReportExistanceOf(word);
                    }

                    await StartNewLine();
                    continue;
                }

                // Re-measured fresh, never read off word.Width/Height directly: this box's own content
                // layout can run more than once (a flex/table/shrink-to-fit ancestor's provisional sizing
                // pass, a monolithic relocation to a later page) and the geometry commit below overwrites
                // word.Width/Height with the *physical* (rotated) footprint - trusting them as "natural"
                // on a second entry would compound that rotation instead of redoing it from source.
                var (naturalWidth, naturalHeight) = NaturalWordSize(g, word);
                var wordRectInline = naturalWidth; // the word's own glyph footprint, no trailing space
                var wordAdvance = naturalWidth + word.ActualWordSpacing; // + spacing, what the next word's placement clears
                var wordBlock = naturalHeight; // natural line-height - the line's own cross-axis thickness
                var previousWord = LastContentWordOf(line, out var spaceBeforeEmptyInlines);
                var isGraphemeBoundary = IsGraphemeBoundaryBefore(
                    previousWord, word, trailingRegionalIndicatorCount, trailingGraphemeContext);
                var hasOrdinaryWrapBefore = HasOrdinaryWrapOpportunityBefore(
                    previousWord, word, spaceBeforeEmptyInlines, precedingRegionalIndicatorCount: trailingRegionalIndicatorCount,
                    precedingGraphemeContext: trailingGraphemeContext);

                // white-space: nowrap/pre on word's own owning box must never register as "doesn't fit" -
                // the direct counterpart of FlowBox's own `overflows` exclusion (issue #844: this exclusion
                // was missing entirely, so nowrap had no effect at all on vertical column-breaking). A
                // pre-wrap run doesn't wrap on its own trailing whitespace either, mirroring FlowBox's
                // identical carve-out.
                var permitsOverflowWrap = word.OwnerBox.WhiteSpacePermitsWrapping
                                           && (!word.OwnerBox.PreservedSpacesHang || !word.IsSpaces);

                // Whether word, placed at its current inlineOffset, fits this column's real usable extent
                // (effectiveWrapLimit, narrowed from the box's own wrapLimit by a floated sibling, if any) -
                // checked unconditionally, independent of column position, the same way FlowBox's own
                // `overflows` is: a word that alone is too long for even an empty column must still get a
                // real hyphenation attempt, not just an unavoidable-overflow pass-through.
                //
                // An inline box that opens at this word reserves its inline-start margin, border and padding before it, and one that
                // closes at it reserves the inline-end ones after (CSS 2.1 section 8.1; the horizontal FlowBox's leftSpacing/rightSpacing).
                // Both belong to the word's fit: a box's edge is never stranded at the end of a column away from its content.
                // The space after the word is not part of it: at the end of a column it is removed.
                var (openSpacing, closeSpacing) = InlineSpacingAt(i);
                var spaceBefore = BoxOfSpaceBefore(i) is { } spaceBox ? spaceBox.ActualWordSpacing + spaceBox.ActualLetterSpacing : 0;
                var wordDoesNotFit = permitsOverflowWrap
                    && inlineOffset + spaceBefore + openSpacing + naturalWidth + closeSpacing + RubyOverhangAtLineEnd(word, frame) > effectiveWrapLimit + LineFitTolerance;

                // hyphens:auto/manual: before giving up and wrapping the whole word, see if a cached
                // candidate break point (from CssBox.ParseToWords - either an explicit soft hyphen or an
                // automatic Hyphenator suggestion) lets a hyphenated prefix fit in the space
                // remaining in this column instead - gated by hyphenate-limit-lines/-zone exactly like
                // FlowBox's own attempt, just against this column's own local hyphenation-streak counter
                // rather than CssLineBoxCoordinates's (this method is always a single monolithic pass, so
                // there is no fragmentainer-resume state to seed that counter from, and hyphenate-limit-last
                // - defined relative to a fragmentainer break - has nothing to apply to here).
                bool HyphenatesWithin(double available)
                {
                    if (word.SuppressWrapBefore || word.HyphenationCandidates is not { Count: > 0 } ||
                        !IsWithinHyphenateLimitLines(blockBox, consecutiveHyphenatedColumns) ||
                        !IsWithinHyphenateLimitZone(blockBox, available, effectiveWrapLimit) ||
                        !TryHyphenateWord(g, word.OwnerBox, word, available, inlineOffset <= columnStartInset, out var prefixWord, out var suffixWord))
                    {
                        return false;
                    }

                    // Splices into both the owning box's own word list (the real source of truth
                    // TryRestoreHyphenationSplit later reads) and this method's own locally-flattened list,
                    // at this word's current position in each.
                    var ownerWords = word.OwnerBox.Words;
                    var ownerIndex = ownerWords.IndexOf(word);
                    if (ownerIndex >= 0)
                    {
                        ownerWords[ownerIndex] = prefixWord!;
                        ownerWords.Insert(ownerIndex + 1, suffixWord!);
                    }

                    words[i] = prefixWord!;
                    words.Insert(i + 1, suffixWord!);
                    ShiftFloatsAfter(i);

                    word = prefixWord!;
                    (naturalWidth, naturalHeight) = NaturalWordSize(g, word);
                    wordRectInline = naturalWidth;
                    wordAdvance = naturalWidth + word.ActualWordSpacing;
                    wordBlock = naturalHeight;
                    (openSpacing, closeSpacing) = InlineSpacingAt(i);

                    currentColumnHyphenated = true;
                    return true;
                }

                if (wordDoesNotFit && HyphenatesWithin(effectiveWrapLimit - inlineOffset - spaceBefore - openSpacing))
                    wordDoesNotFit = false;

                if (wordDoesNotFit && (inlineOffset <= columnStartInset || !hasOrdinaryWrapBefore) &&
                    TryOverflowWrapWord(g, word, effectiveWrapLimit - inlineOffset - spaceBefore - openSpacing, out var overflowPrefix,
                        out var overflowSuffix))
                {
                    ReplaceCollectedWordWithOverflowWrapSplit(words, i, word, overflowPrefix!, overflowSuffix!);
                    ShiftFloatsAfter(i);
                    word = overflowPrefix!;
                    (naturalWidth, naturalHeight) = NaturalWordSize(g, word);
                    wordRectInline = naturalWidth;
                    wordAdvance = naturalWidth + word.ActualWordSpacing;
                    wordBlock = naturalHeight;
                    (openSpacing, closeSpacing) = InlineSpacingAt(i);
                    wordDoesNotFit = false;
                }

                // A nested nowrap run (a box whose own white-space overrides an otherwise-wrapping
                // ancestor's, e.g. a <span style="white-space:nowrap"> inside a normally-wrapping vertical
                // block) must still be able to move to a fresh column as a whole unit if it doesn't fit -
                // the vertical counterpart of FlowBox's own wrapNoWrapBox (issue #844). Evaluated once per
                // run (entering a new owning box whose own white-space is nowrap) rather than per word, and
                // gated on blockBoxPermitsWrap: when blockBox itself is nowrap, every word already shares
                // that nowrap and permitsOverflowWrap above already suppresses the ordinary wrap check for
                // all of them, so forcing a break here too would reintroduce #841's bug on this axis.
                var entersNewNoWrapRun = blockBoxPermitsWrap
                                          && word is not CssRectAtomicInline
                                          && word.OwnerBox.IsNoWrapRun
                                          && (i == 0 || words[i - 1].OwnerBox != word.OwnerBox);

                var wrapsWholeNoWrapRun = false;
                if (entersNewNoWrapRun && inlineOffset > columnStartInset)
                {
                    // The run's own total *inline-axis* (along-the-column) extent - NaturalWordSize's
                    // Width, the same quantity wordAdvance above is built from, not Height (the cross-axis
                    // line-thickness FlowBox's own horizontal `FullWidth` has no counterpart for).
                    var runExtent = 0d;
                    foreach (var runWord in word.OwnerBox.Words)
                    {
                        var (runWidth, _) = NaturalWordSize(g, runWord);
                        runExtent += runWidth + runWord.ActualWordSpacing;
                    }

                    wrapsWholeNoWrapRun = inlineOffset + spaceBefore + runExtent > effectiveWrapLimit + LineFitTolerance;
                }

                // A fragment split from what was one word - a per-codepoint-font run, or a
                // Vertical_Orientation run - must never itself be treated as a wrap opportunity, the same
                // guard FlowBox's own wrap check already applies. inlineOffset > 0 (a real word already
                // placed in this column) avoids wrapping a column that is still empty - the same
                // unavoidable-overflow fallback FlowBox's own first-word-of-a-line case gets.
                // A word the line may end before takes with it the ones after it that the line may not end before, as in a horizontal line.
                var gluedRunDoesNotFit = !wordDoesNotFit && permitsOverflowWrap && hasOrdinaryWrapBefore && !word.IsSpaces && inlineOffset > columnStartInset
                    && GluedRunLengthAfter(i) is > 0d and var gluedRunLength
                    && inlineOffset + spaceBefore + openSpacing + wordAdvance + gluedRunLength + closeSpacing > effectiveWrapLimit + LineFitTolerance;
                var startedNewLine = inlineOffset > columnStartInset
                    && ((hasOrdinaryWrapBefore && (wordDoesNotFit || gluedRunDoesNotFit))
                        || (!hasOrdinaryWrapBefore && wordDoesNotFit
                            && isGraphemeBoundary && AllowsOverflowWrapAtBoundary(previousWord, word))
                        || (!word.SuppressWrapBefore && wrapsWholeNoWrapRun));
                if (startedNewLine)
                    await StartNewLine();

                // The rest of a hyphenated word may be longer than the next column too.
                if (startedNewLine && naturalWidth > effectiveWrapLimit - columnStartInset - openSpacing + LineFitTolerance)
                    HyphenatesWithin(effectiveWrapLimit - columnStartInset - openSpacing);

                if (startedNewLine && naturalWidth > effectiveWrapLimit - columnStartInset - openSpacing &&
                    TryOverflowWrapWord(g, word, effectiveWrapLimit - columnStartInset - openSpacing, out overflowPrefix,
                        out overflowSuffix))
                {
                    ReplaceCollectedWordWithOverflowWrapSplit(words, i, word, overflowPrefix!, overflowSuffix!);
                    ShiftFloatsAfter(i);
                    word = overflowPrefix!;
                    (naturalWidth, naturalHeight) = NaturalWordSize(g, word);
                    wordRectInline = naturalWidth;
                    wordAdvance = naturalWidth + word.ActualWordSpacing;
                    wordBlock = naturalHeight;
                    (openSpacing, closeSpacing) = InlineSpacingAt(i);
                }

                if (line.Words.TrueForAll(static w => w.IsLineBreak) && EndRubyOverhangAtLineStart(word, frame))
                {
                    (naturalWidth, naturalHeight) = NaturalWordSize(g, word);
                    wordRectInline = naturalWidth;
                    wordAdvance = naturalWidth + word.ActualWordSpacing;
                }

                // The boxes opening here begin on this column, after the space before them and the room their inline-start side takes.
                var separatorBox = BoxOfSpaceBefore(i);
                if (separatorBox is not null) inlineOffset += separatorBox.ActualWordSpacing + separatorBox.ActualLetterSpacing;
                inlineOffset += openSpacing;
                foreach (var opening in inlineEvents.OpeningAt(i)) opening.FirstHostingLineBox = line;

                var physical = frame.ToPhysical(new Rect(inlineOffset, blockOffset, wordRectInline, wordBlock));
                word.Left = physical.X;
                word.Top = physical.Y;
                word.Width = physical.Width;
                word.Height = physical.Height;

                // The vertical counterpart of FlowBox's own assignment - see
                // CssRect.PrecededByWordSeparator. Like FlowBox, never for the word
                // that opens a column: the space in front of it was removed (css-text-3 phase II), and
                // the separator still pending from the column before is not between two words of this one.
                var wordOpensTheLine = line.Words.TrueForAll(w => w.IsLineBreak);
                word.PrecededByWordSeparator = separatorBox is not null || (!wordOpensTheLine && pendingWordSeparator);
                word.FollowsASpaceBeforeItsBox = spaceBeforeEmptyInlines && !startedNewLine && !IsEmptyInline(word);
                word.WordSeparatorStyle = !word.PrecededByWordSeparator ? null : separatorBox ?? pendingWordSeparatorStyle;
                pendingWordSeparator = word.HasSpaceAfter;
                pendingWordSeparatorStyle = word.FirstLineStyle ?? word.OwnerBox;

                if (wordOpensTheLine) line.VerticalStartRoom = openSpacing;
                line.VerticalEndRoom = closeSpacing;

                line.ReportExistanceOf(word);
                (trailingRegionalIndicatorCount, trailingGraphemeContext) = UpdateTrailingTextState(
                    word, trailingRegionalIndicatorCount, trailingGraphemeContext);

                inlineOffset += wordAdvance;

                // The boxes closing here end on this column, with the room their inline-end side takes after the word.
                foreach (var closing in inlineEvents.ClosingAt(i)) closing.LastHostingLineBox = line;
                inlineOffset += closeSpacing;

                // The column's cross-axis thickness is the line box's own extent (CSS 2.1 §10.8.1), not the
                // word's glyph footprint - `wordBlock` above stays the glyph content area, because that is
                // what the word's own rectangle and its inline box's background/border area are sized from.
                // Same rule and same shared helper as FlowBox's horizontal counterpart, so a declared
                // line-height means the same thing in both writing modes; replaced content (IsImage) is
                // sized from its own box besides, exactly as it is there.
                lineExtent = lineExtent.Union(LineBoxContributionOf(word, blockBox, pixelsPerPoint: 0, reserveDoubleOverlineReach: false, isCentral, line));

                if (word.IsImage)
                {
                    var own = OwnExtentInVerticalLine(word, wordBlock, isCentral, blockBox);
                    var raised = RaisedBy(own, RaiseInVerticalLine(word, own, blockBox, isCentral));
                    if (EdgeAlignedBoxAround(word, blockBox) is { } edgeAligned) line.HoldEdgeAlignedText(edgeAligned, raised);
                    else lineExtent = lineExtent.Union(raised);
                }

                lineThickness = Math.Max(lineThickness, IncludeEdgeAlignedHeights(lineExtent, line).Height);

                // An empty inline before the word still has a line box of its own (CSS 2.1 section 9.4.2), sized from its own font
                // (section 10.8.1); it goes with the word that follows it, as FlowBox's PlaceEmptyInline does.
                if (emptyInlineThickness.TryGetValue(i, out var emptyThickness))
                    lineThickness = Math.Max(lineThickness, emptyThickness);
            }

            if (emptyInlineThickness.TryGetValue(words.Count, out var trailingEmptyThickness))
                lineThickness = Math.Max(lineThickness, trailingEmptyThickness);

            if (line.Words.Count > 0) await PlaceFloatsBesideTheWords(int.MaxValue);

            AlignVerticalLine(line, frame, lineExtent, SteppedThickness(lineThickness), blockOffset, isCentral);

            maxInlineExtentUsed = Math.Max(maxInlineExtentUsed, inlineOffset + RoomOfFloatsAtTheEnd());

            // Floats after the last word that the last column has no room for, and the ones pinned to the bottom edge, which
            // CssBox.PerformLayoutEpilogue moves there once that edge is final. Placed before the auto width
            // settles, as the ones in the loop above were, so shrinking moves them all together.
            await PlaceFloatsUpTo(int.MaxValue, blockOffset + SteppedThickness(lineThickness));
            blockBox.SetPendingBottomFloats(bottomFloats);

            // Auto height/width must settle before text-align/bidi below - both read the box's own final
            // ClientTop/ClientBottom, which ApplyHeight would otherwise not have resolved yet. This also
            // moves BubbleRectangles/AssignRectanglesToBoxes (formerly run immediately after the word loop)
            // to after settling - safe, since neither ever reads blockBox.ActualBottom/ActualRight.
            if (stripExtent is not null)
            {
                blockBox.ActualBottom = clientTop + wrapLimit + edgesBelow;
            }
            else if (heightIsAuto)
            {
                blockBox.ActualBottom = clientTop + Math.Min(maxInlineExtentUsed, wrapLimit) + edgesBelow;
            }

            if (widthIsAuto)
            {
                // blockOffset only folds in a *finished* line's own thickness (StartNewLine's job) - the
                // last line's is still sitting in lineThickness, unmoved, when the loop above ends.
                var contentBlockExtent = blockOffset + SteppedThickness(lineThickness);
                ShrinkAutoWidthTo(blockBox, frame, contentBlockExtent, stripExtent is null && heightIsAuto ? Math.Min(maxInlineExtentUsed, wrapLimit) : wrapLimit);
            }

            // The box's own real final inline-axis bottom edge - NOT blockBox.ClientBottom: for a box with
            // a definite (non-auto) height, ActualBottom (and so ClientBottom) isn't actually settled until
            // ApplyHeight runs in the layout epilogue, well after this method returns. clientTop needs no
            // equivalent care - it never moves once this method starts. Reuses the exact same formula the
            // heightIsAuto branch above just used to set ActualBottom, minus the padding/border it folds in
            // (ClientBottom is a content-box edge; clientTop already is too).
            var finalClientBottom = heightIsAuto
                ? clientTop + Math.Min(maxInlineExtentUsed, wrapLimit)
                : clientTop + wrapLimit;

            // Rebuilt against the box's now-final Client edges - frame (above) was built against
            // heightIsAuto's page-height wrap-limit fallback, which is not a real edge for the
            // logical<->physical conversions text-align/bidi need below.
            var finalFrame = WritingModeFrame.ForContentBox(blockBox.ClientLeft, clientTop,
                blockBox.ClientRight, finalClientBottom, blockBox.WritingMode.Value, blockBox.Direction.Value);

            // A direction:rtl vertical box's own natural word placement (the loop above) is anchored against
            // clientTop + wrapLimit - for an auto-height box that is only a provisional placeholder edge, not
            // this box's real final bottom. Worse, finalClientBottom (computed locally just above) is itself
            // not fully final for ANY height (auto or definite): min-height/max-height clamping
            // (CssLayoutEngine.ApplyHeight/GetBoxHeight) only runs later, in the layout epilogue, and applies
            // regardless of whether this box's own `height` is auto or an explicit length - reusing this
            // method's own local edge here would reintroduce a version of issue #778's own symptom for text
            // whenever min-height/max-height moves the box's real bottom away from that local value. So for
            // every direction:rtl vertical box, finalize is deferred to CssBox.PerformLayoutEpilogue instead
            // of running immediately - see CssBox._pendingVerticalInlineFinalize's own remarks. LTR vertical
            // is unaffected either way, since its natural placement never depends on clientBottom at all, so
            // deferring would have nothing to gain there.
            if (frame.InlineStartIsBottom)
            {
                blockBox._pendingVerticalInlineFinalize = true;
                blockBox.PendingVerticalStaticBoxes = (words, outOfFlowDescendants);
            }
            else
            {
                FinalizeVerticalLineBoxes(blockBox, finalFrame, clientTop, finalClientBottom);
                RecordVerticalStaticPositions(blockBox, words, outOfFlowDescendants, finalFrame, clientTop);
            }

            await LayoutOutOfFlowDescendants(g, blockBox, outOfFlowDescendants);

            return heightIsAuto ? (Math.Min(maxInlineExtentUsed, wrapLimit), DependsOnTheLengthOfItsLines(blockBox, words, floatsInOrder)) : (null, false);
        }

        /// <summary>Whether the indent of the text of a vertical box, or a picture, an atomic box or a float in its lines, is a percentage of how long the lines are.</summary>
        private static bool DependsOnTheLengthOfItsLines(CssBox blockBox, List<CssRect> words, List<(CssBox Box, int WordIndex)> floats)
        {
            if (blockBox.TextIndent.Contains('%')) return true;

            foreach (var word in words)
            {
                if (word.IsImage && !ReferenceEquals(word.OwnerBox, blockBox) && DependsOnIt(word.OwnerBox)) return true;
            }

            return floats.Exists(static floated => DependsOnIt(floated.Box));

            static bool DependsOnIt(CssBox box) =>
                CssValueParser.DependsOnPercentage(box.Height) || CssValueParser.DependsOnPercentage(box.MinHeight) || CssValueParser.DependsOnPercentage(box.MaxHeight)
                || box.HasPercentageInMarginOrPadding;
        }

        /// <summary>
        /// Gives each absolutely positioned box among a vertical box's inline content the static position it would have had in the flow (css-position-3 section 3.4):
        /// along the line, at the place its word was passed at - the box's top edge there - and across it, at the block-start edge of that line. A box that was
        /// block-level starts the line after what precedes it, at the start of the inline axis, as one in a horizontal flow starts the next line. Left-to-right inline
        /// flow only; a bottom-to-top one finalizes its lines later.
        /// </summary>
        /// <summary>Records the static positions of a vertical box whose lines were finalized after its out-of-flow boxes were laid out, and lays those boxes out again.</summary>
        internal static async ValueTask PlaceVerticalStaticBoxesAsync(Canvas g, CssBox blockBox, List<CssRect> words, List<(CssBox Box, int WordIndex)> outOfFlowDescendants)
        {
            RecordVerticalStaticPositions(blockBox, words, outOfFlowDescendants, WritingModeFrame.For(blockBox), blockBox.ClientTop);

            foreach (var (box, _) in outOfFlowDescendants)
            {
                if (box.InlineStaticPosition is not null && box.ParentBox is { } parent)
                    await parent.LayoutBlockChild(g, box);
            }
        }

        /// <summary>The top and bottom of the words from <paramref name="from"/> in <paramref name="step"/> direction while their level is above <paramref name="level"/>.</summary>
        private static (double Top, double Bottom) ExtentOfHigherRun(List<CssRect> words, int from, int step, byte level)
        {
            double top = double.MaxValue, bottom = double.MinValue;
            for (var i = from; i >= 0 && i < words.Count && words[i].BidiLevel > level; i += step)
            {
                top = Math.Min(top, words[i].Top);
                bottom = Math.Max(bottom, words[i].Top + words[i].Height);
            }

            return (top, bottom);
        }

        private static void RecordVerticalStaticPositions(CssBox blockBox, List<CssRect> words, List<(CssBox Box, int WordIndex)> outOfFlowDescendants, WritingModeFrame frame, double clientTop)
        {
            var lines = blockBox.LineBoxes;

            double BlockStartOf(CssLineBox line) =>
                frame.BlockStartIsRight ? line.VerticalLineEdges(true).Right : line.VerticalLineEdges(false).Left;

            CssLineBox? LineOf(CssRect? word) => word is null ? null : lines.FirstOrDefault(l => l.Words.Contains(word));

            foreach (var (box, wordIndex) in outOfFlowDescendants)
            {
                if (!box.IsAbsolutelyPositioned || box.DerivedStyle.ActualDisplay == Keywords.None || wordIndex > words.Count) continue;

                var before = wordIndex > 0 ? words[wordIndex - 1] : null;
                var after = wordIndex < words.Count ? words[wordIndex] : null;
                var beforeLine = LineOf(before);
                var line = beforeLine ?? LineOf(after);
                if (line is null || line.Words.Count == 0) continue;

                double across, along;
                var oddPlace = false;
                if (box.WasBlockLevelBeforeBlockification == true)
                {
                    // The line after what precedes the box; where nothing does, the line the box is on.
                    var index = lines.IndexOf(line);
                    var next = before is null ? line : index + 1 < lines.Count && lines[index + 1].Words.Count > 0 ? lines[index + 1] : null;
                    across = next is not null
                        ? BlockStartOf(next)
                        : frame.BlockStartIsRight ? line.VerticalLineEdges(true).Left : line.VerticalLineEdges(false).Right;
                    // The start of the inline axis: the top, or the bottom in a bottom-to-top flow, where the box starts from its bottom edge.
                    oddPlace = frame.InlineStartIsBottom;
                    along = frame.InlineStartIsBottom ? blockBox.ClientBottom : clientTop;
                }
                else
                {
                    across = BlockStartOf(line);

                    // The place's own bidi level: between two words of one direction that direction, otherwise the flow's. A box starts there in the direction that level
                    // runs, so an odd (bottom-to-top) level has its bottom edge on the logical end of the word before it, which is that word's top.
                    var beforeLevel = before?.BidiLevel;
                    var afterLevel = after?.BidiLevel;
                    var level = beforeLevel is { } b && afterLevel is { } a && b % 2 == a % 2 ? Math.Min(b, a) : (frame.InlineStartIsBottom ? 1 : 0);
                    oddPlace = level % 2 == 1;

                    // Next to a run of a higher level than the place's own, the place is a run of its own beside it: after it in reading order, that is above it at an odd
                    // level (the column reads from the bottom) and below it at an even one; before it, the other way round (the same rule as in a horizontal line).
                    var lineWords = line.Words;
                    if (before is not null && before.BidiLevel > level)
                    {
                        var (runTop, runBottom) = ExtentOfHigherRun(lineWords, lineWords.IndexOf(before), -1, (byte)level);
                        along = oddPlace ? runTop : runBottom;
                    }
                    else if (after is not null && after.BidiLevel > level)
                    {
                        var (runTop, runBottom) = ExtentOfHigherRun(lineWords, lineWords.IndexOf(after), 1, (byte)level);
                        along = oddPlace ? runBottom : runTop;
                    }
                    else
                    {
                        along = before is null
                            ? (oddPlace ? after!.Top + after.Height : after!.Top)
                            : before.BidiLevel % 2 == 1 ? before.Top : before.Top + before.Height + (before.HasSpaceAfter ? before.OwnerBox.ActualWordSpacing : 0);
                    }
                }

                box.InlineStaticPosition = (across, along);
                box.InlineStaticPlaceIsRtl = oddPlace;
            }
        }

        private static void ReplaceCollectedWordWithOverflowWrapSplit(List<CssRect> collectedWords, int index,
            CssRect original, CssRectWord prefix, CssRectWord suffix)
        {
            var ownerWords = original.OwnerBox.Words;
            var ownerIndex = ownerWords.IndexOf(original);
            if (ownerIndex >= 0)
            {
                ownerWords[ownerIndex] = prefix;
                ownerWords.Insert(ownerIndex + 1, suffix);
            }

            collectedWords[index] = prefix;
            collectedWords.Insert(index + 1, suffix);
        }

        /// <summary>
        /// The per-column text-align/bidi finalize pass for <see cref="CreateVerticalLineBoxes"/>'s own line
        /// boxes, against the box's real final inline-axis edges. Takes <paramref name="finalFrame"/>/
        /// <paramref name="clientTop"/>/<paramref name="clientBottom"/> as parameters rather than reading them
        /// live off <paramref name="blockBox"/> - the immediate call site (a definite-height box, or an
        /// auto-height LTR vertical one) still needs its own locally-computed edges, since
        /// <paramref name="blockBox"/>'s own <c>ClientBottom</c> is not genuinely final until
        /// <c>ApplyHeight</c> runs in the layout epilogue; only the deferred call site
        /// (<see cref="CssBox.PerformLayoutEpilogue"/>, after <c>ApplyHeight</c> has run) can safely pass the
        /// box's own live Client edges.
        /// </summary>
        internal static void FinalizeVerticalLineBoxes(CssBox blockBox, WritingModeFrame finalFrame,
            double clientTop, double clientBottom)
        {
            for (var i = 0; i < blockBox.LineBoxes.Count; i++)
            {
                var lineBox = blockBox.LineBoxes[i];
                var isLastColumn = i == blockBox.LineBoxes.Count - 1;

                // text-align before bidi, for the same reason FinalizeLineBoxes orders them this way for
                // horizontal flow: alignment establishes the column's own outer span, and bidi only ever
                // reflects positions within that span - it never moves the span's own edges.
                //
                // The column's own span, not the box's: a float pinned to the physical top or bottom took that
                // end of it (VerticalTopInset/VerticalBottomInset), and alignment is within what is left.
                var spanTop = clientTop + lineBox.VerticalTopInset;
                var spanBottom = clientBottom - lineBox.VerticalBottomInset;
                ApplyVerticalTextAlignment(lineBox, finalFrame, isLastColumn, spanTop, spanBottom);
                ApplyVerticalBidiReordering(lineBox, finalFrame, spanTop, spanBottom);

                PlaceAtomicInlines(lineBox);
                BubbleRectangles(blockBox, lineBox);
                RegisterAtomicInlineRectangles(blockBox, lineBox);
                lineBox.AssignRectanglesToBoxes();

                if (lineBox.ClosingBreak is not { } closingBreak || ReferenceEquals(closingBreak, lineBox.Words[0])) continue;

                var (contentTop, contentBottom) = GetColumnContentExtent(lineBox, finalFrame);
                closingBreak.Top = finalFrame.InlineStartIsBottom ? contentTop : contentBottom;
            }
        }

        /// <summary>
        /// The inline-axis span a column starting at block-axis position <paramref name="blockOffset"/> can
        /// actually use: where its content starts (the room a float pinned to the physical top or bottom takes at
        /// the column's inline-start end) and how far it may run (<paramref name="wrapLimit"/>, less what a float
        /// takes at the other end). Both come from the floated siblings found via
        /// <see cref="DomUtils.GetVerticalFloatInsets"/>. Computed once per column (called from <c>StartNewLine</c>,
        /// not per word) since a column's own block-axis position, unlike a horizontal line's right-float wrap
        /// boundary, never changes mid-column.
        /// </summary>
        /// <returns>the span, the insets it was made from, and how far along the block axis the first of the floats beside the column ends (null when none is)</returns>
        private static (double StartInset, double WrapLimit, double TopInset, double BottomInset, double? ToTheEndOfAFloat) ComputeColumnInlineSpan(
            CssBox blockBox, WritingModeFrame frame,
            double clientTop, double wrapLimit, double blockOffset, double columnExtent, List<CssBox>? ownFloats = null)
        {
            var columnBlockAxisPoint = frame.ToPhysical(0, blockOffset).X;

            // The same provisional bottom edge frame itself was built from (clientTop + wrapLimit), not
            // blockBox.ClientBottom - which, for an auto-height box, is not yet resolved at this point.
            var (topInset, bottomInset, nearestEnd) = DomUtils.GetVerticalFloatInsets(
                blockBox, columnBlockAxisPoint, frame.BlockStartIsRight, clientTop, clientTop + wrapLimit, columnExtent);

            // Floats this box's own inline flow placed are its children, which the scan of preceding siblings
            // does not reach.
            if (ownFloats is not null)
            {
                foreach (var own in ownFloats)
                {
                    if (own.VerticalFloatOccupancy is not { } reach) continue;

                    if (DomUtils.VerticalFloatCoversBlockPoint(own, columnBlockAxisPoint, frame.BlockStartIsRight, columnExtent))
                    {
                        reach.GrowInsets(clientTop, clientTop + wrapLimit, ref topInset, ref bottomInset);
                        nearestEnd = DomUtils.NearerVerticalFloatEnd(own, frame.BlockStartIsRight, nearestEnd);
                    }
                }
            }

            // The line-left float (physical top) is at the column's start when inline-start is the top and at
            // its end when inline-start is the bottom, and the reverse for the line-right one.
            var (startInset, endInset) = frame.InlineStartIsBottom ? (bottomInset, topInset) : (topInset, bottomInset);

            // A float covering the whole column leaves no usable extent, but a column still holds one word.
            return (startInset, Math.Max(startInset, wrapLimit - endInset), topInset, bottomInset, nearestEnd is { } end ? Math.Abs(end - columnBlockAxisPoint) : null);
        }

        /// <summary>
        /// Shrinks <paramref name="blockBox"/>'s auto width to <paramref name="contentBlockExtent"/> (the
        /// content's own block-axis extent under a vertical writing mode - see the caller's own remarks on
        /// why block-start stays fixed and only the block-end edge moves). Reuses <paramref name="frame"/>'s
        /// own <see cref="WritingModeFrame.ToPhysical(double, double)"/>/<see cref="WritingModeFrame.BlockStartIsRight"/>
        /// rather than re-deriving the rl/lr edge arithmetic a second time - the exact edge every word
        /// position was already placed against. <see cref="CssBox.ActualRight"/> is a <em>written</em>
        /// property whose getter is <c>Location.X + Size.Width</c> - moving <see cref="CssBox.Location"/>
        /// alone (the vertical-rl branch) would silently drag ActualRight along with it, since Size.Width
        /// doesn't change on its own, so the true (pre-shrink) right edge has to be captured and re-applied
        /// *after* Location moves, which re-derives Size.Width against the new Location.X through the
        /// normal setter rather than leaving it stale.
        /// </summary>
        /// <remarks>
        /// Internal rather than private: <see cref="CssBox.LayoutVerticalBlockChildren"/> reuses this
        /// directly for its own auto-width shrink (issue #760) rather than duplicating the
        /// <see cref="WritingModeFrame.BlockStartIsRight"/>-vs-<c>Location.X</c> subtlety above.
        /// <para>
        /// For an absolutely/fixed-positioned box under <c>vertical-rl</c>, <c>Location.X</c> is not a
        /// block-start edge free to move - it was already set by <see cref="CssBox.CommitBlockChildOffset"/>
        /// from the box's own CSS <c>left</c> offset before this box's own content layout ran, so the
        /// vertical-rl branch below pins <c>Location.X</c> and shifts the already-laid-out content instead
        /// (issue #798), via <see cref="CssBox.OffsetContentLeft"/>. This deliberately checks
        /// <c>Position.Value</c> rather than the broader <see cref="CssBox.IsOutOfFlow"/> (which also
        /// covers floats): a float reaches <see cref="CssBox.CommitBlockChildOffset"/>'s flow-stacking
        /// branch instead, so its <c>Location.X</c> is a computed avoidance position, not a CSS offset -
        /// exactly as free to move as an ordinary in-flow box's, and correctly takes the ordinary branch
        /// below.
        /// </para>
        /// </remarks>
        /// <param name="blockBox">the box of vertical text</param>
        /// <param name="frame">the frame its content was laid out in</param>
        /// <param name="contentBlockExtent">how far the content reaches along the block axis</param>
        /// <param name="lengthOfTheLines">how long the content box is along the lines, which a ratio makes the width of; null where the caller has asked for that itself</param>
        internal static void ShrinkAutoWidthTo(CssBox blockBox, WritingModeFrame frame, double contentBlockExtent, double? lengthOfTheLines = null)
        {
            if (DomUtils.ContainsItsFloats(blockBox) || blockBox.HasDifferentWritingModeFromParent)
                contentBlockExtent = Math.Max(contentBlockExtent, ReachOfItsFloats(blockBox, frame));

            if (lengthOfTheLines is { } length) contentBlockExtent = WidthOfVerticalTextThroughTheRatio(blockBox, contentBlockExtent, length);

            // The content-box edge the block axis has reached, in the same physical coordinate
            // ToPhysical already anchors every word to - independent of which side is block-start.
            var contentFarEdgeX = frame.ToPhysical(0, contentBlockExtent).X;

            if (frame.BlockStartIsRight && blockBox.Position.Value is PositionMode.Absolute or PositionMode.Fixed)
            {
                // Content was laid out against a placeholder block-start anchor (this box's pre-shrink
                // ActualRight) before its true extent was known, but Location.X is pinned to a CSS `left`
                // offset that must not move. ToPhysical is a pure translation for a fixed frame, so the
                // gap between where the content's block-end edge landed and where Location.X actually is
                // is a uniform shift - move the content to close it, not Location.
                var trueRight = blockBox.ActualRight;
                var contentLeftEdge = contentFarEdgeX - blockBox.ActualPaddingLeft - blockBox.ActualBorderLeftWidth;
                var delta = blockBox.Location.X - contentLeftEdge;

                if (delta != 0) blockBox.OffsetContentLeft(delta);

                blockBox.ActualRight = blockBox.Location.X + (trueRight - contentLeftEdge);
                return;
            }

            // Where the containing block's content edge was when this box was placed: its left margin was added to that, using the width
            // it had before its content shrank it.
            var placedContentLeft = blockBox.Location.X - blockBox.ActualMarginLeft;

            if (frame.BlockStartIsRight)
            {
                var trueRight = blockBox.ActualRight;
                blockBox.Location = blockBox.Location with
                {
                    X = contentFarEdgeX - blockBox.ActualPaddingLeft - blockBox.ActualBorderLeftWidth
                };
                blockBox.ActualRight = trueRight;
            }
            else
            {
                blockBox.ActualRight = contentFarEdgeX
                    + blockBox.ActualPaddingRight + blockBox.ActualBorderRightWidth;
            }

            PlaceShrunkBoxInItsContainer(blockBox, placedContentLeft);
        }

        /// <summary>
        /// How far along the block axis the floats of the formatting context of <paramref name="box"/>, a box of vertical text, reach: the box is as wide as they need, as one of horizontal
        /// text is as high (CSS 2.1 section 10.6.7). 0 when it holds none.
        /// </summary>
        private static double ReachOfItsFloats(CssBox box, WritingModeFrame frame)
        {
            var start = frame.ToPhysical(0, 0).X;
            double reach = 0;

            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsAbsolutelyPositioned || child.IsRunningPositioned) continue;

                if (child.IsFloated)
                {
                    reach = Math.Max(reach, frame.BlockStartIsRight
                        ? start - child.Location.X + child.ActualMarginLeft
                        : child.ActualRight + child.ActualMarginRight - start);
                }
                else if (child.Boxes.Count > 0 && !DomUtils.ContainsItsFloats(child) && !child.HasDifferentWritingModeFromParent)
                {
                    reach = Math.Max(reach, ReachOfItsFloats(child, frame));
                }
            }

            return reach;
        }

        /// <summary>
        /// Puts an in-flow block that <see cref="ShrinkAutoWidthTo"/> just narrowed where its margins have it in its horizontal
        /// containing block, against the width it ended with.
        /// </summary>
        /// <remarks>
        /// A vertical box's auto width is the extent of its content along the block axis, known only once that content
        /// is laid out - after the box was placed, with the margins resolved from the width it had then (the containing
        /// block's, or its <c>max-width</c>, which is why <c>margin: 0 auto</c> beside a <c>max-width</c> centred it
        /// against the clamp). Per CSS 2.1 section 10.3.3 an auto margin takes what the used width leaves of the
        /// containing block, so with the used width now settled the box is moved to where those margins put it. Without one
        /// it stands at the inline start of the containing block, on the left in left-to-right text, wherever its own lines begin.
        /// A vertical containing block, or a box that is not an ordinary in-flow block (floats, flex and
        /// grid items, positioned boxes, which have margin rules of their own), is left as placed, and so are the root and the body, whose writing mode is the page's.
        /// </remarks>
        /// <param name="box">the box that was shrunk</param>
        /// <param name="placedContentLeft">the left edge of the containing block's content box the box was placed against</param>
        private static void PlaceShrunkBoxInItsContainer(CssBox box, double placedContentLeft)
        {
            if (box.ParentBox is null || !IsInFlowBlockLevel(box) || box.IsRootOrBodyOfTheDocument) return;

            if (box.ContainingBlock is not { WritingMode.Value: Css.WritingMode.HorizontalTb } container) return;

            if (box.MovesBesideFloatsNowThatItsWidthIsKnown()) return;

            var free = ContainingContentWidth(box, box.Location.Y) - (box.ActualRight - box.Location.X);
            var marginLeft = (box.MarginLeft.Value.IsValue, box.MarginRight.Value.IsValue) switch
            {
                (false, false) => Math.Max(0, free) / 2,
                (false, true) => Math.Max(0, free - box.ActualMarginRight),
                (true, true) when container.Direction.Value == DirectionMode.Rtl => free - box.ActualMarginRight,
                _ => box.ActualMarginLeft,
            };

            var shift = placedContentLeft + marginLeft - box.Location.X;
            if (Math.Abs(shift) > 1e-6) box.OffsetLeft(shift);
        }

        /// <summary>
        /// A word's natural (horizontal, pre-rotation) size, re-derived the same way
        /// <see cref="CssBox.MeasureWordsSize"/> itself computes it - deliberately not read off
        /// <see cref="CssRect.Width"/>/<see cref="CssRect.Height"/>, which <see cref="CreateVerticalLineBoxes"/>
        /// overwrites with the word's *physical* (rotated) footprint once placed.
        /// </summary>
        internal static (double Width, double Height) NaturalWordSize(Canvas g, CssRect word)
        {
            // Cached once per word (see CssRect.NaturalSize's own remarks): both to avoid re-shaping the
            // same text on every repeated layout pass, and because an image/leader word's Width/Height -
            // read as-is below, the same as MeasureWordsSize itself does for them - are only trustworthy
            // as "natural" the first time this runs, before this box's own placement loop below has had a
            // chance to overwrite them with the physical (rotated) footprint.
            if (word.NaturalSize is { } cached) return cached;

            (double Width, double Height) natural;
            if (word.IsImage)
            {
                // A picture is not turned: along the column it is as long as it is tall.
                natural = (word.Height, word.Width);
            }
            else if (word is CssRectLeader)
            {
                natural = (word.Width, word.Height);
            }
            else if (word.CombineUpright)
            {
                // text-combine-upright: one em square cell down the column, as tall as the font across it.
                var combinedFont = CssBox.ResolveWordFont(word, word.FirstLineStyle ?? word.OwnerBox);
                natural = (combinedFont.Size, combinedFont.Height);
            }
            else
            {
                // Mirrors FragmentPainter.Text.cs's PaintWords isUpright decision exactly: upright/
                // sideways force one answer for every word on the box; mixed (the default) defers to
                // the word's own per-fragment IsUprightOrientation, set at word-split time (CssBox
                // .AddWord/EmitPerCodepointFragments). Branching on word.IsUprightOrientation alone -
                // which CssBox only ever sets true under mixed orientation - would size an
                // upright-forced box's words with the rotated-run formula below while paint always
                // takes the per-character upright path for that box, reserving the wrong extent for
                // what's actually painted (the same class of layout/paint desync issue #770's
                // per-character advance fix addressed on the other axis).
                var isUpright = word.OwnerBox.EffectiveTextOrientation switch
                {
                    TextOrientation.Upright => true,
                    TextOrientation.Sideways => false,
                    _ => word.IsUprightOrientation
                };

                if (isUpright)
                {
                    // An upright run paints each character individually, stacked down the column
                    // (FragmentPainter.Text.cs's PaintUprightVerticalRun) rather than as one natural
                    // horizontal glyph run reoriented as a whole (the rotated case below) - so the
                    // down-the-column extent reserved for it here has to match what paint actually steps
                    // by. When the resolved font carries real OpenType vertical metrics (vhea/vmtx -
                    // Font.HasVerticalMetrics), that step is each character's own real vmtx advance
                    // height (issue #770). Otherwise it falls back to the font's own line height
                    // (ascender + descender), not each character's individually-measured horizontal
                    // advance width: Canvas.DrawString always renders a glyph across the font's full
                    // line-height span from its anchor (PdfGraphicsRenderer.DrawString's
                    // PdfLineAlignment.Near branch adds cyAscent above the baseline and leaves cyDescent
                    // below it - a fixed span, independent of the specific glyph's own ink), while a
                    // codepoint's own hmtx advance width can be narrower (a real subsetted CJK font
                    // measured ~9pt advance against a ~13pt line height at the same size) - stepping by
                    // the narrower value then visibly overlapped each character with the next, and
                    // overran into whatever followed once the run finished. This fallback is the closest
                    // available per-character constant that can never under-advance for the large
                    // majority of fonts, which carry no real vertical metrics at all.
                    var styleSource = word.FirstLineStyle ?? word.OwnerBox;
                    var font = CssBox.ResolveWordFont(word, styleSource);
                    var text = word.Text ?? "";
                    double width;

                    if (font.HasVerticalMetrics)
                    {
                        width = 0;
                        foreach (var character in UprightRunCharacters(text))
                            width += font.GetVerticalAdvance(Rune.GetRuneAt(character, 0)) + styleSource.ActualLetterSpacing;
                    }
                    else
                    {
                        // A plain count, not MeasureUprightRunCharacters: the per-character advance
                        // here is a flat font.Height step, independent of each character's own measured
                        // size, so running every character through real glyph shaping here just to
                        // discard the result would be pure waste - MeasureUprightRunCharacters stays
                        // reserved for PaintUprightVerticalRun, which does need each character's own
                        // width for centering.
                        width = UprightRunCharacters(text).Count() * (font.Height + styleSource.ActualLetterSpacing);
                    }

                    // The cross-axis (column-thickness) reservation has to come from this same resolved
                    // font, not styleSource.ActualFont: PaintUprightVerticalRun centers each character
                    // using widths measured through this exact font (FragmentPainter.Text.cs resolves the
                    // identical CssBox.ResolveWordFont(word, styleSource) before calling it), and a
                    // per-codepoint fallback face (UsesPerCodepointFont) can have a materially different
                    // line height than the box's own default font. vmtx/VORG govern only the down-the-
                    // column advance above, not this cell-width sizing.
                    natural = (width, font.Height);
                }
                else
                {
                    var styleSource = word.FirstLineStyle ?? word.OwnerBox;
                    var font = CssBox.ResolveWordFont(word, styleSource);
                    // Per-word ScriptTag/JoiningForms, not the box-level ActualTextShapingFeatures alone
                    // (see ResolveWordShapingFeatures' own remarks) - a rotated (sideways) run still
                    // shapes as one horizontal glyph run before being reoriented as a whole, so it needs
                    // the same per-word script/joining-form-aware shaping request FragmentPainter.Text.cs's
                    // PaintWords resolves for the matching upright-vs-rotated paint path; measuring with
                    // only the box-level default here would under/over-reserve width for a script whose
                    // GSUB joining substitution changes glyph count or advances (e.g. Arabic-family
                    // joining), the same class of layout/paint desync issue #770's per-character advance
                    // fix addressed on the other axis.
                    var wordFeatures = styleSource.ResolveWordShapingFeatures(word);
                    var width = word.Text != "\n" ? g.MeasureString(word.Text!, font, wordFeatures).Width : 0;
                    if (word.Text != "\n" && styleSource.ActualLetterSpacing != 0)
                        width += g.CountShapedGlyphs(word.Text!, font, wordFeatures) * styleSource.ActualLetterSpacing;

                    natural = (width, styleSource.ActualFont.Height);
                }
            }

            word.NaturalSize = natural;
            return natural;
        }

        /// <summary>
        /// Measures each character of an upright vertical-writing-mode run individually, each being what a reader takes for one, such as a letter with its accents - the single
        /// shared basis both this file's own <see cref="NaturalWordSize"/> and
        /// <see cref="Paint.FragmentPainter.PaintUprightVerticalRun">FragmentPainter.PaintUprightVerticalRun</see>
        /// iterate to agree on the run's character sequence and count. The down-the-column *advance*
        /// per character is not this measurement's own <c>Size.Width</c> (see <see cref="NaturalWordSize"/>'s
        /// remarks for why) - each yielded <c>Size</c> is used only for the glyph's cross-axis
        /// (column-thickness) centering, which legitimately does vary per character.
        /// The characters come in the order they are stacked in from the top: the last one of the text first where <paramref name="features"/> say that it runs right to left
        /// (<see cref="ShapeSettings.ReverseForDisplay"/>).
        /// </summary>
        internal static IEnumerable<(string Text, Rune Rune, Size Size)> MeasureUprightRunCharacters(
            Canvas g, string text, Font font, ShapeSettings? features)
        {
            var characters = UprightRunCharacters(text);
            foreach (var character in features?.ReverseForDisplay == true ? characters.Reverse() : characters)
                yield return (character, Rune.GetRuneAt(character, 0), g.MeasureString(character, font, features));
        }

        /// <summary>The characters an upright run stacks down the column (typographic character units, CSS Writing Modes 4 section 5.1): a combining mark has no cell of its own, it is drawn on its letter.</summary>
        private static IEnumerable<string> UprightRunCharacters(string text)
        {
            for (int index = 0, length; index < text.Length; index += length)
            {
                length = StringInfo.GetNextTextElementLength(text, index);
                yield return text.Substring(index, length);
            }
        }

        /// <summary>
        /// A box's own definite (non-auto) CSS <c>height</c>, resolved to a real content-height number -
        /// mirroring <see cref="GetBoxHeight"/>'s own definite-length branch (percentage-against-containing-
        /// block resolution, then the box-sizing conversion) rather than a second, independently-derived
        /// formula, then converted from that branch's border-box result down to the content height
        /// <see cref="CreateVerticalLineBoxes"/>'s wrap limit actually needs.
        /// </summary>
        internal static double DefiniteContentHeight(CssBox box)
        {
            // A block of vertical text knows how long it is before it is laid out, which its own height does not show yet.
            var basis = !box.IsAbsolutelyPositioned && box.ContainingBlock.StripInlineExtent is { } alongTheLines ? alongTheLines : box.ContainingBlock.Size.Height;
            var borderBoxHeight = CssValueParser.ParseLength(box.Height, basis, box) + box.ActualBoxSizeIncludedHeight;

            return borderBoxHeight - box.ActualPaddingTop - box.ActualPaddingBottom
                - box.ActualBorderTopWidth - box.ActualBorderBottomWidth;
        }

        /// <summary>
        /// Words are parsed into placeholder <see cref="CssRect"/>s during DOM construction, but only
        /// measured (given a real <see cref="CssRect.Width"/>/<see cref="CssRect.Height"/>) lazily, once
        /// per box, just before use - the same on-demand measurement <see cref="FlowBox"/> itself performs
        /// per child as it recurses (see its own <c>await b.MeasureWordsSize(g)</c> call), since a block
        /// box's own <see cref="CssBox.MeasureWordsSize"/> call in its prologue only measures its own
        /// direct words, not its descendants'.
        /// </summary>
        private static async ValueTask MeasureAndCollectWordsInDocumentOrder(Canvas g, CssBox box,
            List<CssRect> words, List<(CssBox Box, int WordIndex)> outOfFlowDescendants,
            Dictionary<int, double>? emptyInlineThickness = null, VerticalInlineBoxEvents? inlineEvents = null)
        {
            if (box.Words.Count > 0)
            {
                box.RectanglesReset();
                await box.MeasureWordsSize(g);
                words.AddRange(box.Words);
            }

            foreach (var child in box.Boxes)
            {
                // A floated or absolutely/fixed-positioned descendant establishes its own formatting/
                // positioning context (CSS2.1 §9.7/§10.1) - its whole subtree is excluded from this box's
                // own word stream, not recursed into at all, and laid out separately once this box's own
                // auto sizing has settled (LayoutOutOfFlowDescendants, called from CreateVerticalLineBoxes's
                // own tail) rather than here, since a same-box positioned ancestor must not resolve its
                // offsets against this box's not-yet-final ClientLeft/Top/Width/Height.
                //
                // Reached by real content: DomParser leaves a float (#1038) or an absolutely positioned box
                // (#1299) among the inline content it sits in rather than splitting that content around it,
                // so one can be a descendant of a box this method is called on. Folding its words into the
                // column flow would place its content inline.
                if (CssBox.IsOutsideMarker(child)) continue;

                // A list item's own marker gets the word of its shape or image only where it is measured.
                if (child is CssBoxMarker && child.Words.Count == 0) await child.MeasureWordsSize(g);

                if (child.IsOutOfFlow)
                {
                    // Where in the word stream it sits, for a float: it is placed at the block-axis position
                    // the column flow has reached by then (CSS 2.1 section 9.5.1 rule 6, axes swapped).
                    outOfFlowDescendants.Add((child, words.Count));
                    child.ResetVerticalFloatOccupancy();
                    continue;
                }

                // An empty inline element puts no word in the stream, but it generates an inline box all the same: its thickness is noted
                // against the word that follows it.
                if (emptyInlineThickness is not null && child.DerivedStyle.ActualDisplay == Keywords.Inline && ContributesNothing(child))
                {
                    var extent = HalfLeadingExtentWithDecoration(child, g.PixelsPerPoint);
                    for (var inline = child.ParentBox;
                         inline is not null && inline.DerivedStyle.ActualDisplay == Keywords.Inline;
                         inline = inline.ParentBox)
                    {
                        extent = extent.Union(HalfLeadingExtentWithDecoration(inline, g.PixelsPerPoint));
                    }

                    var thickness = extent.AboveBaseline + extent.BelowBaseline;
                    emptyInlineThickness[words.Count] = emptyInlineThickness.TryGetValue(words.Count, out var held) ? Math.Max(held, thickness) : thickness;

                    // An empty inline box's inline-axis margin, border and padding still occupy room (CSS 2.1 section 8.1): both its sides.
                    inlineEvents?.AddEmptySpacing(words.Count, InlineAxisSpacing(child, top: true) + InlineAxisSpacing(child, top: false));
                    continue;
                }

                // An inline box that holds nothing but white space ("<b>a</b> <i>b</i>") puts no word in the stream, and neither word beside it carries the space.
                if (inlineEvents is not null && child.IsInline && child.Boxes.Count == 0 && child.Words.Count == 0 && child.Text is { Length: > 0 } space && string.IsNullOrWhiteSpace(space))
                {
                    await child.MeasureWordsSize(g);
                    inlineEvents.SetSeparator(words.Count, child);
                    continue;
                }

                // An atomic inline-level box is one unbreakable item of the column, laid out on its own - not a run of
                // words to flow along with the text around it (css-display-3 section 2.3).
                if (inlineEvents is not null && IsAtomicInlineLevel(child))
                {
                    words.Add(await LayOutVerticalAtomicInline(g, child));
                    continue;
                }

                // A second layout puts the inline box on new lines: what it had on the first ones goes.
                child.RectanglesReset();

                var firstWordOfChild = words.Count;
                await MeasureAndCollectWordsInDocumentOrder(g, child, words, outOfFlowDescendants, emptyInlineThickness, inlineEvents);

                // The inline box opens at its first word and closes at its last: CreateVerticalLineBoxes reserves its inline-start
                // and inline-end margin, border and padding there and records which columns host its ends.
                if (inlineEvents is not null && child.DerivedStyle.ActualDisplay == Keywords.Inline)
                {
                    if (words.Count > firstWordOfChild)
                    {
                        inlineEvents.Open(firstWordOfChild, child);
                        inlineEvents.Close(words.Count - 1, child);
                    }
                }
            }
        }

        /// <summary>
        /// Where in a vertical box's flat word stream the inline boxes nested in it open and close, so that
        /// <see cref="CreateVerticalLineBoxes"/> can reserve each box's inline-axis margin, border and padding at its
        /// true ends and tell <see cref="CssBox.FirstHostingLineBox"/>/<see cref="CssBox.LastHostingLineBox"/> which
        /// column holds them - the bookkeeping <see cref="CssLineBox.UpdateRectangle"/> needs to cover each end once.
        /// Keyed by the index of the word in the stream; <see cref="Split"/> keeps the keys true when a word becomes two.
        /// </summary>
        private sealed class VerticalInlineBoxEvents
        {
            private readonly Dictionary<int, List<CssBox>> _opens = [];
            private readonly Dictionary<int, List<CssBox>> _closes = [];

            /// <summary>Room an empty inline box (one with no word) takes before the word that follows it, keyed by that word.</summary>
            private readonly Dictionary<int, double> _empty = [];

            /// <summary>The inline boxes that hold nothing but the space between two words, keyed by the word that follows it.</summary>
            private readonly Dictionary<int, CssBox> _separators = [];

            public void Open(int wordIndex, CssBox box) => Add(_opens, wordIndex, box);

            public void Close(int wordIndex, CssBox box) => Add(_closes, wordIndex, box);

            public void AddEmptySpacing(int beforeWordIndex, double spacing) =>
                _empty[beforeWordIndex] = _empty.GetValueOrDefault(beforeWordIndex) + spacing;

            public IReadOnlyList<CssBox> OpeningAt(int wordIndex) => _opens.TryGetValue(wordIndex, out var l) ? l : [];

            public IReadOnlyList<CssBox> ClosingAt(int wordIndex) => _closes.TryGetValue(wordIndex, out var l) ? l : [];

            public double EmptySpacingBefore(int wordIndex) => _empty.GetValueOrDefault(wordIndex);

            public void SetSeparator(int beforeWordIndex, CssBox box) => _separators.TryAdd(beforeWordIndex, box);

            public CssBox? SeparatorBefore(int wordIndex) => _separators.GetValueOrDefault(wordIndex);

            /// <summary>
            /// The word at <paramref name="index"/> was split in two (hyphenation, overflow-wrap): the boxes that opened at
            /// it still open at the first half, the ones that closed at it close at the second, and every later word moved up one.
            /// </summary>
            public void Split(int index)
            {
                ShiftAfter(_opens, index);
                ShiftAfter(_closes, index);
                ShiftAfter(_empty, index);
                ShiftAfter(_separators, index);

                if (_closes.Remove(index, out var closing)) _closes[index + 1] = closing;
            }

            private static void ShiftAfter<T>(Dictionary<int, T> map, int index)
            {
                var moved = map.Where(p => p.Key > index).OrderByDescending(p => p.Key).ToList();
                foreach (var (key, _) in moved) map.Remove(key);
                foreach (var (key, value) in moved) map[key + 1] = value;
            }

            private static void Add(Dictionary<int, List<CssBox>> map, int index, CssBox box)
            {
                if (!map.TryGetValue(index, out var list)) map[index] = list = [];
                list.Add(box);
            }
        }

        /// <summary>Whether <paramref name="box"/> is an atomic inline-level box: one that lays out as a unit of its own on its parent's line.</summary>
        private static bool IsAtomicInlineLevel(CssBox box) =>
            box.DerivedStyle.ActualDisplay is Keywords.InlineBlock or Keywords.InlineTable or Keywords.InlineFlex or Keywords.InlineGrid;

        /// <summary>
        /// Lays an atomic inline-level box out on its own for a vertical box's column flow, and returns the item that
        /// stands for it there. The box is built at a provisional position (its containing block's content corner, below
        /// and beside its margins) - where it ends up is decided by the flow, and
        /// <see cref="PlaceAtomicInlines"/> moves it there. The item's natural size is the box's margin box: its inline
        /// extent along the column is the margin box's physical height and the column thickness it asks for is the
        /// physical width, whatever writing mode the box itself uses (css-writing-modes-4 section 7.3).
        /// </summary>
        /// <param name="g">the canvas</param>
        /// <param name="atomic">the atomic inline-level box</param>
        private static async ValueTask<CssRectAtomicInline> LayOutVerticalAtomicInline(Canvas g, CssBox atomic)
        {
            // A speculative wrap may have rejected this box earlier in the same layout generation; reaching real placement is
            // what makes it fragment-visible, as FlowAtomicBlockContentChild does.
            atomic.AllowFragmentEmissionForCurrentLayout();
            atomic.ClearRectangles();
            atomic.RelativeOffsetX = 0;
            atomic.RelativeOffsetY = 0;
            if (atomic.IsRubyColumn) await LetRubyOverhang(g, atomic, vertical: true);

            var containingBlock = atomic.ContainingBlock;
            atomic.Location = new PaintPoint(
                containingBlock.ClientLeft + Math.Max(0, atomic.ActualMarginLeft),
                containingBlock.ClientTop + Math.Max(0, atomic.ActualMarginTop));
            atomic.ActualBottom = atomic.Location.Y;

            if (atomic.DerivedStyle.ActualDisplay is Keywords.InlineFlex)
            {
                // The flex engine resolves its container's own width; out-of-flow children are laid out by hand (css-flexbox-1 section 4.1).
                await CssLayoutEngineFlex.PerformLayout(g, atomic);
                await atomic.LayoutOutOfFlowChildrenDetached(g);
            }
            else
            {
                if (atomic.DerivedStyle.ActualDisplay is Keywords.InlineBlock)
                {
                    // A horizontal inline-block is shrink-to-fit (CSS 2.1 section 10.3.9). A vertical one sizes its width - its block
                    // size - from its own content, once that is laid out, so it starts from the width available to it.
                    var width = atomic.WritingMode.Value.IsVertical()
                        ? await GetBoxWidth(g, atomic, atomic.Location.Y) + atomic.ActualBoxSizeIncludedWidth
                        : await ResolveAtomicInlineBlockWidth(g, atomic, atomic.Location.Y);
                    atomic.ActualRight = atomic.Location.X + width;
                }

                await LayoutContentUnbroken(g, atomic);
                if (atomic.IsRubyColumn)
                {
                    await EvenOutVerticalRubyColumn(g, atomic);
                    ArrangeRubyColumn(atomic, line: null);
                }
            }

            // The box's own lines left one rectangle each on it; its border box is the single rectangle registered on the parent's column.
            atomic.ClearRectangles();

            var outerWidth = atomic.ActualBoxSizingWidth + atomic.ActualMarginLeft + atomic.ActualMarginRight;
            var outerHeight = atomic.ActualBoxSizingHeight + atomic.ActualMarginTop + atomic.ActualMarginBottom;

            return new CssRectAtomicInline(atomic) { NaturalSize = (outerHeight, outerWidth) };
        }

        /// <summary>
        /// Moves each atomic inline-level box of a finished column to where its item landed, once alignment and bidi
        /// reordering have settled that, and registers its border box on the column so its background and border paint.
        /// </summary>
        /// <param name="lineBox">the column</param>
        private static void PlaceAtomicInlines(CssLineBox lineBox)
        {
            foreach (var word in lineBox.Words)
            {
                if (word is not CssRectAtomicInline { OwnerBox: var atomic }) continue;

                var shiftX = word.Left + atomic.ActualMarginLeft - atomic.Location.X;
                var shiftY = word.Top + atomic.ActualMarginTop - atomic.Location.Y;

                if (Math.Abs(shiftX) > 1e-6) MoveAlongTheLine(atomic, shiftX);
                if (Math.Abs(shiftY) > 1e-6)
                {
                    atomic.OffsetTop(shiftY);
                    MoveStaticallyPlacedDescendants(atomic, atomic, shiftY, isVertical: false);
                }

                atomic.FirstHostingLineBox = lineBox;
                atomic.LastHostingLineBox = lineBox;
            }
        }

        /// <summary>
        /// Registers the border box of each atomic inline-level box on its column and widens the rectangles of the inline
        /// boxes around it, which <see cref="BubbleRectangles"/> leaves out: it has no word of its own on the column.
        /// </summary>
        /// <param name="blockBox">the vertical box holding the column</param>
        /// <param name="lineBox">the column</param>
        private static void RegisterAtomicInlineRectangles(CssBox blockBox, CssLineBox lineBox)
        {
            foreach (var word in lineBox.Words)
            {
                if (word is not CssRectAtomicInline { OwnerBox: var atomic }) continue;

                var border = new Rect(atomic.Location.X, atomic.Location.Y, atomic.ActualBoxSizingWidth, atomic.ActualBoxSizingHeight);
                lineBox.Rectangles[atomic] = border;

                if (atomic.ParentBox is { } parent && !ReferenceEquals(parent, blockBox) && parent.IsInline)
                {
                    lineBox.UpdateRectangle(parent, border.Left, border.Top, border.Right, border.Bottom);
                }
            }
        }

        /// <summary>Moves every entry keyed after <paramref name="splitIndex"/> up one, as the word stream gained a word there.</summary>
        private static void ShiftEmptyInlineThickness(Dictionary<int, double> thickness, int splitIndex)
        {
            var moved = thickness.Where(p => p.Key > splitIndex).OrderByDescending(p => p.Key).ToList();
            foreach (var (key, _) in moved) thickness.Remove(key);
            foreach (var (key, value) in moved) thickness[key + 1] = value;
        }

        /// <summary>
        /// The margin, border and padding on the physical top (<paramref name="top"/>) or bottom side of
        /// <paramref name="box"/> - what an inline box takes along a vertical box's inline axis at that end of itself. The word of a replaced element is as
        /// high as its border box, so only its margin is left.
        /// </summary>
        private static double InlineAxisSpacing(CssBox box, bool top) => box.IsLaidOutAsItsOwnWord ? top ? box.ActualMarginTop : box.ActualMarginBottom
            : top ? box.ActualMarginTop + box.ActualBorderTopWidth + box.ActualPaddingTop
            : box.ActualMarginBottom + box.ActualBorderBottomWidth + box.ActualPaddingBottom;

        /// <summary>
        /// Lays out every box <see cref="MeasureAndCollectWordsInDocumentOrder"/> pulled out of a vertical
        /// box's own word stream (a floated or absolutely/fixed-positioned inline-nested descendant) via the
        /// same general, physical-coordinate <see cref="CssBox.LayoutBlockChild"/> entry point every other
        /// out-of-flow child already uses (<see cref="CssBox.LayoutOutOfFlowChildren"/>, <see cref="CssBox.LayoutVerticalBlockChildren"/>'s
        /// own <c>IsOutOfFlow</c> branch) - reused as-is, since a float's own physical `left`/`top`/`right`/
        /// `bottom` (position:absolute/fixed) or float placement (CssLayoutEngine.FloatBox, called from
        /// CommitBlockChildOffset) needs no writing-mode awareness of its own. Called only after
        /// <paramref name="blockBox"/>'s own auto width/height have settled, so a same-box positioned
        /// ancestor resolves against final geometry.
        /// </summary>
        private static async ValueTask LayoutOutOfFlowDescendants(Canvas g, CssBox blockBox,
            List<(CssBox Box, int WordIndex)> outOfFlowDescendants)
        {
            foreach (var (child, _) in outOfFlowDescendants)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None) continue;

                // A float the column flow already placed (CreateVerticalLineBoxes) is done.
                if (child.IsFloated && child.VerticalFloatOccupancy is not null) continue;

                // A box among the inline content has its static position stated for the frame it is a child of, which is its parent, as in a horizontal flow.
                await (child.InlineStaticPosition is not null && child.ParentBox is { } parent ? parent : blockBox).LayoutBlockChild(g, child);
            }
        }

        /// <summary>
        /// Takes back the line a forced break at the very end of a block's content opened, which
        /// CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visuren.html#inline-formatting">§9.4.2</see>
        /// says is not there.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A forced line break (<see href="https://www.w3.org/TR/css-text-3/#forced-line-break">css-text-3
        /// §5.5</see>) ends the line it falls on. This engine instead closes that line and places the
        /// break's own word at the start of the next one, so a break is always <i>followed</i> by a
        /// line — including where nothing follows it in the block, and that line holds nothing.
        /// §9.4.2 is explicit about such a line: one with "no text, no preserved white space, no
        /// inline elements with non-zero margins, padding, or borders, and no other in-flow content"
        /// must "be treated as not existing for any other purpose". A <c>&lt;br&gt;</c> is not the
        /// preserved newline that section carves out. The block measured one line taller than a
        /// browser makes it, for <c>x&lt;br&gt;</c> as much as for a bare <c>&lt;br&gt;</c>.
        /// </para>
        /// <para>
        /// Only ever the last line, and only when it holds nothing but breaks: <c>a&lt;br&gt;&lt;br&gt;</c>
        /// is genuinely two lines and <c>a&lt;br&gt;&lt;br&gt;c</c> three, so each break but the final
        /// one keeps the line it opened. A line with no words at all is left alone too — that is a
        /// block with no inline content, not a break's leftover.
        /// </para>
        /// </remarks>
        private static void DropATrailingForcedBreaksOwnLine(CssBox blockBox, CssLineBoxCoordinates coordinates)
        {
            if (blockBox.LineBoxes.Count <= 1) return;

            var last = blockBox.LineBoxes[^1];

            if (last.Words.Count == 0) return;

            foreach (var word in last.Words)
            {
                if (!word.IsLineBreak) return;
            }

            // A box of its own on the line (an inline-block, an image) is in-flow content: the line is not a break's leftover.
            foreach (var hosted in last.Rectangles.Keys)
            {
                if (!ReferenceEquals(hosted, last.OwnerBox) && hosted.DerivedStyle.ActualDisplay is not (Keywords.Inline or Keywords.None))
                    return;
            }

            blockBox.LineBoxes.Remove(last);

            // The block now ends where the line it just lost began, which is the bottom of the line
            // the break actually terminated.
            // The line box's own top, not its first word's - a word sits half a leading below the line
            // it is on (CSS 2.1 §10.8.1), and reading it here made the block that much too tall.
            coordinates.MaxBottom = last.LineTop;
        }

        /// <summary>
        /// Aligns and bubbles the line boxes this pass produced, starting at
        /// <paramref name="firstLine"/>. Lines below that index were emitted into an earlier
        /// fragmentainer; re-running alignment over them would re-align and re-bubble geometry that has
        /// already been consumed, against a later pass's <c>MaxRight</c>.
        /// </summary>
        /// <param name="g">the canvas, for measuring a hung end character</param>
        /// <param name="blockBox">the block whose lines are being finalized</param>
        /// <param name="firstLine">the first line this pass produced; everything below it is already done</param>
        /// <param name="blockFinished">
        /// whether the flow reached the end of the block's content. False when it stopped at a
        /// fragmentation break, and <see cref="EndsAParagraph"/> is the one thing that has to know: a line
        /// that ends at a break is <b>not</b> the block's last line — the block continues in the next
        /// fragmentainer — so
        /// <see href="https://www.w3.org/TR/css-text-3/#text-align-property">css-text-3 §6.1</see>'s
        /// "except the last line" rule does not hand it to <c>text-align-last</c>. Reading it off the list
        /// alone justified nothing at a page boundary, because the line the pass stopped on is the last one
        /// the list holds.
        /// </param>
        private static void FinalizeLineBoxes(Canvas g, CssBox blockBox, int firstLine, bool blockFinished = true)
        {
            var hasRelativeBox = firstLine < blockBox.LineBoxes.Count && HasInlineRelativeBox(blockBox);

            for (var i = firstLine; i < blockBox.LineBoxes.Count; i++)
            {
                var lineBox = blockBox.LineBoxes[i];
                RemoveSpacesBeforeEmptyInlinesAtTheEnd(lineBox);
                ApplyLeaderFill(lineBox);
                ApplyEndHang(g, blockBox, lineBox, blockFinished);
                ApplyHorizontalAlignment(lineBox, blockFinished);
                ApplyBidiReordering(lineBox);
                BubbleRectangles(blockBox, lineBox);
                WidenAtomicInlineRectangles(lineBox);
                GrowBaselessAtomicInlineRectangles(lineBox);

                // Before the line is aligned: the leading is part of the margin box the line's extent is taken from.
                ExtendInlineBlockRectanglesToLineHeight(lineBox);
                ApplyVerticalAlignment(lineBox);
                HeightenAtomicInlineRectangles(lineBox);
                CoverAtomicLineUnits(lineBox);
                if (hasRelativeBox) ApplyInlineRelativeOffsets(blockBox, lineBox);
                ComputeInlineSplitPieces(lineBox);
                lineBox.AssignRectanglesToBoxes();
            }
        }

        /// <summary>
        /// Takes the boxes that stand on the line as a whole into the rectangles of the inline boxes around them, whose content they are: the words an inline box's rectangle is made
        /// from are none of theirs, so a link around an inline-block had no background or underline there. The height stays that of the inline box's own content area (CSS 2.1 section 10.6.1).
        /// </summary>
        private static void CoverAtomicLineUnits(CssLineBox line)
        {
            if (line.BaselineY is not { } baseline) return;

            List<CssBox>? units = null;
            foreach (var box in line.Rectangles.Keys)
            {
                if (box.ParentBox is { IsInline: true } && IsAtomicLineUnit(line, box)) (units ??= []).Add(box);
            }

            if (units is null) return;

            foreach (var unit in units)
            {
                var left = unit.Location.X - unit.ActualMarginLeft;
                var right = unit.ActualRight + unit.ActualMarginRight;
                for (var around = unit.ParentBox; around is { IsInline: true } && !ReferenceEquals(around, line.OwnerBox) && !DomUtils.IsAtomicInline(around); around = around.ParentBox)
                {
                    if (ReferenceEquals(around.FirstHostingLineBox, line)) left -= around.ActualBorderLeftWidth + around.ActualPaddingLeft;
                    if (ReferenceEquals(around.LastHostingLineBox, line)) right += around.ActualBorderRightWidth + around.ActualPaddingRight;

                    if (line.Rectangles.TryGetValue(around, out var own))
                    {
                        line.Rectangles[around] = Rect.FromLTRB(Math.Min(own.Left, left), own.Top, Math.Max(own.Right, right), own.Bottom);
                    }
                    else
                    {
                        var top = baseline - CumulativeRaiseOf(around, line.OwnerBox) - around.ActualFont.Ascent;
                        line.Rectangles[around] = Rect.FromLTRB(left, top - around.ActualPaddingTop - around.ActualBorderTopWidth,
                            right, top + around.ActualFont.Height + around.ActualPaddingBottom + around.ActualBorderBottomWidth);
                    }

                    left -= around.ActualMarginLeft;
                    right += around.ActualMarginRight;
                }
            }
        }

        /// <summary>
        /// Moves what an inline-level box with <c>position: relative</c> holds by its <c>left</c>/<c>top</c>/<c>right</c>/<c>bottom</c> offsets (CSS 2.1 section 9.4.3: a
        /// relatively positioned box is laid out in flow and then shifted, and what follows it is not affected, so the line is left as it was). Run once the line is final:
        /// its words, and the rectangles of the inline boxes and atomic inlines on it, move; an atomic inline with block-level content (laid out as a box of its own) is
        /// moved with everything in it. A block-level relatively positioned box is offset where it is placed instead (<c>CssBox.ApplyRelativeOffset</c>).
        /// </summary>
        private static void ApplyInlineRelativeOffsets(CssBox blockBox, CssLineBox line)
        {
            var offsets = new Dictionary<CssBox, (double X, double Y)>();

            (double X, double Y) OffsetOf(CssBox box)
            {
                if (offsets.TryGetValue(box, out var known)) return known;

                (double X, double Y) total = (0, 0);
                for (var current = box; current is not null && !ReferenceEquals(current, blockBox); current = current.ParentBox)
                {
                    if (current.Position.Value is PositionMode.Relative && current.IsInline && !current.IsFloated)
                    {
                        var own = CssBox.ComputeRelativeOffset(current);
                        total = (total.X + own.X, total.Y + own.Y);
                    }
                }

                offsets[box] = total;
                return total;
            }

            foreach (var word in line.Words)
            {
                var (wx, wy) = OffsetOf(word.OwnerBox);
                if (wx == 0 && wy == 0) continue;

                word.Left += wx;
                word.Top += wy;
            }

            foreach (var box in line.Rectangles.Keys.ToList())
            {
                var (dx, dy) = OffsetOf(box);
                if (dx == 0 && dy == 0) continue;

                // An atomic inline laid out as a box of its own has its content in lines of its own, which the words above do not reach.
                if (IsAtomicLineUnit(line, box))
                {
                    box.OffsetLeft(dx);
                    box.OffsetTop(dy);
                }

                var rect = line.Rectangles[box];
                line.Rectangles[box] = new Rect(rect.X + dx, rect.Y + dy, rect.Width, rect.Height);
            }
        }

        /// <summary>Whether an inline-level box under <paramref name="blockBox"/>'s own inline content, or the content of one that is laid out in the same lines, has <c>position: relative</c>.</summary>
        private static bool HasInlineRelativeBox(CssBox blockBox)
        {
            foreach (var child in blockBox.Boxes)
            {
                if (!child.IsInline || child.IsFloated) continue;
                if (child.Position.Value is PositionMode.Relative) return true;
                if (HasInlineRelativeBox(child)) return true;
            }

            return false;
        }

        /// <summary>
        /// Distributes the line's remaining width across every <c>leader()</c> item on it (css-content-3
        /// §6: shared equally when there's more than one), then shifts every later word by however much
        /// space each leader claimed - the classic "Chapter One .......... 12" table-of-contents idiom.
        /// Must run first, before <see cref="ApplyHorizontalAlignment"/>/<see cref="BubbleRectangles"/> -
        /// alignment, bidi reordering and rectangle bubbling all read final word positions, and
        /// <see cref="CssLineBox.Words"/> already aggregates every word on the line regardless of which
        /// <see cref="CssBox"/> owns it (the same aggregate <see cref="ApplyJustifyAlignment"/>/
        /// <see cref="ApplyCenterAlignment"/> already read), so this sees a <c>leader()</c> from one
        /// element and later words from a completely different sibling element with no extra plumbing -
        /// e.g. <c>&lt;a&gt;Chapter Two&lt;/a&gt;&lt;span class="fill"&gt;&lt;/span&gt;&lt;span
        /// class="page"&gt;&lt;/span&gt;</c> with the fill and page-number content declared on the two
        /// spans separately.
        /// </summary>
        /// <remarks>
        /// Shifts each word's <c>Left</c> in place rather than recomputing every word's absolute position
        /// from scratch (mirroring <see cref="ApplyJustifyAlignment"/>'s own approach, not
        /// <see cref="ApplyCenterAlignment"/>'s single-constant-<c>diff</c> one, since this shift is
        /// progressive - different amounts before/after each leader) - this preserves every other word's
        /// spacing exactly as <c>FlowBox</c> computed it (word-spacing, RTL split fragments, small-caps
        /// runs, <c>::first-line</c> overrides). <see cref="CssLineBox.Rectangles"/> needs no separate fix-
        /// up: it is only ever populated afterwards, by <see cref="BubbleRectangles"/>, which derives each
        /// box's rectangle fresh from its (now-shifted) words' own <c>Left</c>/<c>Right</c> extent.
        /// </remarks>
        private static void ApplyLeaderFill(CssLineBox lineBox)
        {
            var leaderCount = 0;
            foreach (var w in lineBox.Words)
            {
                if (w is CssRectLeader) leaderCount++;
            }

            if (leaderCount == 0) return; // fast path - leaders are rare on any given line

            var indent = GetLineTextIndent(lineBox.OwnerBox, lineBox.Equals(lineBox.OwnerBox.LineBoxes[0]), lineBox.FollowsForcedBreak);
            var availWidth = lineBox.ContentRight - lineBox.ContentLeft - indent;

            var nonLeaderWidth = 0d;
            foreach (var w in lineBox.Words)
            {
                if (w is not CssRectLeader) nonLeaderWidth += w.FullWidth;
            }

            var perLeaderWidth = Math.Max(0d, (availWidth - nonLeaderWidth) / leaderCount);

            var shift = 0d;
            foreach (var word in lineBox.Words)
            {
                if (word is CssRectLeader leader)
                {
                    leader.Left += shift;
                    leader.Width = perLeaderWidth;
                    shift += perLeaderWidth;
                }
                else if (shift != 0d)
                {
                    word.Left += shift;
                }
            }
        }

        /// <summary>
        /// Applies special vertical alignment for table-cells, and returns how far it moved the cell's
        /// content.
        /// </summary>
        /// <remarks>
        /// The distance is returned because this <b>offsets a subtree rather than assigning a
        /// position</b>, so it is neither idempotent nor self-reversing: a caller that has to take the
        /// alignment back — the table row loop, retracting a placement it decided against — can only do so
        /// by knowing what was applied. Measured before it was returned: a <c>rowspan</c> cell reached
        /// both as a <see cref="CssSpacingBox"/>'s <c>ExtendedBox</c> and as itself was aligned twice, and
        /// under the <c>vertical-align: middle</c> a <c>&lt;td&gt;</c> uses by default the second pass
        /// added a further quarter of the leftover room (24.75pt of 99pt on the fixture that found it).
        /// </remarks>
        /// <param name="g">the graphics context layout is running against</param>
        /// <param name="cell">the table cell whose content is being aligned in its box</param>
        /// <param name="isVertical">
        /// whether <paramref name="cell"/> belongs to a <c>vertical-rl</c>/<c>vertical-lr</c> table, whose
        /// row axis (what css-tables-3 aligns a cell's content along) is physical X rather than physical Y.
        /// A cell's own <c>ClientLeft</c>/<c>ClientRight</c> already describe its final, post-reflection
        /// physical position by the time this runs (table layout settles cell geometry, including the
        /// <c>vertical-rl</c> mirror pass, before ever calling this), so - unlike some other axis-aware
        /// sites in <see cref="Dom.CssLayoutEngineTable"/> - no separate "which physical edge is
        /// row-axis-start" flag is needed here: <c>top</c> stays a no-op (content already lays out from
        /// the cell's own block-start edge forward) and <c>bottom</c>/<c>middle</c> push toward
        /// <c>ClientRight</c>, uniformly for both <c>vertical-rl</c> and <c>vertical-lr</c>. Baseline
        /// alignment is not implemented for a vertical table (see <paramref name="rowBaselineOffset"/>).
        /// </param>
        /// <param name="rowBaselineOffset">
        /// the row's own baseline, as the distance from a baseline-aligned cell's border-box top
        /// (<c>cell.Location.Y</c>) to where every baseline-aligned cell in the row lines up -
        /// <see cref="Dom.CssLayoutEngineTable.LayoutBodyRow"/>'s own pre-pass over the row's
        /// <c>rowSpan == 1</c> baseline cells, via <see cref="CellBaselineInfo"/>. Null where the row
        /// has no such cell (nothing to line up against) or the table is vertical (not implemented here);
        /// either way <paramref name="cell"/>'s own <c>baseline</c> keyword then falls back to a top-like
        /// no-op, the same as before this parameter existed.
        /// </param>
        /// <param name="staysWhole">whether the row is not where it will be yet and is put there whole, so that the foot of the page it is on now says nothing</param>
        /// <returns>the distance every child of <paramref name="cell"/> was offset by, zero where none was</returns>
        public static double ApplyCellVerticalAlignment(Canvas g, CssBox cell, bool isVertical = false, double? rowBaselineOffset = null, bool staysWhole = false)
        {
            ArgumentNullException.ThrowIfNull(g);
            ArgumentNullException.ThrowIfNull(cell);

            // CSS 2.1 §17.5.3: a table cell's vertical-align only recognizes this keyword subset - a
            // length/percentage (issue #603's own grammar addition) has no meaning here and falls to the
            // same no-op default as sub/super/text-top/text-bottom/PeachBaselineMiddle already do.
            var cellKeyword = cell.CellAlignment;

            if (cellKeyword == VerticalAlignment.Baseline)
            {
                // Not implemented for a vertical table (no spec guidance worked through yet - row baselines
                // are a horizontal-tb concept in the modules this engine covers), and a no-op when the row
                // has no baseline to line up against (every cell in it either isn't rowSpan == 1 or isn't
                // baseline-aligned - LayoutBodyRow's pre-pass then has nothing to report).
                if (isVertical) return AlignCellOfAVerticalTable(cell, cellKeyword);
                if (rowBaselineOffset is not { } rowOffset) return 0d;

                var (ascent, hasInFlowContent) = CellBaselineInfo(cell);

                // css-tables-3 §7.8's "no in-flow line box" cell has nothing to shift: its own
                // "baseline" is synthesized from the bottom of its content box purely so the row can
                // grow to fit a *sibling* cell's shift (LayoutBodyRow's own pre-pass folds that into
                // rowBaselineOffset already). Moving this cell's content by the distance that virtual
                // baseline implies would also carry along any out-of-flow child placed at a static
                // position in it - and a baseline-aligned cell with nothing in flow must not do that:
                // an absolutely positioned child's static position tracks where it would have been in
                // flow, not a shift meant for text that was never there (found via
                // table-cell-baseline-static-position.html, whose own title names exactly this).
                if (!hasInFlowContent) return 0d;

                var baselineDist = rowOffset - ascent;
                if (baselineDist <= 0d) return 0d;

                // The same page-foot clamp bottom/middle get below: a baseline shift that would carry a
                // line across the band this cell's content was laid out in is capped at the room left
                // above that foot, rather than dragging the line onto no page.
                if (!staysWhole && cell.HtmlContainer is { HasRealPageGrid: true } baselineHtml)
                {
                    baselineDist = Math.Min(baselineDist, RoomAboveTheNextFoot(cell, baselineHtml));
                    if (baselineDist <= 0d) return 0d;
                }

                OffsetCellContent(cell, baselineDist, isVertical: false);
                return baselineDist;
            }

            if (isVertical) return AlignCellOfAVerticalTable(cell, cellKeyword);

            if (cellKeyword is VerticalAlignment.Top)
                return 0d;

            var cellFarEdge = cell.ClientBottom;

            // Measure over the cell's children, not the cell itself: GetMaximumBottom/GetMaximumRight's own
            // explicit-size fallback exists for a childless box with an explicit height/width, but the cell
            // always has an explicit ActualBottom/ActualRight by this point (the row just stretched it), so
            // passing the cell as startBox would clamp the measured edge to cellFarEdge and always compute
            // a zero offset whenever the cell also carries a CSS height/width (issue found via `height` +
            // `vertical-align: middle`).
            //
            // An absolutely positioned child is never measured: it is not content of the cell (CSS 2.1
            // §10.6.3). Measured, a `top: 100%` child below the text pushed that text above the cell.
            // GetMaximumBottom/GetMaximumRight skip such boxes further down the same way.
            var farEdge = cell.ClientTop;
            foreach (var b in cell.Boxes)
            {
                if (b.IsAbsolutelyPositioned) continue;

                farEdge = CssBox.GetMaximumBottom(b, farEdge);
            }

            // Never past the cell's own far edge: a cell whose `height` is declared does not grow to hold what is in it here (it does in a browser,
            // where the height is a minimum), so content that overflows it would give a negative distance and move up out of the cell.
            // The content ends where CellContentBottom says (the margin edge of the last in-flow block, floats and the cell's own lines), not where
            // the lowest word was drawn: a relative offset moves paint and not room (§9.4.3) and a negative bottom margin ends the content above its
            // box (§8.3.1). The word measure above stays the answer only where no such edge exists.
            var contentBottom = CellContentBottom(cell);
            farEdge = double.IsNegativeInfinity(contentBottom)
                ? Math.Min(farEdge, cellFarEdge)
                : Math.Max(cell.ClientTop, Math.Min(contentBottom, cellFarEdge));

            // A cell whose content runs across a page foot is fragmented, and a fragmented cell has no free room to distribute: css-tables-3 §6.1
            // gives each fragment the cell's content in turn, and the spanned rows' extent measured here includes the room a repeated header or
            // footer group takes on each page, which is not the cell's. Browsers do not centre or bottom-align a split cell either (Gecko forces
            // top alignment for one, `nsTableRowFrame::ReflowCellFrame`). Measured against that extent the content was moved down by room that
            // is not there, and the lines pushed past the strip they were laid out in were drawn on no page.
            if (!staysWhole && cell.HtmlContainer is { HasRealPageGrid: true } grid
                && farEdge > grid.PageBottomOf(grid.SlotStartingAt(cell.ClientTop)) + 0.01)
            {
                return 0d;
            }

            var dist = cellKeyword switch
            {
                VerticalAlignment.Bottom => cellFarEdge - farEdge,
                VerticalAlignment.Middle => (cellFarEdge - farEdge) / 2,
                _ => 0d
            };

            // Centring or bottom-aligning a cell in a row taller than its band must not carry a line over the
            // page foot it was laid out above: the row is laid out as one strip and each page shows a part of
            // it, so a line the alignment pushes across the foot is cut by the page and its words are drawn on
            // none (a heading's last line in a cell of a row taller than a page). The content stays closer to
            // the top by what the nearest foot leaves.
            if (!staysWhole && dist > 0d && cell.HtmlContainer is { HasRealPageGrid: true } html)
            {
                dist = Math.Min(dist, RoomAboveTheNextFoot(cell, html));
            }

            OffsetCellContent(cell, dist, isVertical: false);

            return dist;
        }

        /// <summary>
        /// Aligns the content of a cell of a vertical table in the row, whose extent is physical width: its start is the block-start side of the cell, on the right for
        /// <c>vertical-rl</c>. The content was placed while the cell was as wide as that content, so where it is now says nothing about where it belongs.
        /// </summary>
        private static double AlignCellOfAVerticalTable(CssBox cell, VerticalAlignment? alignment)
        {
            var startsAtRight = WritingModeFrame.For(cell).BlockStartIsRight;
            var (left, right) = (double.PositiveInfinity, double.NegativeInfinity);

            foreach (var b in cell.Boxes)
            {
                if (b.IsInline || b.IsRunningPositioned || b.IsOutOfFlow && !b.IsFloated || b.DerivedStyle.ActualDisplay == Keywords.None) continue;

                left = Math.Min(left, b.Location.X - b.ActualMarginLeft);
                right = Math.Max(right, b.ActualRight + b.ActualMarginRight);
            }

            foreach (var line in cell.LineBoxes)
            {
                if (line.Words.Count == 0) continue;

                var edges = line.VerticalLineEdges(startsAtRight);
                left = Math.Min(left, edges.Left);
                right = Math.Max(right, edges.Right);
            }

            if (right < left) return 0d;

            var (toLeft, toRight) = (cell.ClientLeft - left, cell.ClientRight - right);
            var (toStart, toEnd) = startsAtRight ? (toRight, toLeft) : (toLeft, toRight);

            // Content wider than the cell keeps its start, as it does in a horizontal one.
            var hasRoom = cell.ClientRight - cell.ClientLeft >= right - left;
            var dist = alignment switch
            {
                VerticalAlignment.Bottom when hasRoom => toEnd,
                VerticalAlignment.Middle when hasRoom => (toStart + toEnd) / 2,
                _ => toStart
            };

            if (Math.Abs(dist) < 0.001) return 0d;

            OffsetCellContent(cell, dist, isVertical: true);
            return dist;
        }

        /// <summary>
        /// Where <paramref name="cell"/>'s own baseline falls (<c>Ascent</c>, the distance from its
        /// border-box top - <c>cell.Location.Y</c> - down to it: the baseline of its first in-flow line
        /// box, reached through nested blocks (<see cref="FirstOwnLineBaselineOf"/>), plus its own top
        /// padding and border, folded in for free since that line's coordinate and <c>Location.Y</c> are
        /// both absolute document-space values), and whether it has one at all
        /// (<c>HasInFlowContent</c>). A cell with no in-flow line box - css-tables-3 §7.8 (an empty
        /// cell, or one holding only floated, absolutely positioned or otherwise out-of-flow content) -
        /// is treated as if its baseline were the bottom of its own content box, which for such a cell
        /// is also where its top is (so its own synthesized <c>Ascent</c> is zero too): an empty cell's
        /// baseline sits flush with its own top. <c>HasInFlowContent</c> is false exactly then - callers
        /// use it to tell a real baseline (something to actually shift) from this virtual one (nothing
        /// to shift, computed only so the row's own baseline - and so a <em>sibling</em> cell's shift -
        /// can still account for this cell's natural height).
        /// </summary>
        internal static (double Ascent, bool HasInFlowContent) CellBaselineInfo(CssBox cell)
        {
            if (FirstOwnLineBaselineOf(cell) is { } baseline) return (baseline - cell.Location.Y, true);

            var contentBottom = CellContentBottom(cell);
            var fallbackAscent = double.IsNegativeInfinity(contentBottom) ? 0d : contentBottom - cell.Location.Y;
            return (fallbackAscent, cell.Boxes.Exists(child =>
                !child.IsOutOfFlow && !child.IsRunningPositioned && child.DerivedStyle.ActualDisplay != Keywords.None && child.ActualBottom > child.Location.Y));
        }

        /// <summary>
        /// Where the content of <paramref name="cell"/> ends: the bottom margin edge of its last in-flow block-level child, the bottom of a float
        /// it holds, and the bottom of the lines it holds itself. The words' own rectangles stop short of all three: a line is taller than its text
        /// by its leading, a <c>&lt;br&gt;</c> that holds a line of its own has no word, and a margin has none, so measured from them a cell with
        /// no room to spare was thought to have some and its content was moved down by half of it.
        /// </summary>
        /// <remarks>
        /// A cell is a formatting context root, so the margins of its children do not collapse through it (CSS 2.1 §8.3.1) and the last one is
        /// inside the cell, as the margins that collapse through that child are (<see cref="CssBox.GetEffectiveBottomMargin"/>, which the height
        /// of a box that takes it from its content uses); a float it holds is inside it too (§10.6.7). Only the last in-flow child ends the flow:
        /// a margin of an earlier one that a later negative margin swallowed is not content. A box that is not in the flow is not content
        /// (§10.6.3). A relatively positioned last child is measured where it is in the flow (§9.4.3), but the words it carries are still counted
        /// through the measure this one is combined with, so its offset is not undone here.
        /// </remarks>
        private static double CellContentBottom(CssBox cell)
        {
            var lastInFlow = double.NegativeInfinity;
            var lowestFloat = double.NegativeInfinity;

            foreach (var b in cell.Boxes)
            {
                if (b.IsInline || b.IsRunningPositioned || b.DerivedStyle.ActualDisplay == Keywords.None) continue;

                if (b.IsFloated)
                {
                    lowestFloat = Math.Max(lowestFloat, b.StaticBottom + b.ActualMarginBottom);
                }
                else if (!b.IsOutOfFlow)
                {
                    lastInFlow = b.BottomWithItsMargin();
                }
            }

            var bottom = Math.Max(lastInFlow, lowestFloat);

            // The lines the cell holds itself: a line box reaches as far below its baseline as the strut and the boxes on it say, leading included
            // (CSS 2.1 §10.8.1), which its LineBottom, the lowest of its words' rectangles, does not.
            foreach (var line in cell.LineBoxes)
            {
                // The lowest word of the line is part of the line whatever the strut says: a fallback font's glyphs can reach below it. An inline-block is on its own lines as well,
                // with the whole of its border box, which is not content.
                var lowest = double.NegativeInfinity;
                foreach (var (box, rect) in line.Rectangles)
                {
                    if (!ReferenceEquals(box, cell)) lowest = Math.Max(lowest, rect.Bottom);
                }

                var lineBottom = lowest > line.LineTop ? lowest : double.NegativeInfinity;
                if (line.BaselineY is { } baseline && line.BaselineExtent is { } extent) lineBottom = Math.Max(lineBottom, baseline + extent.BelowBaseline);

                bottom = Math.Max(bottom, lineBottom);
            }

            return bottom;
        }

        /// <summary>
        /// How far every line in <paramref name="box"/>'s in-flow content can move down before one that now ends
        /// inside its page band ends below that band's foot.
        /// </summary>
        private static double RoomAboveTheNextFoot(CssBox box, HtmlContainerInt html)
        {
            var room = double.PositiveInfinity;

            void Visit(CssBox b)
            {
                foreach (var line in b.LineBoxes)
                {
                    var foot = html.PageBottomOf(html.SlotStartingAt(line.LineTop));

                    if (line.LineBottom <= foot + 0.01)
                    {
                        room = Math.Min(room, Math.Max(0d, foot - line.LineBottom));
                    }
                }

                foreach (var child in b.Boxes)
                {
                    if (!child.IsOutOfFlow) Visit(child);
                }
            }

            Visit(box);
            return room;
        }

        /// <summary>
        /// Moves the content of a block container down in the height it has to spare, where <c>align-content</c> says so (css-align-3 section 5.1.1); a <c>button</c> has its content in the
        /// middle unless it says something else. A box that goes on over the foot of a page has no height to spare, like a cell.
        /// </summary>
        internal static void AlignBlockContent(CssBox box)
        {
            if (box.AlignContent.Value == AlignContent.Normal && !box.IsButton || box.EstablishesMultiColumnContext || box.WritingMode.Value.IsVertical()
                || box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.InlineBlock or Keywords.ListItem or Keywords.TableCaption) && !box.DerivedStyle.IsFlowRoot)
            {
                return;
            }

            var bottom = CellContentBottom(box);
            if (double.IsNegativeInfinity(bottom)) return;

            var free = box.ClientBottom - bottom;
            var alignment = box.AlignContent.Value == AlignContent.Normal ? Keywords.Center : box.AlignContent.ToString();

            // Content with no room for it begins at the top: a block container aligns safely unless it is told otherwise.
            if (free < 0 && !alignment.StartsWith(Keywords.Unsafe, StringComparison.OrdinalIgnoreCase)) return;

            var dist = CssLayoutEngineFlex.ContentDistribution(alignment, free, 1, false).Start;
            if (Math.Abs(dist) < 0.001) return;

            if (box.HtmlContainer is { HasRealPageGrid: true } html)
            {
                if (bottom > html.PageBottomOf(html.SlotStartingAt(box.ClientTop)) + 0.01) return;
                if (dist > 0) dist = Math.Min(dist, RoomAboveTheNextFoot(box, html));
            }

            OffsetCellContent(box, dist, isVertical: false);
        }

        /// <summary>
        /// Moves <paramref name="cell"/>'s content along its alignment axis by <paramref name="dist"/>, the
        /// way <see cref="ApplyCellVerticalAlignment"/> aligns it: every child, and the absolutely positioned
        /// boxes that belong at a static position in that content, but not a box its containing block places
        /// on that axis. Also what undoes an alignment (<c>TableRowCursor.Retract</c>, with the distance
        /// negated), which has to move exactly the same boxes.
        /// </summary>
        /// <param name="cell">the table cell whose content moves</param>
        /// <param name="dist">the distance, positive towards the cell's far edge</param>
        /// <param name="isVertical">whether the cell's table is vertical, which makes X the alignment axis</param>
        internal static void OffsetCellContent(CssBox cell, double dist, bool isVertical)
        {
            if (dist == 0d) return;

            foreach (var b in cell.Boxes)
            {
                if (IsPlacedByItsContainingBlockAlong(b, isVertical)) continue;

                OffsetAlongCellAxis(b, dist, isVertical);
                MoveStaticallyPlacedDescendants(b, b, dist, isVertical);
            }

            // A cell whose inline content sits directly in it owns the lines its children's words are on,
            // and the cell itself is not moved, so its lines are moved here.
            if (!isVertical) cell.OffsetOwnLineBoxesTop(dist);
        }

        private static void OffsetAlongCellAxis(CssBox box, double dist, bool isVertical)
        {
            if (isVertical) box.OffsetLeft(dist);
            else box.OffsetTop(dist);
        }

        /// <summary>
        /// Moves the absolutely positioned descendants of <paramref name="box"/> that the translation rooted at
        /// <paramref name="translationRoot"/> skipped, because their containing block lies outside it, but
        /// whose offsets on the alignment axis are both `auto`.
        /// </summary>
        /// <remarks>
        /// Such a box belongs at its static position (CSS 2.1 §10.6.4), which is in the content being moved,
        /// just as for a direct child of the cell (<see cref="IsPlacedByItsContainingBlockAlong"/>). Without
        /// this, one nested in an inline - <c>&lt;td&gt;text &lt;span&gt;x&lt;span style="position:
        /// absolute"&gt;</c> - stayed at its containing block's corner while a middle-aligned cell moved the
        /// text down around it.
        /// </remarks>
        /// <param name="box">the box whose descendants are walked</param>
        /// <param name="translationRoot">the box the translation that reached <paramref name="box"/> was rooted at</param>
        /// <param name="dist">the distance the cell's content was moved by</param>
        /// <param name="isVertical">whether the cell's table is vertical, which makes X the alignment axis</param>
        private static void MoveStaticallyPlacedDescendants(CssBox box, CssBox translationRoot, double dist, bool isVertical)
        {
            foreach (var child in box.Boxes)
            {
                if (!(isVertical ? child.EscapesSidewaysTranslationOf(translationRoot) : child.EscapesTranslationOf(translationRoot)))
                {
                    MoveStaticallyPlacedDescendants(child, translationRoot, dist, isVertical);
                    continue;
                }

                // One placed by its containing block stays, and so does everything placed against it.
                if (IsPlacedByItsContainingBlockAlong(child, isVertical)) continue;

                OffsetAlongCellAxis(child, dist, isVertical);
                MoveStaticallyPlacedDescendants(child, child, dist, isVertical);
            }
        }

        /// <summary>
        /// Whether <paramref name="box"/> is absolutely positioned with an offset set on the axis a table cell
        /// aligns its content along (`top`/`bottom`, or `left`/`right` in a vertical table), so its place
        /// on that axis comes from its containing block alone.
        /// </summary>
        /// <remarks>
        /// Such a box does not move with the cell's aligned content: its containing block is the cell or
        /// something outside it, which the alignment does not move. One with both offsets `auto` belongs at
        /// its static position (CSS 2.1 §10.6.4), which is in the content and moves with it. The static
        /// position itself is not computed (#1303), so the box starts at its containing block's corner, and
        /// moving it with the content keeps it nearer where it belongs.
        /// </remarks>
        /// <param name="box">a child of the cell being aligned, or an absolutely positioned box nested in one</param>
        /// <param name="isVertical">whether the cell's table is vertical, which makes X the alignment axis</param>
        /// <returns>true to leave the box where it is</returns>
        private static bool IsPlacedByItsContainingBlockAlong(CssBox box, bool isVertical) =>
            box.IsAbsolutelyPositioned
            && (isVertical
                ? box.Left.Value.IsValue || box.Right.Value.IsValue
                : box.Top.Value.IsValue || box.Bottom.Value.IsValue);

        public static void FloatBox(CssBox box)
        {
            if (box is { Float.Value: Floating.None, Clear.Value: ClearMode.None })
            {
                return;
            }

            var writtenAt = box.Location.Y;
            PlaceFloatOrClear(box);
            if (box.IsFloated && box.EffectiveFloatSide is Floating.Left or Floating.Right) box.HtmlContainer?.NoteFloatPushedDown(box, box.Location.Y > writtenAt + 0.01);
        }

        private static void PlaceFloatOrClear(CssBox box)
        {

            var containingBox = box.ContainingBlock!;

            //Get the start x and y of the blockBox
            var startX = containingBox.ClientLeft;
            var startY = box.Location.Y;
            var flowY = startY;

            var currentBoxIdx = containingBox.IndexOfChild(box);

            switch (box.Float.Value)
            {
                case Floating.Left or Floating.Right or Floating.Inside or Floating.Outside
                    or Floating.InlineStart or Floating.InlineEnd:
                    // CSS Page Floats' inside/outside (and css-logical-1's inline-start/inline-end) resolve to an effective left/right based on which
                    // physical side of a two-page spread the float's landing page is (CssBox.EffectiveFloatSide);
                    // left/right pass through unchanged. Once resolved, every left/right code path
                    // (collision scanning, line wrapping, shrink-to-fit, "floats share the line") reads
                    // EffectiveFloatSide rather than the raw Float value, so it applies to all four the
                    // same way.
                    box.HtmlContainer?.NoteFloatColumn(box);
                    startY = NotAboveAnEarlierFloat(box, startY);

                    if (box.EffectiveFloatSide == Floating.Right) FloatBoxRight(box, containingBox, startX, startY);
                    else FloatBoxLeft(box, containingBox, startX, startY);
                    break;
                case Floating.Top or Floating.Bottom or Floating.TopBottom or Floating.Snap:
                    FloatBoxPageArea(box);
                    break;
            }

            // `clear` has no meaning for a page float (css-page-floats-3): it never wraps inline content
            // or shares a line, so there is nothing for it to clear past, and ClearBox's containing-block-
            // relative clearance would clobber the page-edge position FloatBoxPageArea just resolved with
            // nothing to re-apply it afterward (unlike left/right/inside/outside below, which handles
            // exactly that).
            if (box.Clear.Value is not ClearMode.None && !box.IsPageFloated)
            {
                // The clearance is measured from where the float would have started, not from where the placement above left it: that
                // may have sent it below blockers it clears anyway, and clearance can only ever move a box further down.
                box.Location = new PaintPoint(box.Location.X, flowY);

                ClearBox(box, currentBoxIdx, containingBox);

                // css-break-3 §5.1: clearance can carry the float several bands down, onto a
                // fragmentainer whose inline-end edge differs from the one the scan above placed it
                // against - and ClearBox rewrites Location wholesale, so a float (including inside/outside,
                // whose EffectiveFloatSide is re-resolved against the clearance's own, possibly different,
                // page) has lost its inline-end placement entirely by this point. Re-place it, once, at the
                // clearance it landed on. Bounded by construction: ClearBox itself is not re-run.
                if (box.EffectiveFloatSide == Floating.Right)
                    FloatBoxRight(box, containingBox, startX, NotAboveAnEarlierFloat(box, box.Location.Y));
                else if (box.EffectiveFloatSide == Floating.Left)
                    FloatBoxLeft(box, containingBox, startX, NotAboveAnEarlierFloat(box, box.Location.Y));
            }
        }

        /// <summary>
        /// CSS 2.1 §9.5.1 rule 5: the outer top of a float may not be higher than that of any float before it in the same formatting
        /// context. <paramref name="top"/> is the float's border-box top; the comparison is between margin edges.
        /// </summary>
        private static double NotAboveAnEarlierFloat(CssBox box, double top) =>
            Math.Max(top, DomUtils.GetLowestEarlierFloatTop(box) + box.ActualMarginTop);

        /// <summary>
        /// CSS Page Floats (<c>float: top/bottom/top-bottom/snap</c>): moves <paramref name="box"/> to the
        /// block-start/block-end edge of the page its natural (ordinary block-flow) position landed it on,
        /// once <see cref="HtmlContainerInt.ResolvePageFloatsForThisAttempt"/> has decided where that is.
        /// </summary>
        /// <remarks>
        /// This is deliberately a two-attempt convergence, the same shape <c>float: footnote</c> already
        /// uses (<c>HtmlContainerInt.ResolveFootnotesForThisAttempt</c>): which edge a box belongs on
        /// (<c>top-bottom</c>/<c>snap</c>) and how much room every page float on the same edge of the same
        /// page needs both depend on every page float's own measured height, which is only known after a
        /// full layout attempt has already run. So the <b>first</b> attempt leaves <paramref name="box"/>
        /// at the ordinary position <see cref="FloatBox"/> already resolved for it (the position it would
        /// have if <c>Float</c> were <c>none</c>) - which is exactly what
        /// <see cref="HtmlContainerInt.ResolvePageFloatsForThisAttempt"/> reads afterward to discover which
        /// page it lands on. Once that attempt records a decision in
        /// <see cref="HtmlContainerInt.PageFloatPlacements"/> and the document is laid out again, this
        /// method moves the box to its final position before its own content
        /// (<see cref="CssBox.LayoutContents"/>, which runs after <see cref="CssBox.PerformLayoutImp"/>'s
        /// placement phase) lays out - so content lays out directly at the reserved position, with no
        /// separate detached re-layout pass needed the way a footnote body's does.
        /// </remarks>
        private static void FloatBoxPageArea(CssBox box)
        {
            if (box.HtmlContainer is not { HasRealPageGrid: true } container) return;

            container.NotePageFloatColumn(box);

            if (!container.PageFloatPlacements.TryGetValue(box, out var top)) return;

            box.Location = new PaintPoint(box.Location.X, top);
            box.ActualBottom = top;
        }

        public static double GetActualMarginLeft(CssBox box, double? boxWidth = null, double? blockTop = null)
        {
            if (!box.MarginApplies) return 0;
            if (box.IsAbsolutelyPositioned) return HorizontalMarginOfPositioned(box, left: true, boxWidth, blockTop);

            var marginLeft = box.MarginLeft.Value;
            if (marginLeft.IsValue)
            {
                return CssValueParser.ParseLength(marginLeft.Value!.Value, box.MarginPercentageBasis, box);
            }

            // An auto margin of a grid item takes its share of the room in the item's area when the item is placed there, and is 0 until then.
            if (!TakesRoomWithAutoMargins(box, boxWidth)) return 0;

            // Exactly one auto margin: it takes whatever the other margin, the borders, the padding and
            // the width leave over (CSS 2.1 §10.3.3, "its used value follows from the equality"). Left at 0
            // this pinned `margin-left: auto` boxes - and so `<hr align=right>`'s mapping - to the start edge.
            if (box.MarginRight.Value.IsValue)
            {
                return ResolveSingleAutoHorizontalMargin(box, GetActualMarginRight(box, null, blockTop), blockTop, boxWidth);
            }

            if (box.DerivedStyle.ActualDisplay.StartsWith("table-", StringComparison.Ordinal) && box.DerivedStyle.ActualDisplay != Keywords.TableCaption)
            {
                return 0;
            }

            // This will be used by the table layout engine later with boxWidth provided
            if (box.DerivedStyle.ActualDisplay is Keywords.Table && boxWidth is null)
            {
                return 0;
            }

            // The table layout engine passes the resolved table width explicitly (only tables reach
            // here with a non-null boxWidth) so a `margin: … auto` table centers against that width. A table wider than its
            // containing block is over-constrained, so its auto margins are 0 (CSS 2.1 §10.3.3), not a negative margin that
            // pulls it out past the start edge: it starts at the edge and overflows at the end, as ResolveAutoHorizontalMargin
            // does for a block.
            if (boxWidth is not null)
            {
                return Math.Max(0, ContainingContentWidth(box, blockTop) - boxWidth.Value) / 2;
            }

            return ResolveAutoHorizontalMargin(box, blockTop);
        }

        /// <summary>
        /// The used <c>margin-left</c> or <c>margin-right</c> of an absolutely positioned box (CSS 2.1 section 10.3.7). A percentage refers to its containing
        /// block. An <c>auto</c> one is 0, unless <c>left</c>, <c>width</c> and <c>right</c> are all stated: then what they leave of the containing block
        /// goes to it, half to each when both are <c>auto</c>; and with nothing left the box begins at its start edge.
        /// </summary>
        /// <param name="box">the box</param>
        /// <param name="left">whether the left margin is asked for, or the right one</param>
        /// <param name="usedWidth">the width of its border box, where the caller has settled it</param>
        /// <param name="blockTop">where the box is placed, or null for its own location</param>
        private static double HorizontalMarginOfPositioned(CssBox box, bool left, double? usedWidth, double? blockTop)
        {
            var asked = (left ? box.MarginLeft : box.MarginRight).Value;
            var other = (left ? box.MarginRight : box.MarginLeft).Value;
            var bothInsets = box.Left.Value.IsValue && box.Right.Value.IsValue;

            if (!asked.IsValue && !bothInsets) return 0;

            var containingWidth = ContainingWidthOfPositioned(box, blockTop);
            if (asked.IsValue) return CssValueParser.ParseLength(asked.Value!.Value, containingWidth, box);

            var room = containingWidth
                       - CssValueParser.ParseLength(box.Left.Value.Value!.Value, containingWidth, box)
                       - CssValueParser.ParseLength(box.Right.Value.Value!.Value, containingWidth, box);
            if ((usedWidth ?? BorderWidthOfPositioned(box, room, containingWidth)) is not { } width) return 0;

            var free = room - width;
            if (other.IsValue) return free - CssValueParser.ParseLength(other.Value!.Value, containingWidth, box);
            if (free >= 0) return free / 2;

            return left == (box.ContainingBlock.Direction.Value is DirectionMode.Rtl) ? free : 0;
        }

        /// <summary>
        /// The width of the border box of an absolutely positioned box between its two insets, for its <c>auto</c> margins; null for one whose own layout
        /// has not decided it (a table, which asks again when it has).
        /// </summary>
        private static double? BorderWidthOfPositioned(CssBox box, double room, double containingWidth)
        {
            if (box.HoldsAPositionedReplacedElement) return box.ActualBoxSizingWidth;
            if (box.DerivedStyle.ActualDisplay is Keywords.Table) return null;

            // An auto width fills the room, and is left with less only by a max-width. A flex or grid container has not been sized yet when it is placed.
            var isAuto = box.Width == Keywords.Auto || string.IsNullOrEmpty(box.Width);
            if (!isAuto && !(box.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.Grid && CssValueParser.IsValidLength(box.Width)))
                return box.ActualBoxSizingWidth;

            var content = isAuto ? room - box.ActualBoxSizeIncludedWidth : CssValueParser.ParseLength(box.Width, containingWidth, box);
            if (CssValueParser.IsValidLength(box.MaxWidth)) content = Math.Min(content, CssValueParser.ParseLength(box.MaxWidth, containingWidth, box));
            if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth)) content = Math.Max(content, CssValueParser.ParseLength(box.MinWidth, containingWidth, box));

            return Math.Max(0, content) + box.ActualBoxSizeIncludedWidth;
        }

        public static double GetActualMarginRight(CssBox box, double? boxWidth = null, double? blockTop = null)
        {
            if (!box.MarginApplies) return 0;
            if (box.IsAbsolutelyPositioned) return HorizontalMarginOfPositioned(box, left: false, boxWidth, blockTop);

            var marginRight = box.MarginRight.Value;
            if (marginRight.IsValue)
            {
                return CssValueParser.ParseLength(marginRight.Value!.Value, box.MarginPercentageBasis, box);
            }

            if (!TakesRoomWithAutoMargins(box, boxWidth)) return 0;

            if (box.MarginLeft.Value.IsValue)
            {
                return ResolveSingleAutoHorizontalMargin(box, GetActualMarginLeft(box, null, blockTop), blockTop, boxWidth);
            }

            if (box.DerivedStyle.ActualDisplay.StartsWith("table-", StringComparison.Ordinal) && box.DerivedStyle.ActualDisplay != Keywords.TableCaption)
            {
                return 0;
            }

            // This will be used by the table layout engine later with boxWidth provided
            if (box.DerivedStyle.ActualDisplay is Keywords.Table && boxWidth is null)
            {
                return 0;
            }

            // The table layout engine passes the resolved table width explicitly (only tables reach
            // here with a non-null boxWidth) so a `margin: … auto` table centers against that width. A table wider than its
            // containing block is over-constrained, so its auto margins are 0 (CSS 2.1 §10.3.3), not a negative margin that
            // pulls it out past the start edge: it starts at the edge and overflows at the end, as ResolveAutoHorizontalMargin
            // does for a block.
            if (boxWidth is not null)
            {
                return Math.Max(0, ContainingContentWidth(box, blockTop) - boxWidth.Value) / 2;
            }

            return ResolveAutoHorizontalMargin(box, blockTop);
        }

        /// <summary>
        /// The used value of a horizontal <c>margin: auto</c> when <b>both</b> the left and right
        /// margins are <c>auto</c> on a non-table in-flow block (CSS 2.1 §10.3.3). Auto margins center
        /// the box only when its used width is <b>definite</b> and leaves free space in the containing
        /// block. An <c>auto</c> width <b>fills</b> the containing block, so its auto margins resolve to
        /// <c>0</c> (not centering) — this is what a <c>max-width</c>d, <c>margin: 0 auto</c> responsive
        /// wrapper needs: it fills the page when the page is narrower than the <c>max-width</c>, and
        /// only starts centering once the page grows past the <c>max-width</c> (which clamps the used
        /// width, making it definite again).
        /// </summary>
        private static double ResolveAutoHorizontalMargin(CssBox box, double? blockTop) =>
            Math.Max(0, FreeInlineSpace(box, blockTop)) / 2;

        /// <summary>
        /// The used value of a horizontal <c>margin: auto</c> when <b>exactly one</b> of the two margins is
        /// <c>auto</c> (CSS 2.1 §10.3.3): it takes everything the box's other margin, borders, padding and
        /// width leave over, which is what pushes a <c>margin-left: auto</c> box to the end edge.
        /// </summary>
        /// <param name="box">the box whose <c>auto</c> margin is being resolved</param>
        /// <param name="otherMargin">the used value of its other, non-<c>auto</c> margin</param>
        /// <param name="blockTop">the document Y the box lands at, or null for its own location</param>
        /// <param name="usedWidth">a used width the caller has already settled, or null to work one out from style</param>
        /// <remarks>
        /// Clamped at 0: an over-constrained box has no negative slack for an <c>auto</c> margin to take, and
        /// browsers resolve it to 0 rather than shifting the box. An <c>auto</c> width fills the containing
        /// block, so its slack is 0 unless a <c>max-width</c> narrows it - the same "definite" test the
        /// both-<c>auto</c> case makes.
        /// </remarks>
        private static double ResolveSingleAutoHorizontalMargin(CssBox box, double otherMargin, double? blockTop, double? usedWidth = null) =>
            Math.Max(0, FreeInlineSpace(box, blockTop, usedWidth) - otherMargin);

        /// <summary>
        /// Whether the <c>auto</c> margins of <paramref name="box"/> take the room it leaves in its containing block (CSS 2.1 section 10.3.3),
        /// which needs both a box the rule covers and a used width to subtract. Those of any other box are 0 (sections 10.3.1, 10.3.2, 10.3.5
        /// and 10.3.9), or are given their room by the container of a flex or grid item.
        /// </summary>
        /// <remarks>
        /// <see cref="IsInFlowBlockLevel"/> answers it for a box that fills its containing block, because
        /// that box's own width is already known here. A shrink-to-fit table (CSS 2.1 §17.5.2) does not fill
        /// it and has no settled width until its engine has run, so it fails that test even though the rule
        /// covers an in-flow table just the same. The engine calls back with the width it settled on, and a
        /// non-null <paramref name="usedWidth"/> is that callback. Only an in-flow table takes it: a floated or
        /// absolutely positioned table is placed by its own rules, a flex or grid item by its container, and an
        /// <c>inline-table</c> is inline-level, so its auto margins compute to 0. Applying the table engine's
        /// offset to any of those would move the table a second time.
        /// </remarks>
        private static bool TakesRoomWithAutoMargins(CssBox box, double? usedWidth) =>
            (box.ParentBox is { IsReplacedBlockWrapper: true } holder && IsInNormalFlow(holder) && !box.IsOutOfFlow)
            || IsInFlowBlockLevel(box)
            || (box.DerivedStyle.ActualDisplay is Keywords.TableCaption && IsInNormalFlow(box))
            || (usedWidth is not null && box.DerivedStyle.ActualDisplay is Keywords.Table && IsInNormalFlow(box));

        /// <summary>
        /// Whether an in-flow <c>&lt;table&gt;</c> is anchored to its containing block's <i>right</i> edge rather
        /// than its left: the containing block is <c>rtl</c> and neither horizontal margin is <c>auto</c>, so the
        /// table is over-constrained and CSS 2.1 §10.3.3 ignores <c>margin-left</c>.
        /// </summary>
        /// <remarks>
        /// The block counterpart is <c>CssBox.ResolveBlockInlineStart</c>, which cannot cover a table because its
        /// used width is not known until the table engine has settled its columns. An <c>auto</c> margin is not
        /// this case unless the table is wider than its containing block
        /// (<see cref="AnchorsOverWideTableToInlineEnd"/>): otherwise the table engine resolves a single one, or
        /// both, from the settled width. Horizontal writing modes only, as for a block.
        /// </remarks>
        /// <param name="table">the table wrapper box</param>
        internal static bool AnchorsTableToInlineEnd(CssBox table) =>
            table.DerivedStyle.ActualDisplay is Keywords.Table
            && table.ParentBox is not null
            && table.ContainingBlock is { Direction.Value: DirectionMode.Rtl, WritingMode.Value: Css.WritingMode.HorizontalTb }
            && table.MarginLeft.Value.IsValue
            && table.MarginRight.Value.IsValue
            && IsInNormalFlow(table);

        /// <summary>
        /// Whether an in-flow <c>&lt;table&gt;</c> with an <c>auto</c> horizontal margin is wider than its
        /// <c>rtl</c> containing block, which makes it over-constrained like <see cref="AnchorsTableToInlineEnd"/>:
        /// the <c>auto</c> margin is 0 (CSS 2.1 §10.3.3), so <c>margin-left</c> is the one ignored and the table
        /// hangs from the right edge, overflowing toward the start edge.
        /// </summary>
        /// <param name="table">the table wrapper box</param>
        /// <param name="usedWidth">the border-box width the table engine settled on</param>
        internal static bool AnchorsOverWideTableToInlineEnd(CssBox table, double usedWidth) =>
            table.DerivedStyle.ActualDisplay is Keywords.Table
            && table.ParentBox is not null
            && table.ContainingBlock is { Direction.Value: DirectionMode.Rtl, WritingMode.Value: Css.WritingMode.HorizontalTb }
            && (!table.MarginLeft.Value.IsValue || !table.MarginRight.Value.IsValue)
            && IsInNormalFlow(table)
            && ContainingContentWidth(table, table.Location.Y) < usedWidth;

        /// <summary>
        /// Whether <paramref name="box"/> is an ordinary in-flow, block-level box - the only kind CSS 2.1
        /// §10.3.3's margin resolution applies to as written. A float, an absolutely-positioned box, a table,
        /// a flex/grid item or an inline-level box has margin rules of its own.
        /// </summary>
        internal static bool IsInFlowBlockLevel(CssBox box) =>
            FillsContainingBlockWidth(box)
            && box.DerivedStyle.ActualDisplay is Keywords.Block or Keywords.ListItem or Keywords.Flex or Keywords.Grid;

        /// <summary>
        /// The containing block's content width that <paramref name="box"/>'s <c>auto</c> margins are resolved
        /// against when it lands at document Y <paramref name="blockTop"/> (its own <see cref="CssBox.Location"/>
        /// when omitted): the page-aware measure, so a box on a page whose content width differs from the one the
        /// containing block started on re-centres against its own page (css-break-3 §5.1). Equals
        /// <see cref="CssBox.AvailableWidth"/> wherever per-page measure does not apply.
        /// </summary>
        private static double ContainingContentWidth(CssBox box, double? blockTop) =>
            PageAwareWidthBasis(box.ContainingBlock, blockTop ?? box.Location.Y);

        /// <summary>
        /// The room left in <paramref name="box"/>'s containing block once its own border box is placed in
        /// it, ignoring its margins: the quantity <c>auto</c> margins are resolved from. Negative when the
        /// box is wider than the block, which callers clamp.
        /// </summary>
        private static double FreeInlineSpace(CssBox box, double? blockTop, double? usedWidth = null)
        {
            // A width the caller already settled (the table engine's own callback) wins over every
            // branch below, all of which exist to work one out from style.
            if (usedWidth is not null)
            {
                return ContainingContentWidth(box, blockTop) - usedWidth.Value;
            }

            // The containing block's CONTENT width, which is what §10.3.3's constraint is stated over
            // (§10.1 puts the containing block at the content edge of the nearest block container
            // ancestor). Size.Width is that only under `content-box`; under `border-box` it is the border
            // box, so splitting it pushed the box toward the end edge by half the container's own padding
            // and border. AvailableWidth means "content width" under either.
            var containingWidth = ContainingContentWidth(box, blockTop);

            // A display:block image/SVG's synthetic wrapper (IsReplacedBlockWrapper) forces this box's
            // own Display back to inline purely so it can be sized as an atomic inline word (see the
            // flag's own remarks) - it never goes through GetBoxWidth's own block-width resolution, so
            // its Size.Width (and so ActualBoxSizingWidth, which the branches below read) is never
            // populated. CSS 2.1 §10.3.4 defers a replaced element's width to §10.3.2 - never to "fills
            // the containing block" like the non-replaced-box branch just below - so a declared definite
            // width is read directly here rather than through either branch (issue #1176). Read from
            // `box.Width` itself, not `box.FirstWord.Width`, whenever a declared width exists: FlowBox
            // resolves this same auto-margin question (via leftSpacing) before its own ordinary
            // MeasureWordsSize call for this box, later in the same loop iteration. An intrinsically-sized
            // (no declared length) replaced element still has to fall back to `box.FirstWord.Width`, but
            // FlowBox pre-measures this box (see its own `IsReplacedBlockWrapper` check right before
            // computing leftSpacing) before reaching this method, so the fallback reads a fully-resolved
            // value too, not a stale one (issue #1178).
            if (box.ParentBox is { IsReplacedBlockWrapper: true })
            {
                var replacedContentWidth = CssValueParser.IsValidLength(box.Width)
                    ? CssValueParser.ParseLength(box.Width, containingWidth, box)
                    : box.FirstWord.Width;

                // Mirror the auto-width branch's own max-then-min clamp (CSS 2.1 §10.4) just below -
                // GetBoxWidth would apply this same clamp for a box that went through ordinary block-width
                // resolution, which this one never does (see the remarks above).
                if (CssValueParser.IsValidLength(box.MaxWidth))
                {
                    replacedContentWidth = Math.Min(replacedContentWidth,
                        CssValueParser.ParseLength(box.MaxWidth, containingWidth, box));
                }

                if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
                {
                    replacedContentWidth = Math.Max(replacedContentWidth,
                        CssValueParser.ParseLength(box.MinWidth, containingWidth, box));
                }

                var replacedUsedWidth = replacedContentWidth + box.ActualBoxSizeIncludedWidth;
                return containingWidth - replacedUsedWidth;
            }

            var ratioGivesTheWidth = HasAWidthOfItsHeight(box);
            if (!ratioGivesTheWidth && (box.Width == Keywords.Auto || string.IsNullOrEmpty(box.Width)))
            {
                // An auto width fills the containing block, so its auto margins are 0. `max-width` can
                // clamp the used width below the fill width — and `min-width` can then re-widen it (min
                // wins, CSS 2.1 §10.4) — making the box definite, after which the leftover space is
                // split to center it. Mirror GetBoxWidth's own max-then-min clamp so the two agree: a
                // filling box lands on `remaining == 0` and still returns 0.
                var usedContentWidth = containingWidth - box.ActualBoxSizeIncludedWidth;

                if (CssValueParser.IsValidLength(box.MaxWidth))
                {
                    usedContentWidth = Math.Min(usedContentWidth,
                        CssValueParser.ParseLength(box.MaxWidth, containingWidth, box));
                }

                if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
                {
                    usedContentWidth = Math.Max(usedContentWidth,
                        CssValueParser.ParseLength(box.MinWidth, containingWidth, box));
                }

                return containingWidth - (usedContentWidth + box.ActualBoxSizeIncludedWidth);
            }

            // A flex or grid container (or any box that is not a plain block) has not been sized when its offset is asked for: the offset is decided
            // before the box resolves its own inline size (see CssBox's placement of a block child), so ActualBoxSizingWidth is still 0 and the
            // whole containing block would be split between the two margins. A width that is a length is worked out from the style instead,
            // clamped by max-width then min-width as the auto-width branch above does.
            if (box.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.Grid && CssValueParser.IsValidLength(box.Width))
            {
                var definiteContentWidth = CssValueParser.ParseLength(box.Width, containingWidth, box);

                if (CssValueParser.IsValidLength(box.MaxWidth))
                {
                    definiteContentWidth = Math.Min(definiteContentWidth,
                        CssValueParser.ParseLength(box.MaxWidth, containingWidth, box));
                }

                if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
                {
                    definiteContentWidth = Math.Max(definiteContentWidth,
                        CssValueParser.ParseLength(box.MinWidth, containingWidth, box));
                }

                return containingWidth - (definiteContentWidth + box.ActualBoxSizeIncludedWidth);
            }

            // Definite width: split the genuine free space, accounting for the box's own
            // border/padding (ActualBoxSizingWidth is the used border-box width, already min/max-clamped).
            return containingWidth - box.ActualBoxSizingWidth;
        }

        /// <summary>
        /// Recursively measures words inside the box
        /// </summary>
        /// <param name="box">the box to measure</param>
        /// <param name="g">Device to use</param>
        public static async ValueTask MeasureWords(CssBox box, Canvas g)
        {
            foreach (var childBox in box.Boxes)
            {
                if (childBox.DerivedStyle.ActualDisplay == Keywords.None) continue;

                await childBox.MeasureWordsSize(g);

                if (SizesItsWidthByLayout(childBox)) await MeasureVerticalFlow(g, childBox);
                else await MeasureWords(childBox, g);
            }
        }

        /// <summary>
        /// Whether the width of <paramref name="box"/> is its block size: that of a box of vertical text whose width is <c>auto</c>. Its lines stack across the page, so how wide it is
        /// follows from how its content is laid out and not from how long its text is (CSS Writing Modes 4 §7.3).
        /// </summary>
        private static bool SizesItsWidthByLayout(CssBox box) =>
            box.WritingMode.Value.IsVertical() && box.Width == Keywords.Auto && box.DerivedStyle.ActualDisplay is not (Keywords.Inline or Keywords.None) && !box.IsLaidOutAsItsOwnWord && !box.IsImage
            && box.DerivedStyle.ActualDisplay is not (Keywords.TableRow or Keywords.TableRowGroup or Keywords.TableHeaderGroup or Keywords.TableFooterGroup or Keywords.TableCell or Keywords.TableColumn
                or Keywords.TableColumnGroup or Keywords.TableCaption)
            && !(box.ParentBox is { } parent && parent.WritingMode.Value.IsVertical() && IsInFlowBlockLevel(box));

        /// <summary>
        /// Lays a box of vertical text out where its container begins, to learn how wide it is (<see cref="CssBox.VerticalFlowWidth"/>). Once for a layout: what it is laid out against does
        /// not change within one.
        /// </summary>
        private static async ValueTask MeasureVerticalFlow(Canvas g, CssBox box)
        {
            if (box.ContainingBlock is not { } container || box.VerticalFlowWidth is not null) return;

            var (location, right, bottom) = (box.Location, box.ActualRight, box.ActualBottom);
            var (staticRight, staticBottom) = (box.StaticRightEdge, box.StaticBottomEdge);

            box.Location = new PaintPoint(container.ClientLeft, container.ClientTop);
            box.ActualRight = box.Location.X + Math.Max(1, PageAwareWidthBasis(container, container.ClientTop));
            box.ActualBottom = box.Location.Y;
            box.RectanglesReset();

            // What asks for it while the box is laid out gets the room there is.
            box.VerticalFlowWidth = box.ActualRight - box.Location.X;
            await LayoutContentUnbroken(g, box);
            box.VerticalFlowWidth = box.ActualRight - box.Location.X;

            box.Location = location;
            box.ActualRight = right;
            box.ActualBottom = bottom;

            // The edges its static position puts it at are for the layout at its place, which this was not.
            (box.StaticRightEdge, box.StaticBottomEdge) = (staticRight, staticBottom);
        }

        public static async ValueTask<double> GetFitContentWidth(Canvas g, CssBox box, double contentAreaWidth)
        {
            return Math.Min(await GetMaxContentWidth(g, box), contentAreaWidth);
        }

        public static async ValueTask<double> GetMinContentWidth(Canvas g, CssBox box)
        {
            await MeasureOwnAndInnerWords(g, box);

            box.GetMinMaxWidth(g, out var minIntrinsicWidth, out _);

            return minIntrinsicWidth;
        }

        public static async ValueTask<double> GetMaxContentWidth(Canvas g, CssBox box)
        {
            await MeasureOwnAndInnerWords(g, box);

            box.GetMinMaxWidth(g, out _, out var maxIntrinsicWidth);

            return maxIntrinsicWidth;
        }

        /// <summary>
        /// <see cref="MeasureWords"/>, and the box's own word where it is a replaced element: a flex container measures a picture with a width it states for
        /// one layout and takes back.
        /// </summary>
        internal static async ValueTask MeasureOwnAndInnerWords(Canvas g, CssBox box)
        {
            if (box.IsLaidOutAsItsOwnWord) await box.MeasureWordsSize(g);

            if (SizesItsWidthByLayout(box)) await MeasureVerticalFlow(g, box);
            else await MeasureWords(box, g);
        }

        /// <summary>
        /// Whether <paramref name="box"/> is, on its own, a valid link in an unconstrained per-page-reflow
        /// chain (issues #143/#200): the synthetic root, or an ordinary in-flow block-level box - not a
        /// float, not out-of-flow, not a table/table-cell/flex/grid participant (those are Layers H/I/J's
        /// own concern, tracked as #196-#198) - with an auto width and no <c>max-width</c> clamp. Formerly
        /// restricted to the root/<c>&lt;html&gt;</c>/<c>&lt;body&gt;</c> element by tag name; any plain,
        /// unconstrained block-level wrapper now qualifies too, since nothing about spanning the page area
        /// (CSS Paged Media 3 §5) actually depends on element identity - only on the box genuinely filling
        /// its own containing block's width with no length/percentage cap at this level.
        /// </summary>
        private static bool IsOrdinaryUnconstrainedBlock(CssBox box)
        {
            if (box.IsRoot) return true;

            if (box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.ListItem)) return false;
            if (!FillsContainingBlockWidth(box) || HasAWidthOfItsHeight(box)) return false;

            // A multi-column container's children are laid out in its columns, whose width is what they
            // measure against - not the page area the container itself spans.
            if (box.EstablishesMultiColumnContext) return false;

            if (!string.IsNullOrEmpty(box.Width) && box.Width != Keywords.Auto) return false;
            if (CssValueParser.IsValidLength(box.MaxWidth)) return false;

            return true;
        }

        /// <summary>
        /// Whether <paramref name="box"/> (a candidate containing block) is an <b>unconstrained</b> main
        /// column: it and every ancestor up to the root are <see cref="IsOrdinaryUnconstrainedBlock"/>, so
        /// the chain genuinely spans the page area and a child can safely adopt its own page's content
        /// width (issue #143). If any level carries an explicit/percentage <c>width</c>, a <c>max-width</c>
        /// clamp, or isn't an ordinary in-flow block at all, the chain no longer provably spans the page
        /// area, so per-page reflow is not applied there.
        /// </summary>
        /// <remarks>
        /// <c>internal</c> rather than <c>private</c> so <see cref="Fragmentation.FragmentEmitter"/> can
        /// ask the same question when deciding whether a box's own OUTER frame (as opposed to the text
        /// inside it, which this method's callers already reflow) is eligible for a per-fragment inline
        /// extent (issue #876) — the two must agree on eligibility exactly, so this is shared rather than
        /// re-derived.
        /// </remarks>
        internal static bool IsUnconstrainedMainColumn(CssBox box)
        {
            for (var b = box; b is not null; b = b.ParentBox)
            {
                if (!IsOrdinaryUnconstrainedBlock(b)) return false;
                if (b.IsRoot) break;
            }

            return true;
        }

        /// <summary>
        /// The total right-side inset (margin + border + padding) of a main-column containing block and
        /// its ancestors up to the root — the horizontal mirror of what <c>ContainingBlock.ClientLeft</c>
        /// already folds into the left side. Subtracted from the page-area right edge so a reflowed block
        /// respects its containing block's own right margin/border/padding (e.g. <c>body</c>'s UA-default
        /// 8px margin) instead of overrunning it to the page edge (issue #143).
        /// </summary>
        /// <remarks><c>internal</c> for the same reason as <see cref="IsUnconstrainedMainColumn"/>.</remarks>
        internal static double MainColumnRightInset(CssBox box)
        {
            var inset = 0.0;
            for (var b = box; b is not null; b = b.ParentBox)
            {
                inset += b.ActualMarginRight + b.ActualBorderRightWidth + b.ActualPaddingRight;
                if (b.IsRoot) break;
            }

            return inset;
        }

        /// <summary>
        /// The inline-end content edge of <paramref name="containingBlock"/> on the fragmentainer whose
        /// band contains document Y <paramref name="blockTop"/> - per-page horizontal reflow (issue
        /// #143): when a per-page <c>@page</c> rule overrides left/right margins (or, for a mixed
        /// page-size document, the sheet width itself), content laid out on a page whose measure differs
        /// from the base uses THAT page's own content-box width (CSS Paged Media 3: "the edges of the
        /// page area act as a containing block for layout that occurs between page breaks" / css-break-3
        /// §5.1: "recalculating sizes and positions using its own size"). Falls back to
        /// <paramref name="containingBlock"/>'s own <see cref="CssBox.ClientRight"/> wherever per-page
        /// measure does not apply (no <see cref="HtmlContainerInt"/>, <see cref="HtmlContainerInt.UseVariableInlineMeasure"/>
        /// is off, or the containing block isn't an unconstrained main column), so callers may invoke it
        /// unconditionally. Shared by <see cref="GetBoxWidth(Canvas, CssBox, double?)"/>'s own box-width resolution and
        /// <see cref="FloatBox"/>'s displacement scan, rather than each re-deriving the same
        /// page-area-minus-inset expression independently.
        /// </summary>
        internal static double ContentRightOf(CssBox containingBlock, double blockTop)
        {
            if (containingBlock.HtmlContainer is { UseVariableInlineMeasure: true } htmlContainer
                && IsUnconstrainedMainColumn(containingBlock))
            {
                return htmlContainer.PageContentRightOf(blockTop) - MainColumnRightInset(containingBlock);
            }

            return containingBlock.ClientRight;
        }

        /// <summary>
        /// <paramref name="containingBox"/>'s own content width to use as a percentage/<c>min-width</c>/
        /// <c>max-width</c> basis at document Y <paramref name="blockTop"/> — the explicit-length/
        /// percentage counterpart of <see cref="ContentRightOf"/> (which answers the same "what's this
        /// containing block's own page-aware edge" question for the auto-width branch). Reduces to
        /// <paramref name="containingBox"/>'s ordinary <c>ClientRight - ClientLeft</c> (equivalently,
        /// its <see cref="CssBox.Size"/>.Width) — the exact same static basis every caller used before
        /// this existed — wherever per-page measure does not apply, so it never yields a value the
        /// pre-#199/#200/#201 basis wouldn't have. Where it does apply (an unconstrained main-column
        /// containing block under per-page horizontal reflow), a percentage/min/max-width sibling of an
        /// auto-width block now tracks that SAME page-aware measure instead of the single value
        /// <see cref="CssBox.Size"/> happened to hold from an earlier layout generation (issue #199), and
        /// — because <see cref="ContentRightOf"/> unconditionally treats the synthetic root as eligible —
        /// a percentage width resolving against the initial containing block itself now tracks the FIRST
        /// page's own (possibly <c>:first</c>-overridden) area rather than the document's base configured
        /// width (issue #201).
        /// </summary>
        /// <remarks>
        /// <c>internal</c> rather than <c>private</c> so <see cref="CssLayoutEngineTable"/> can resolve
        /// its own table's width against the same page-aware basis (issue #197) — its own
        /// <c>GetAvailableTableWidth</c> bypasses <see cref="GetBoxWidth(Canvas, CssBox, double?)"/> entirely (a table's width has
        /// its own column-width-driven resolution), so it needs this basis directly rather than through
        /// that method.
        /// </remarks>
        internal static double PageAwareWidthBasis(CssBox containingBox, double blockTop) =>
            ContentRightOf(containingBox, blockTop) - containingBox.ClientLeft;

        /// <summary>
        /// <paramref name="blockBox"/>'s own content-right edge for wrapping the line starting at document
        /// Y <paramref name="y"/> - the per-line counterpart of <see cref="ContentRightOf"/> (which answers
        /// the same question for a box being <i>placed inside</i> a containing block) for the box whose own
        /// children are being flowed. Mirrors <see cref="GetBoxWidth(Canvas, CssBox, double?)"/>'s own auto-width branch: an
        /// explicit-length or percentage <c>width</c> keeps <paramref name="blockBox"/>'s one already-
        /// resolved <see cref="CssBox.ClientRight"/> - re-sizing the block's own border box per fragment is
        /// <c>Draft.InlineExtent</c>, a separate, not-yet-built fragment-tree contract change - while an
        /// auto-width block re-derives its content edge fresh from whichever page <paramref name="y"/> falls
        /// in, exactly as it would if <see cref="GetBoxWidth(Canvas, CssBox, double?)"/> were resolving it for the first time there
        /// (css-break-3 §5.1).
        /// </summary>
        private static double LineContentRightOf(CssBox blockBox, double y)
        {
            if (blockBox.RoomBesideFloats is not null) return blockBox.ClientRight;

            if (blockBox.Width != Keywords.Auto && !string.IsNullOrEmpty(blockBox.Width))
            {
                return blockBox.ClientRight;
            }

            // ContentRightOf(blockBox.ContainingBlock, y) names the CONTAINING block's own content edge -
            // converting that into blockBox's OWN content-right by subtracting only its margin/border/
            // padding below is only valid when blockBox actually spans its containing block's full width
            // (CSS2.1 §10.3.3's auto-width-fills-container rule). A table cell (sized by the column-width
            // algorithm, §17.5) or a flex/grid item (sized by its own engine) generally does not - each
            // shares its containing block with sibling cells/items that also claim part of the same width,
            // so blindly applying the ordinary-block arithmetic there substituted the *table's* or the
            // *flex container's* width for the cell's/item's own (a multi-column table's rows collapsed to
            // roughly the whole table's width instead of one column). Tables/flex/grid are Layers H/I, not
            // this one, so their own children keep blockBox.ClientRight unchanged, exactly as before this
            // layer - only an ordinary in-flow block genuinely re-derives per page.
            if (!FillsContainingBlockWidth(blockBox) || HasAWidthOfItsHeight(blockBox))
            {
                return blockBox.ClientRight;
            }

            // A block with a relative offset has been moved with its lines (CSS 2.1 section 9.4.3).
            var edges = blockBox.ActualMarginRight + blockBox.ActualBorderRightWidth + blockBox.ActualPaddingRight - blockBox.RelativeOffsetX;

            // A `max-width` or `min-width` that took effect makes the width a stated one (CSS 2.1 section 10.4): it does not fill the page.
            if ((CssValueParser.IsValidLength(blockBox.MaxWidth) || (blockBox.MinWidth != "0" && CssValueParser.IsValidLength(blockBox.MinWidth)))
                && Math.Abs(ContentRightOf(blockBox.ContainingBlock, blockBox.Location.Y) - edges - blockBox.ClientRight) > 0.01)
            {
                return blockBox.ClientRight;
            }

            return ContentRightOf(blockBox.ContainingBlock, y) - edges;
        }

        /// <summary>
        /// Whether <paramref name="blockBox"/> is an ordinary in-flow block that spans its containing
        /// block's full content width (CSS2.1 §10.3.3) - the precondition <see cref="LineContentRightOf"/>
        /// needs before it may derive blockBox's own edge from its containing block's. False for a float or
        /// an absolutely/fixed-positioned box (sized against its own placement, not its container's
        /// measure), a table cell/table/inline-table/table-caption (CSS2.1 §17.5's column-width algorithm),
        /// or a flex/grid item (sized by its own engine) - each shares its containing block's width with
        /// siblings, rather than claiming all of it alone.
        /// </summary>
        private static bool FillsContainingBlockWidth(CssBox blockBox)
        {
            if (blockBox.DerivedStyle.ActualDisplay is Keywords.TableCell or Keywords.Table
                or Keywords.InlineTable or Keywords.TableCaption or Keywords.InlineBlock)
            {
                return false;
            }

            return IsInNormalFlow(blockBox);
        }


        /// <summary>
        /// Whether <paramref name="box"/> takes its place in normal flow: not floated or absolutely positioned, and
        /// not an item of a flex or grid container, which distributes the free space itself.
        /// </summary>
        private static bool IsInNormalFlow(CssBox box) =>
            !box.IsOutOfFlow
            && box.ParentBox?.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid);

        /// <summary>
        /// The used inline size of <paramref name="box"/>.
        /// </summary>
        /// <param name="g">the device context</param>
        /// <param name="box">the box to measure</param>
        /// <param name="blockTop">
        /// the border-box top to resolve the per-page measure against — the position the box is <i>about</i>
        /// to be placed at, which only the frame placing it knows (<c>CssBox.PlaceAndSizeBlockChild</c>). Omitted by
        /// the engines, which call this for a container whose <see cref="CssBox.Location"/> the frame above
        /// has already written, so the box's own coordinate is the truthful answer there.
        /// </param>
        public static async ValueTask<double> GetBoxWidth(Canvas g, CssBox box, double? blockTop = null)
        {
            box.ResolveStretchSizes();
            await box.ResolveCalcSizeWidthsAsync(g, blockTop);

            // The block that places a positioned image is as large as the image, which is sized the way a replaced element is (CSS 2.1 section 10.3.8).
            if (box.HoldsAPositionedReplacedElement) return await box.MeasureHeldReplacedElementAsync(g);

            // Keyed off `blockTop` - the border-box top the frame placing this box has just decided on, not
            // the box's own Location.Y, which on the pass that places it still holds whatever position an
            // earlier layout generation left there (page 0's measure, on the first). The frame's offset is
            // settled before this runs precisely so the measure can come from the page the box lands on;
            // where no frame is placing the box (an engine measuring its own container), the box's
            // Location.Y has already been written and is the same answer.
            var availableRight = ContentRightOf(box.ContainingBlock, blockTop ?? box.Location.Y);

            var width = box.RoomBesideFloats is { } room
                ? room.Width
                : availableRight - box.ContainingBlock.ClientLeft - box.ActualMarginLeft - box.ActualMarginRight;

            if (box.Words.Count > 0 && !box.IsGeneratedBlockOfText)
            {
                // FullWidth carries each word's own trailing inter-word gap, which is right for
                // every word but the last: nothing of this box follows it, so that gap is the space
                // that ends the box's content and it hangs (css-text-3 §4.1.2) rather than widening
                // the box. Counted, an inline run measured one space wider than it draws (issue #1014).
                width = box.Words.Sum(x => x.FullWidth) - box.Words[^1].ActualWordSpacing;

                // What is subtracted from a width that fills its container is not in the width of a picture.
                if (box.IsLaidOutAsItsOwnWord)
                    width += box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth;
            }

            // Per CSS2.1 10.3.3, `width` has no effect on a non-replaced inline-level box - a
            // replaced one (an image, or a resolved <object>) is already measured above via the
            // Words.Count>0 branch, so it's excluded from this guard the same way. Acid2's own
            // "#eyes-a object[type] { width: 7.5em; }" (the middle <object type="text/html"> in a
            // fallback chain, non-replaced, display:inline) is deliberately meant to have this width
            // ignored.
            if (box.Width != Keywords.Auto && !string.IsNullOrEmpty(box.Width)
                && !(box.DerivedStyle.ActualDisplay == Keywords.Inline && box.Words.Count == 0))
            {
                // Absolute boxes resolve a percentage width against their nearest positioned ancestor
                // (CSS 2.1 §10.1), consistent with GetBoxHeight and the left/top positioning code. A
                // fixed box's containing block is the page area itself (CSS2.1 §10.1: the initial
                // containing block) - resolved directly against ITS OWN page's content-right edge, the
                // fixed-position analogue of CommitBlockChildOffset's own left/top basis for a fixed box,
                // rather than the document's base PageSize.Width (issue #201). An ordinary (or absolute)
                // box's percentage/explicit-length width resolves against its basis box's own page-aware
                // content width via PageAwareWidthBasis (issue #199), which falls back to the exact
                // previous static basis wherever per-page measure doesn't apply.
                var resolvedBlockTop = blockTop ?? box.Location.Y;
                var widthBasis = box.Position.Value is PositionMode.Fixed && box.HtmlContainer is { } wfc
                    ? wfc.PageContentRightOf(resolvedBlockTop) - wfc.MarginLeft
                    : AbsolutePaddingBoxWidth(box) ?? PageAwareWidthBasis(PercentageBase(box), resolvedBlockTop);
                width = CssValueParser.ParseLength(box.Width, widthBasis, box);
            }

            // A box in normal flow, a float or an item whose height is known has the width its ratio makes of that height (css-sizing-4 section 4.2).
            var ratioAppliesToWidth = box.Width == Keywords.Auto && TakesItsWidthFromItsHeight(box);
            var widthFromHeight = ratioAppliesToWidth ? await WidthFromHeightAsync(g, box) : null;

            // CSS 2.1 §10.3.5: a FLOATING box's auto width is shrink-to-fit, not
            // stretch-to-containing-block. Given the stretch width, a float fills its containing
            // block, which leaves `float: right` nowhere to go — it lands at the left as a
            // full-width bar and the content that belongs beside it is pushed onto its own line.
            //
            // Float PLACEMENT was never the problem, which is what makes this hard to see: a float
            // with a DECLARED width lands on a browser's x to the point. Only the auto measurement
            // was wrong.
            //
            // min(max-content, max(min-content, available)) is §10.3.5's own formula, and the same
            // fit-content/min-content pair the orthogonal-flow shrink already uses. Both are outer
            // widths, so they compare against the stretch width as it stands and the box's own
            // decoration comes back off at the end — the same subtraction the plain auto branch
            // makes, and a no-op under box-sizing: border-box.
            if (widthFromHeight is { } throughRatio)
            {
                width = throughRatio;
            }
            else if (box is { Width: Keywords.Auto, Position.Value: not (PositionMode.Absolute or PositionMode.Fixed) }
                && (box.IsFloated || (box.EstablishesMultiColumnContext && box.DerivedStyle.ActualDisplay == Keywords.InlineBlock)))
            {
                var fit = Math.Max(await GetFitContentWidth(g, box, width), await GetMinContentWidth(g, box));
                width = fit - box.ActualBoxSizeIncludedWidth;
            }
            else if (box is { Width: Keywords.Auto, Position.Value: not (PositionMode.Absolute or PositionMode.Fixed) }
                     && box.DerivedStyle.ActualDisplay == Keywords.InlineGrid
                     && box.Boxes.Count > 0
                     && CssLayoutEngineGrid.TryMeasureIntrinsicWidth(g, box, out _, out _))
            {
                // CSS Grid 1 §3 / css-sizing-3 §5.1: an inline-grid's auto inline size is fit-content,
                // min(max-content, max(min-content, available)), like an inline-block's. Spelled out rather
                // than through GetFitContentWidth, whose descendant walk would fold the stretch width of a
                // block-level grid item back in. Both measures are outer widths, as `width` still is here.
                var min = await GetMinContentWidth(g, box);
                var max = await GetMaxContentWidth(g, box);
                width = Math.Min(max, Math.Max(min, width)) - box.ActualBoxSizeIncludedWidth;
            }
            else if (box is { Width: Keywords.Auto, Position.Value: not (PositionMode.Absolute or PositionMode.Fixed) })
            {
                width -= box.ActualBoxSizeIncludedWidth;
            }

            // A fixed box is laid out by the same absolute positioning model (CSS 2.1 section 10.3.7), against the viewport: auto width shrinks to fit, or
            // fills the space between `left` and `right` when both are set.
            if (box is { Width: Keywords.Auto, Position.Value: PositionMode.Absolute or PositionMode.Fixed })
            {
                var absCbWidth = ContainingWidthOfPositioned(box, blockTop);
                if (box.Left.Value.IsValue && box.Right.Value.IsValue)
                {
                    // CSS 2.1 §10.3.7: an absolutely-positioned box with auto width but both `left` and
                    // `right` set fills the space between them in the containing block (rather than shrinking
                    // to fit its content). This is what sizes a Charts.css area/line `td::before` (auto width,
                    // `inset: 0`) to cover its cell.
                    var left = CssValueParser.ParseLength(box.Left.Value.Value!.Value, absCbWidth, box);
                    var right = CssValueParser.ParseLength(box.Right.Value.Value!.Value, absCbWidth, box);
                    // An over-constrained fill (left + right wider than the containing block) clamps to 0, per
                    // CSS 2.1 §10.3.7 (a used width is never negative).
                    width = Math.Max(0, absCbWidth - left - right - box.ActualMarginLeft - box.ActualMarginRight - box.ActualBoxSizeIncludedWidth);
                }
                else if (widthFromHeight is { } throughRatioOfAbsolute)
                {
                    // An absolutely positioned box with a preferred aspect ratio, a definite height and an auto
                    // (shrink-to-fit) width takes its width from the height via the ratio, rather than from
                    // its content (fit-content).
                    width = throughRatioOfAbsolute;
                }
                else
                {
                    // CSS 2.1 §10.3.7's shrink-to-fit is §10.3.5's formula verbatim -
                    // min(max(preferred minimum, available), preferred) - so this is the float branch
                    // above, with the same two corrections it already makes and this one used to skip:
                    // the min-content floor (GetFitContentWidth alone only ever narrows toward the
                    // available width, with nothing to stop it going below what the content needs), and
                    // subtracting this box's own decoration, because GetMinMaxWidth returns an OUTER
                    // width - its result already has the box's border and padding folded in - while what
                    // is returned here is a CONTENT width the caller adds them back onto.
                    //
                    // Without the subtraction an absolutely-positioned box counted its own border twice:
                    // Acid2's `blockquote.first.one`, 2em of black border either side of a 48px float,
                    // measured 144px instead of 96px, putting the face's second row an em and a half too
                    // wide on each side. A no-op under `box-sizing: border-box`, as it is there.
                    var fit = Math.Max(
                        await GetFitContentWidth(g, box, AvailableWidthOfAbsolute(box, absCbWidth)),
                        await GetMinContentWidth(g, box));

                    width = fit - box.ActualBoxSizeIncludedWidth;
                }
            }

            if (ratioAppliesToWidth && widthFromHeight is null) width = WithinTheHeightLimits(box, width);

            // Apply max-width constraint (before min-width, so min wins on conflict per CSS 2.1 §10.4).
            // Basis is page-aware (issue #199) via PageAwareWidthBasis, same as the explicit-width branch
            // above, and for a positioned box the one that has: its positioned ancestor (CSS 2.1 section 10.1).
            double LimitWidthBasis() => box.Position.Value is PositionMode.Absolute or PositionMode.Fixed
                ? ContainingWidthOfPositioned(box, blockTop)
                : PageAwareWidthBasis(box.ContainingBlock, blockTop ?? box.Location.Y);

            if (CssValueParser.IsValidLength(box.MaxWidth))
            {
                var maxW = CssValueParser.ParseLength(box.MaxWidth, LimitWidthBasis(), box);
                width = Math.Min(width, maxW);
            }

            // Apply min-width constraint
            if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
            {
                var minW = CssValueParser.ParseLength(box.MinWidth, LimitWidthBasis(), box);
                width = Math.Max(width, minW);
            }

            // A used width can never leave the box's own content narrower than nothing (CSS 2.1 §10.2), and
            // under `border-box` that means the border box cannot go below the box's own padding and border
            // (css-sizing-3 §3 derives the content box by subtracting them from the specified size). Both
            // are the same floor on the content box, spelled in whichever box `width` names: everything
            // above works in content-box terms - the auto branch subtracts ActualBoxSizeIncludedWidth,
            // which is ZERO under border-box, and under content-box goes negative in a container with no
            // width to give - so a narrow enough container reached here at 0 (or below) with nothing to
            // stop it. Last, so it also outranks a `max-width` that would otherwise squeeze the edges out.
            var minimumUsedWidth = box.BoxSizing.Value is BoxSizingMode.BorderBox
                ? box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth
                : 0;

            width = Math.Max(width, minimumUsedWidth);

            return width;
        }

        /// <summary>
        /// The box against whose size a percentage width/height on <paramref name="box"/> resolves. For an
        /// absolutely-positioned box that is the nearest positioned ancestor (CSS 2.1 §10.1) — the same box
        /// its <c>left</c>/<c>top</c> already measure from — rather than <see cref="CssBox.ContainingBlock"/>
        /// (the nearest in-flow block container), which they differ from when the parent block chain is not
        /// itself positioned. For every other box the two are the same.
        /// </summary>
        private static CssBox PercentageBase(CssBox box) =>
            box.Position.Value is PositionMode.Absolute ? DomUtils.GetNearestPositionedAncestor(box) : box.ContainingBlock;

        /// <summary>
        /// <see cref="PercentageBase"/> for a percentage <i>height</i>. In quirks mode the Quirks Mode Standard 3.5 has it skip the containing blocks
        /// whose height is <c>auto</c>, to the first one with a height of its own, a table cell, or the initial containing block - so a
        /// <c>height: 100%</c> in a <c>body</c> and an <c>html</c> that have no height is the page's, as it is in a browser. It applies to an
        /// element that is static, relative or sticky and is not a table part, and stops at anything that is not a block container.
        /// </summary>
        private static CssBox PercentageHeightBase(CssBox box)
        {
            var containingBlock = PercentageBase(box);

            if (box.HtmlContainer?.DocumentMode != DocumentMode.Quirks
                || box.Position.Value is not (PositionMode.Static or PositionMode.Relative or PositionMode.Sticky)
                || !CssValueParser.DependsOnPercentage(box.Height)
                || box.DerivedStyle.ActualDisplay is Keywords.TableRow or Keywords.TableRowGroup or Keywords.TableHeaderGroup
                    or Keywords.TableFooterGroup or Keywords.TableCell or Keywords.TableCaption)
                return containingBlock;

            var start = containingBlock;

            while (true)
            {
                // A table cell's percentage heights are the UA's (the standard leaves them undefined): a browser does not apply the quirk to what is
                // inside a cell, so the walk that reaches one from further down stops where the standard does and the percentage is the ordinary one.
                if (containingBlock.IsTableCell)
                    return ReferenceEquals(containingBlock, start) ? containingBlock : start;

                // The initial containing block, or a box with a height of its own.
                if (ReferenceEquals(containingBlock, containingBlock.ContainingBlock) || CssValueParser.IsValidLength(containingBlock.Height))
                    return containingBlock;

                if (containingBlock.Position.Value is PositionMode.Absolute
                    || containingBlock.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.ListItem or Keywords.FlowRoot or Keywords.InlineBlock or Keywords.Table))
                    return containingBlock;

                containingBlock = PercentageBase(containingBlock);
            }
        }

        /// <summary>
        /// The containing block of an absolutely positioned <paramref name="box"/> whose nearest positioned
        /// ancestor is an inline (<see cref="DomUtils.InlineContainingBlockOf"/>), or null. Consulted ahead of
        /// <see cref="PercentageBase"/>, whose box an inline's sizes would be read off meaninglessly.
        /// </summary>
        private static Rect? InlinePercentageBase(CssBox box) =>
            box.Position.Value is PositionMode.Absolute
                ? DomUtils.InlineContainingBlockOf(DomUtils.GetNearestPositionedAncestor(box))
                : null;

        /// <summary>
        /// The room the border box of the absolutely positioned <paramref name="box"/> has for shrink-to-fit (CSS 2.1 section 10.3.7): its containing block less the
        /// offset it has and its margins, and from its static position to the edge of the containing block when it has neither offset.
        /// </summary>
        private static double AvailableWidthOfAbsolute(CssBox box, double containingBlockWidth)
        {
            var margins = box.ActualMarginLeft + box.ActualMarginRight;
            if (box.Left.Value.IsValue) return containingBlockWidth - CssValueParser.ParseLength(box.Left.Value.Value!.Value, containingBlockWidth, box) - margins;
            if (box.Right.Value.IsValue) return containingBlockWidth - CssValueParser.ParseLength(box.Right.Value.Value!.Value, containingBlockWidth, box) - margins;

            double start;
            if (box.Position.Value is PositionMode.Fixed)
            {
                start = box.HtmlContainer!.MarginLeft;
            }
            else
            {
                var ancestor = DomUtils.GetNearestPositionedAncestor(box);
                start = GridAreaOf(box, ancestor)?.X ?? DomUtils.InlineContainingBlockOf(ancestor)?.Left ?? ancestor.Location.X + ancestor.ActualBorderLeftWidth;
            }

            // From its static position to the edge of the containing block on the far side of it.
            return box.GridContainingArea is null && box.Position.Value is PositionMode.Absolute && box.ParentBox?.StaticPositionIn(box) is { } place
                ? (place.RightEdge is { } right ? right - start : start + containingBlockWidth - (place.Left ?? start)) - margins
                : containingBlockWidth - margins;
        }

        /// <summary>The room an absolutely positioned table without a width has: such a table fits its content between both offsets too, it is not stretched to them.</summary>
        internal static double AvailableWidthOfPositionedTable(CssBox table)
        {
            var containingWidth = ContainingWidthOfPositioned(table, null);
            var right = table.Left.Value.IsValue && table.Right.Value.IsValue ? CssValueParser.ParseLength(table.Right.Value.Value!.Value, containingWidth, table) : 0;

            return AvailableWidthOfAbsolute(table, containingWidth) - right;
        }

        /// <summary>
        /// The width of the padding box (CSS 2.1 §10.1) of the positioned ancestor that forms an absolutely
        /// positioned <paramref name="box"/>'s containing block, or null for any other box or when no
        /// ancestor is positioned (the initial containing block keeps the ordinary basis). The same measure
        /// <c>CssBox</c>'s <c>left</c>/<c>right</c> placement resolves against.
        /// </summary>
        private static double? AbsolutePaddingBoxWidth(CssBox box) =>
            AbsoluteContainingBlockOf(box) is { } ancestor ? GridAreaOf(box, ancestor)?.Width ?? CssBox.AbsoluteContainingBlockWidth(ancestor) : null;

        /// <summary>The grid area an absolutely positioned child of a grid container is placed against, when that container is its containing block (css-grid-1 section 9).</summary>
        private static Rect? GridAreaOf(CssBox box, CssBox containingBlock) =>
            ReferenceEquals(containingBlock, box.ParentBox) ? box.GridContainingArea : null;

        /// <summary>The height counterpart of <see cref="AbsolutePaddingBoxWidth"/>.</summary>
        private static double? AbsolutePaddingBoxHeight(CssBox box) =>
            AbsoluteContainingBlockOf(box) is { } ancestor ? GridAreaOf(box, ancestor)?.Height ?? CssBox.AbsoluteContainingBlockHeight(ancestor) : null;

        private static CssBox? AbsoluteContainingBlockOf(CssBox box)
        {
            if (box.Position.Value is not PositionMode.Absolute) return null;

            var ancestor = DomUtils.GetNearestPositionedAncestor(box);
            return DomUtils.FormsAbsoluteContainingBlock(ancestor) || DomUtils.InlineContainingBlockOf(ancestor) is not null ? ancestor : null;
        }

        /// <summary>
        /// Whether <see cref="GetBoxHeight"/>'s own min-height clamp (right below) will actually run for
        /// <paramref name="box"/> - mirrors that block's condition exactly, so the two must be kept in
        /// sync. Factored out so the indefinite-percentage-`height` branch can tell, before computing
        /// anything, whether falling through to that clamp could change the result at all, instead of
        /// always falling through and returning a possibly-stale <c>ActualBoxSizingHeight</c> as if it
        /// were genuinely resolved.
        /// </summary>
        private static bool CanApplyMinHeightClamp(CssBox box, bool heightBasisIsCalculated) =>
            CssValueParser.IsValidLength(box.MinHeight)
            && (heightBasisIsCalculated || !CssValueParser.DependsOnPercentage(box.MinHeight));

        public static double? GetBoxHeight(CssBox box)
        {
            box.ResolveStretchSizes();

            if (box.HoldsAPositionedReplacedElement) return box.HeldReplacedElementSize.Height;

            var height = box.ActualBoxSizingHeight;

            if (box == box.ContainingBlock && box.HtmlContainer is not null)
            {
                // Deliberately pinned to the FIRST page's own content band, not a per-page one, even
                // when per-page @page margin (or, for a mixed page-size document, size) overrides give
                // individual pages taller/shorter/differently-sized bands: css-page-3 §3 is explicit that
                // "the edges of the page area on the first page establish the rectangle that is the
                // initial containing block of the document" - singular, page 1 only. This is NOT the same
                // question as an ordinary percentage-height box, which already resolves correctly against
                // its own (already page-aware) ancestor's computed height with no special-casing needed
                // here - css-break-3 §5.1's per-fragmentainer recalculation applies to that ordinary case,
                // not to the true ICB itself. Reads page 0's own resolved band (narrower than the
                // document's base configured size whenever `@page :first`/a first-page-targeting named
                // rule overrides margins - issue #201's vertical dimension) rather than the base
                // configured size directly, so a `:first`-overridden first page's own band is what a
                // root-relative percentage resolves against - still always page 1, never a later page.
                height = Math.Max(height, box.HtmlContainer.FirstPageBandHeight ?? 0);
            }

            if (box.Words.Count > 0 && !box.IsGeneratedBlockOfText)
            {
                // A box that holds its words itself (the anonymous box around a flex item's loose text, once it is blockified) is at least as tall as its
                // tallest word. Not the sum of them: words share a line, and the lines' own height is already in ActualBoxSizingHeight, so a sum took five
                // words on one line for five lines and left the item (and its row) that tall.
                height = Math.Max(height, box.Words.Max(w => w.Height));
            }

            // CSS 2.1 §10.1: percentages on an absolutely-positioned box resolve against its containing
            // block — the *nearest positioned ancestor's* padding box — not the nearest in-flow block
            // container that ContainingBlock returns. (Positioning already uses GetNearestPositionedAncestor;
            // this keeps % height resolution consistent, so e.g. a Charts.css pie slice `td { position:
            // absolute; height: 100% }` fills its position:relative tbody even though its parent <tr> is
            // static and zero-height.) A fixed box resolves against the page area instead (CSS2.1 §10.1:
            // the initial containing block, the same basis CommitBlockChildOffset already uses for a fixed
            // box's left/top) - always definite, since the page always has a real height. Like the true
            // ICB itself (this method's own box == box.ContainingBlock branch above), this is pinned to
            // page 1's own resolved band, not the document's base configured PageSize - a `@page :first`
            // margin/size override changes what a fixed box's own canonical height resolves against (issue
            // #146); FragmentEmitter.ComputeFixedSizeOverride corrects the delta for every LATER page
            // relative to whatever this establishes here.
            var heightCb = PercentageHeightBase(box);
            var isFixedToPage = box.Position.Value is PositionMode.Fixed && box.HtmlContainer is not null;
            // CSS Sizing 3 makes an absolutely-positioned element's containing-block size definite with
            // respect to that element even when the positioned ancestor's own height is content-driven.
            // The first pass may see that ancestor before its height settles; ApplyParentHeight reruns this
            // after the ancestor's epilogue and supplies the authoritative used size.
            var heightBasisIsCalculated = isFixedToPage
                || box.Position.Value is PositionMode.Absolute
                || IsHeightDefinite(heightCb);
            var heightBasis = isFixedToPage
                ? box.HtmlContainer!.FirstPageBandHeight ?? 0
                : AbsolutePaddingBoxHeight(box) ?? ContentHeightOf(heightCb);

            // CSS 2.1 §10.6.3: a definite (non-auto) `height` is the used height regardless of
            // content - content taller than it overflows past ActualBottom (clipped or not per
            // `overflow`), it does not grow the box. This must run BEFORE min-height, not after (as
            // the previous order here had it), so min-height can still win on conflict per §10.7.
            if (CssValueParser.IsValidLength(box.Height))
            {
                // A table cell's own percentage `height` is always treated as auto for the purpose of
                // sizing the cell itself (css-tables-3 "computing the table height": a cell's own used
                // height for row layout never resolves a percentage against the table, even when the
                // table's height is otherwise definite and not itself circular). Without this, a cell
                // whose row is stretched to a definite table height (an explicit table height, or one a
                // flex/grid item's stretch gives it) would resolve its own `height: 100%` against that
                // table height and grow to it directly, instead of the row dividing that height among its
                // cells the ordinary way - doubling or compounding the row's real height every time this
                // ran again after the table grew to fit the last pass's inflated cell. A cell's
                // DESCENDANTS resolving a percentage height against the cell's own declared height is a
                // different question, handled separately by ResolveDefiniteHeightValue's own table-cell
                // carve-out, not by this flag.
                var isUnresolvableCellPercentageHeight = box.IsTableCell && CssValueParser.DependsOnPercentage(box.Height);

                if ((!heightBasisIsCalculated || isUnresolvableCellPercentageHeight) && CssValueParser.DependsOnPercentage(box.Height))
                {
                    // An indefinite percentage height behaves as automatic (CSS Box Sizing 4 §5): a
                    // preferred aspect ratio sizes the height from the (definite) width if there is one;
                    // otherwise the height stays auto.
                    if (TryGetAspectRatioHeight(box, out var ratioHeightForIndefinitePercentage))
                    {
                        height = ratioHeightForIndefinitePercentage;
                    }
                    else if (!CanApplyMinHeightClamp(box, heightBasisIsCalculated))
                    {
                        // Nothing here can still change the result min-height might have clamped below -
                        // preserve the original contract exactly (null, "unresolvable right now") rather
                        // than returning this box's own ActualBoxSizingHeight as if it were the genuinely
                        // resolved used height. GetBoxHeight is called well before this box's own content
                        // layout has necessarily finished settling ActualBoxSizingHeight in every caller
                        // (e.g. a subgrid's own cross-size pass), and ApplyHeight's null branch
                        // deliberately falls back to a Math.Max against the box's CURRENT ActualBottom
                        // instead of overwriting it - assigning a real (but possibly still-stale) number
                        // here would make ApplyHeight overwrite that live value with this stale one
                        // instead, which is exactly what regressed
                        // css-grid/subgrid/standalone-axis-size-009 (a subgrid's `height: 100%` against its
                        // auto-height standalone-axis container collapsed to 0 instead of the 200px its
                        // child content needed).
                        return null;
                    }
                    // Otherwise `min-height` is a separate property from `height` and still has to clamp
                    // the used height even when `height` itself resolves to auto (CSS 2.1 §10.7): `height`
                    // is left at its content-driven value (ActualBoxSizingHeight) and falls through to the
                    // min-height clamp below exactly as an ordinary `height: auto` box does, so a cell with
                    // an unresolvable `height: 100%` and a `min-height` still grows to it instead of
                    // collapsing to its unclamped content height.
                }
                else
                {
                    height = CssValueParser.ParseLength(box.Height, heightBasis, box) + box.ActualBoxSizeIncludedHeight;
                }
            }
            else if (box.Position.Value is PositionMode.Absolute
                     && box.Top.Value.IsValue && box.Bottom.Value.IsValue
                     && box.DerivedStyle.ActualDisplay is not Keywords.Table
                     && heightBasisIsCalculated)
            {
                // CSS 2.1 §10.6.4: an absolutely-positioned box with auto height but both `top` and `bottom`
                // set (a table keeps the height its rows give it, as in a browser) fills the space between them in the containing block. The counterpart of the §10.3.7
                // width rule above; sizes a Charts.css area/line `td::before` (auto height, `inset: 0`) to
                // its cell's height.
                var top = CssValueParser.ParseLength(box.Top.Value.Value!.Value, heightBasis, box);
                var bottom = CssValueParser.ParseLength(box.Bottom.Value.Value!.Value, heightBasis, box);
                // Over-constrained fill clamps to 0 (a used height is never negative), per CSS 2.1 §10.6.4.
                height = Math.Max(0, heightBasis - top - bottom - box.ActualMarginTop - box.ActualMarginBottom);
            }
            else if (TryGetAspectRatioHeight(box, out var ratioHeight))
            {
                // CSS Box Sizing 4 §5: with a preferred aspect-ratio and an auto height, the height is
                // computed from the (definite) width via the ratio. This is what gives a Charts.css
                // `tbody { aspect-ratio: … }` its height, from which the bars take their percentage heights.
                height = ratioHeight;
            }

            if (CanApplyMinHeightClamp(box, heightBasisIsCalculated))
            {
                var minHeight = CssValueParser.ParseLength(box.MinHeight, heightBasis, box) + box.ActualBoxSizeIncludedHeight;

                if (minHeight > height)
                {
                    height = minHeight;
                }
            }

            return height;
        }

        /// <summary>
        /// A narrow row-axis counterpart to <see cref="GetBoxHeight"/>, added for
        /// <see cref="CssLayoutEngineTable"/>'s own row-height enforcement (CSS 2.1 §17.5.3) on a
        /// <c>writing-mode: vertical-rl</c>/<c>vertical-lr</c> table, where the row axis is physical
        /// <c>width</c> rather than physical <c>height</c> - see the writing-mode remarks at the top of
        /// that class. Deliberately scoped to only what
        /// <see cref="CssLayoutEngineTable.TryComputeRowHeightRedistribution"/> and its own
        /// <c>RowHeightFloor</c> need: a definite <c>width</c>/<c>min-width</c> parsed against
        /// <paramref name="box"/>'s percentage base, clamped by <c>max-width</c>.
        /// </summary>
        /// <remarks>
        /// Deliberately does NOT port two of <see cref="GetBoxHeight"/>'s branches:
        /// <list type="bullet">
        /// <item>the initial-containing-block pinning (<c>box == box.ContainingBlock</c>), meaningful only
        /// for the true document root - never a table or table-row box;</item>
        /// <item>the absolutely-positioned <c>top</c>/<c>bottom</c>-fill rule (CSS 2.1 §10.6.4's width
        /// counterpart), unreachable here since a table/row box is always in-flow or floated, never
        /// absolutely positioned, under CSS 2.1's table box model.</item>
        /// </list>
        /// A future generalization of this method to other box kinds needs to add those back
        /// deliberately, rather than inherit them silently from this narrower purpose.
        /// </remarks>
        /// <returns>
        /// The resolved border-box width, or null when <paramref name="box"/> has neither a definite
        /// <c>width</c> nor a definite <c>min-width</c> - mirroring <see cref="GetBoxHeight"/>'s own
        /// null-for-auto contract for its own explicit-height branch.
        /// </returns>
        public static double? GetBoxWidth(CssBox box)
        {
            var basis = PercentageBase(box).AvailableWidth;

            var hasExplicitWidth = CssValueParser.IsValidLength(box.Width);
            var hasExplicitMinWidth = box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth);

            if (!hasExplicitWidth && !hasExplicitMinWidth) return null;

            double width = hasExplicitWidth
                ? CssValueParser.ParseLength(box.Width, basis, box) + box.ActualBoxSizeIncludedWidth
                : 0;

            // Max-width clamps before min-width, so min-width still wins on conflict per CSS 2.1 §10.4 -
            // the same order the existing async GetBoxWidth(Canvas, CssBox, double?) overload already
            // uses.
            if (CssValueParser.IsValidLength(box.MaxWidth))
            {
                var maxWidth = CssValueParser.ParseLength(box.MaxWidth, basis, box) + box.ActualBoxSizeIncludedWidth;
                width = Math.Min(width, maxWidth);
            }

            if (hasExplicitMinWidth)
            {
                var minWidth = CssValueParser.ParseLength(box.MinWidth, basis, box) + box.ActualBoxSizeIncludedWidth;
                width = Math.Max(width, minWidth);
            }

            return width;
        }

        /// <summary>
        /// True when the box has a definite used height: a non-percentage length, or a percentage resolved
        /// against a height-definite containing block. A percentage against an indefinite (auto-height)
        /// containing block is NOT definite — CSS Box Sizing 4 §5 treats it as automatic. Recurses through
        /// <see cref="IsHeightDefinite"/> rather than reading a cached flag — see that method's own remarks
        /// for why this is safe to call at any point during layout.
        /// </summary>
        internal static bool HasDefiniteHeight(CssBox box)
        {
            if (box.HoldsAPositionedReplacedElement) return true;
            if (!CssValueParser.IsValidLength(box.Height)) return false;
            if (!CssValueParser.DependsOnPercentage(box.Height)) return true;

            // A fixed box's percentage height resolves against the page area (CSS 2.1 §10.1: the initial
            // containing block), which always has a definite height - the same basis GetBoxHeight's own
            // isFixedToPage branch uses. PercentageBase would instead hand back the nearest in-flow block
            // container, which says nothing about what a fixed box actually resolves against. This case
            // became reachable when CssBox.ResolvePositionedAutoBlockMargins started asking (§10.6.4 is
            // written for absolute and fixed alike); TryGetAspectRatioWidth, the original caller, only ever
            // runs for absolute boxes.
            if (box.Position.Value is PositionMode.Fixed && box.HtmlContainer is not null) return true;
            if (box.Position.Value is PositionMode.Absolute) return true;

            return IsHeightDefinite(PercentageHeightBase(box));
        }

        /// <summary>
        /// True when a box's used height is "specified explicitly" per CSS 2.1
        /// <see href="https://www.w3.org/TR/CSS21/visudet.html#the-height-property">§10.5</see> / CSS
        /// Sizing 3 <see href="https://www.w3.org/TR/css-sizing-3/#definite">§4</see>'s "definite size" —
        /// computable purely from the box's own declared height and, recursively, its containing block's
        /// own definiteness, with no dependency on any bottom-up-resolved value except an
        /// already-top-down-resolved width (for the aspect-ratio branch, since CSS width is always resolved
        /// before a box's own content is laid out) and, once a flex/grid layout algorithm has resolved a
        /// stretched/main-axis height for this box this pass, <see cref="CssBox.AlgorithmicDefiniteHeight"/>.
        /// Safe to call at ANY point during layout, including before this box's own content — or any
        /// ancestor's — has been processed.
        /// </summary>
        /// <remarks>
        /// Replaces the old <c>CssBox.IsHeightCalculated</c> cached field (removed), which was only ever
        /// written bottom-up, in each box's own post-content layout epilogue — so it could only be trusted
        /// once <c>ApplyHeight</c> had already run for every relevant ancestor, which for many callers
        /// (an inline-flowed atomic inline-level box's own percentage-height resolution among them, issue
        /// <see href="https://github.com/jhaygood86/PeachPDF/issues/1167">#1167</see>) is later than the
        /// point at which the answer is actually needed. Definiteness does not require layout to have
        /// happened at all — CSS Sizing 3 §4 defines it recursively over the box tree's own declared sizes
        /// — so this is a from-scratch, on-demand computation instead of a cache read.
        /// <para>
        /// Equivalent by construction to what the old field was assigned exactly once, in
        /// <c>ApplyHeight</c>: <c>isRootWithPageHeight || isDefiniteHeight || isRatioHeight</c>, where
        /// <c>isDefiniteHeight = HasDefiniteHeight(box)</c> and <c>isRatioHeight = !isDefiniteHeight &amp;&amp;
        /// TryGetAspectRatioHeight(box, out _)</c>. Since the two are OR'd, the <c>!isDefiniteHeight</c>
        /// guard on the ratio term is redundant in the union - this method is exactly that simplified
        /// expression, with <see cref="HasDefiniteHeight"/>'s own recursive tail changed to call this
        /// method instead of reading the old field.
        /// </para>
        /// </remarks>
        internal static bool IsHeightDefinite(CssBox box)
        {
            // Terminates the recursion unconditionally, not only when HtmlContainer is set: CssBox.
            // ContainingBlock returns `this` for ANY box with no ParentBox (not just the true, attached
            // root), so without this a detached box (no HtmlContainer, e.g. one built for a standalone
            // measurement/unit test) with a percentage Height would recurse into itself forever via
            // HasDefiniteHeight -> IsHeightDefinite(PercentageBase(box) == box). A detached box has no
            // page to be definite against, so it correctly answers false here rather than looping.
            if (box == box.ContainingBlock) return box.HtmlContainer is not null;
            if (box.AlgorithmicDefiniteHeight is not null || box.InlineExtentGivenByItsContainer is not null) return true;
            if (HasDefiniteHeight(box)) return true;
            return TryGetAspectRatioHeight(box, out _);
        }

        /// <summary>
        /// The box's own definite border-box height, resolved purely from its declared height chain
        /// (CSS 2.1 §10.5, §10.7's min/max-height clamps, CSS Sizing 3 §4, and a flex/grid algorithm's
        /// <see cref="CssBox.AlgorithmicDefiniteHeight"/>) — the value-returning twin of
        /// <see cref="IsHeightDefinite"/>. Returns <c>null</c> exactly when <see cref="IsHeightDefinite"/>
        /// is false, OR when <paramref name="box"/> is one of two kinds whose final used height can still
        /// grow past this value even though it is "definite" by declaration: a <c>table</c>/<c>inline-table</c>
        /// box itself, which CSS 2.1 §17.5.3 can grow past its own declared <c>height</c> to fit its rows'
        /// natural total, or a box whose height comes from a preferred <c>aspect-ratio</c> (not from its own
        /// <c>height</c> declaration, and not from a flex/grid algorithm, which is its own, later-checked,
        /// always-authoritative sizing model — see below) while also establishing an independent formatting
        /// context that could still grow it past that ratio-derived value from a contained float (CSS 2.1
        /// §10.6.7) — the same condition <see cref="ApplyHeight"/>'s own float-containment growth is gated
        /// on (<c>!isDefiniteHeight</c>, i.e. <see cref="HasDefiniteHeight"/> is false; a box whose OWN
        /// <c>height</c> is genuinely declared is never grown past it by §10.6.3 regardless of floats, so
        /// only the ratio case needs this carve-out). For exactly those two kinds, callers must fall back to
        /// the existing (already-correct, if bottom-up-only) <c>CssBox.Size.Height</c> read; every other
        /// box's definite height is fully static and this never needs that fallback.
        /// <para>
        /// A table CELL is deliberately NOT one of those two kinds, even though its own used height can
        /// likewise grow past its declared <c>height</c> once its row equalizes every cell to the row's
        /// tallest (CSS 2.1 §17.5.3) — a growth this method still cannot predict, since the row's final
        /// height is only known after every cell in it has been laid out once. css-tables-3's own
        /// "percentage sizing of table cell children" rule is that a cell's DESCENDANTS resolve a
        /// percentage height against the cell's own declared height specifically, not against that larger,
        /// row-equalized one (confirmed by WPT's own <c>percent-height-replaced-in-percent-cell-003/004</c>:
        /// a sibling cell forces the row taller than either cell declares, and the percentage still resolves
        /// against the shorter cell's own declared number, not the row's eventual height) - so returning the
        /// declared value here for a cell with a genuinely definite own <c>height</c> is exactly the basis a
        /// descendant's percentage should use, not an approximation of a still-unknown final size. A cell
        /// whose own <c>height</c> is <c>auto</c> has no declared value to return this way; its real used
        /// height can only come from the table's own §17.5.3 row-height distribution, fully resolved only
        /// after this cell's own content (and so its descendants' percentage heights) has already been laid
        /// out once - a genuine second-pass re-resolution this method does not attempt, so it still returns
        /// null for that case (via the ordinary <see cref="HasDefiniteHeight"/> check below) and the caller's
        /// existing <c>Size.Height</c> fallback applies, same as before.
        /// </para>
        /// <para>
        /// A flex/grid algorithm's own resolved height (<see cref="CssBox.AlgorithmicDefiniteHeight"/>) is
        /// checked <i>before</i> the box's own declared <c>Height</c>, not after: for a flex item, the
        /// algorithm's resolved main/cross size is always authoritative over the raw declaration once the
        /// algorithm has run (flex-grow/flex-shrink can make the two genuinely differ — e.g. a
        /// column-direction item declaring <c>height: 20%</c> with <c>flex-grow: 1</c> and no siblings
        /// flex-grows to fill 100% of the container, not 20%), and unlike ordinary block auto-sizing, a
        /// flex/grid item's used cross/main size does not get further grown by a float inside the item's
        /// own content the way §10.6.7's ordinary auto-height-block rule does — so it needs no
        /// independent-formatting-context carve-out either, even though a flex/grid item is itself always
        /// an independent-formatting-context box. This ordering matches <see cref="IsHeightDefinite"/>'s
        /// own — the two must agree on priority, not just on the final boolean, since a caller resolving a
        /// percentage basis needs the same value <see cref="IsHeightDefinite"/> promised was available.
        /// </para>
        /// </summary>
        internal static double? ResolveDefiniteHeightValue(CssBox box)
        {
            if (box.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.InlineTable)
                return null; // §17.5.3 row-height distribution can grow this past its own declared height

            // See IsHeightDefinite's own remarks on why this terminates unconditionally, not only when
            // HtmlContainer is set.
            if (box == box.ContainingBlock)
                return box.HtmlContainer?.FirstPageBandHeight;

            // In vertical text a block is as long as the one around it makes it, which stated that with its limits taken into account.
            if (box.InlineExtentGivenByItsContainer is { } stated && box.AlgorithmicDefiniteHeight is null) return stated;

            // The percentage basis for box's own Height/MinHeight/MaxHeight alike — computed at most once
            // per property (not per read) since none of them can change within this call. A fixed box
            // resolves against the page band (CSS 2.1 §10.1, mirroring GetBoxHeight's own isFixedToPage
            // branch); an absolutely-positioned box's own percentage height is deliberately left
            // unresolved here (returns null, so the caller falls back to a live Size.Height read) — this
            // IS reachable (an absolutely-positioned box can appear anywhere in a PercentageBase chain,
            // e.g. nested position:absolute ancestors), not merely a defensive unreachable branch;
            // resolving it properly needs GetBoxHeight's own nearest-positioned-ancestor basis logic, a
            // separate, addressable follow-up rather than a blocker for the common in-flow case.
            double? PercentageHeightBasis() => box.Position.Value switch
            {
                PositionMode.Fixed when box.HtmlContainer is not null
                    => box.HtmlContainer.FirstPageBandHeight,
                PositionMode.Absolute => null,
                _ => DefiniteContentHeightOf(PercentageHeightBase(box)),
            };

            double? declared = null;

            if (box.AlgorithmicDefiniteHeight is { } algoHeight)
            {
                declared = algoHeight;
            }
            else if (HasDefiniteHeight(box))
            {
                if (!CssValueParser.DependsOnPercentage(box.Height))
                {
                    declared = CssValueParser.ParseLength(box.Height, 0, box) + box.ActualBoxSizeIncludedHeight;
                }
                else if (PercentageHeightBasis() is { } heightBasis)
                {
                    declared = CssValueParser.ParseLength(box.Height, heightBasis, box) + box.ActualBoxSizeIncludedHeight;
                }
            }
            else if (DomUtils.EstablishesIndependentFormattingContext(box))
            {
                // §10.6.7 float-containment growth could still apply on top of a ratio-derived height for
                // a box whose OWN Height isn't itself definite - see this method's own remarks.
                return null;
            }
            else if (TryGetAspectRatioHeight(box, out var ratioHeight))
            {
                declared = ratioHeight;
            }

            if (declared is null) return null;

            // CSS 2.1 §10.7: an unconditional min-height floor, then a max-height shrink that re-floors
            // by the same min-height on conflict. minHeightValue is resolved once and reused for both
            // steps rather than re-derived; if a percentage min/max-height's own basis can't be statically
            // resolved (the box's containing block is itself a table cell, or an absolutely-positioned
            // box — see PercentageHeightBasis's own remarks), the whole result is unknowable statically,
            // so this returns null (the caller falls back to a live read) rather than silently skipping
            // just that one clamp and risking an under- or over-clamped value.
            double? minHeightValue = null;

            if (CssValueParser.IsValidLength(box.MinHeight))
            {
                double? minBasis = CssValueParser.DependsOnPercentage(box.MinHeight) ? PercentageHeightBasis() : 0;
                if (minBasis is null) return null;
                minHeightValue = CssValueParser.ParseLength(box.MinHeight, minBasis.Value, box) + box.ActualBoxSizeIncludedHeight;
            }

            if (minHeightValue is { } floor && floor > declared) declared = floor;

            if (CssValueParser.IsValidLength(box.MaxHeight) && !box.IsTableCell)
            {
                double? maxBasis = CssValueParser.DependsOnPercentage(box.MaxHeight) ? PercentageHeightBasis() : 0;
                if (maxBasis is null) return null;
                var maxHeight = CssValueParser.ParseLength(box.MaxHeight, maxBasis.Value, box) + box.ActualBoxSizeIncludedHeight;

                if (declared > maxHeight)
                {
                    declared = maxHeight;
                    if (minHeightValue is { } reflow && declared < reflow) declared = reflow; // min wins on conflict
                }
            }

            return declared;
        }

        /// <summary>
        /// The height of the content box of <paramref name="block"/>, which the percentages of what is in it refer to (CSS 2.1 section 10.1), where it is known before its content is
        /// laid out (<see cref="ResolveDefiniteHeightValue"/>, which gives the height of its border box).
        /// </summary>
        internal static double? DefiniteContentHeightOf(CssBox block) => ResolveDefiniteHeightValue(block) is { } height ? WithoutVerticalEdges(block, height) : null;

        /// <summary><see cref="DefiniteContentHeightOf"/>, or the height the content box has now where that says nothing.</summary>
        internal static double ContentHeightOf(CssBox block) => DefiniteContentHeightOf(block) ?? WithoutVerticalEdges(block, block.ActualBoxSizingHeight);

        private static double WithoutVerticalEdges(CssBox block, double height) =>
            Math.Max(0, height - block.ActualBorderTopWidth - block.ActualPaddingTop - block.ActualPaddingBottom - block.ActualBorderBottomWidth);

        public static void ApplyParentHeight(CssBox box)
        {
            foreach (var childBox in box.Boxes)
            {
                // A table-cell/row/row-group's height is entirely owned by CssLayoutEngineTable's own
                // row-stretch algorithm (CSS2.1 17.5.3: every cell in a row stretches to the row's
                // tallest cell, which can be taller than the cell's own explicit `height` - that
                // property is only one candidate feeding INTO the row's height, not necessarily the
                // final used value). CssLayoutEngineTable.LayoutBodyRow already ran ApplyHeight for
                // this cell's own subtree once, via its cell.PerformLayout(g) call, BEFORE stretching
                // cell.ActualBottom up to match the row - re-running the generic ApplyHeight here
                // (reached because the table box itself flows through this same PerformLayoutImp height
                // pass afterward) would recompute the cell's height from its own explicit `height`
                // alone, discarding that stretch - exactly what made ".third-part" (Acid2's own
                // "gets stretched to fit row" test case) end up 4.5pt short of its row.
                if (childBox.DerivedStyle.ActualDisplay is Keywords.TableCell or Keywords.TableRow
                    or Keywords.TableRowGroup or Keywords.TableHeaderGroup or Keywords.TableFooterGroup)
                {
                    continue;
                }

                ApplyHeight(childBox);
                ApplyParentHeight(childBox);
            }
        }

        public static void ApplyHeight(CssBox box)
        {
            // How long a block of vertical text is along its lines was stated by the one around it before it was laid out, its own height and limits included.
            if (box.StripInlineExtent is { } alongTheLines && box.WritingMode.Value.IsVertical() && box.ParentBox?.WritingMode.Value.IsVertical() == true
                && !box.IsTableCell && box.DerivedStyle.ActualDisplay is not (Keywords.Table or Keywords.InlineTable))
            {
                box.ActualBottom = box.ClientTop + alongTheLines + box.ActualPaddingBottom + box.ActualBorderBottomWidth;
                return;
            }

            box.ResolveCalcSizeHeights();

            var boxHeight = GetBoxHeight(box);
            var height = boxHeight ?? 0;

            // GetBoxHeight already resolves the correct used height when it can (content height for
            // auto, clamped by min-height; the explicit height itself, also clamped by min-height,
            // when set) - assign it directly so a definite height smaller than content actually
            // shrinks ActualBottom instead of leaving it at the content-driven value. Null means
            // GetBoxHeight couldn't resolve a value at all (e.g. a percentage height against an
            // indefinite containing block) - keep the existing Math.Max fallback there so the box
            // keeps its content-driven height instead of collapsing to zero.
            //
            // A table cell is the one box kind §10.6.3's "definite height wins regardless of content"
            // rule does not apply to - CSS 2.1 §17.5.3 makes a cell's own height (before its row even
            // equalizes every cell to the row's tallest) already the greater of its specified height
            // and the minimum height its content requires, so an explicit height smaller than content
            // must never shrink it here. This runs directly on the cell itself (PerformLayoutEpilogue,
            // via cell.PerformLayout - see ApplyParentHeight's own comment on that call), strictly after
            // CreateLineBoxes has already set ActualBottom to the real content bottom, so Math.Max
            // against that value is exactly "at least the content's required height" - the table row
            // loop's later Math.Max across every cell's ActualBottom (CssLayoutEngineTable.LayoutBodyRow)
            // then reconciles the row height from correct per-cell values instead of ones already
            // clipped to their own too-small specified height (issue #729).
            //
            // §17.5.3 makes the SAME "maximum of specified and content" rule apply to the table box
            // itself: "the height of a 'table' element's box is the maximum of the table's specified
            // height and the sum of the row heights". Reached here because this call runs generically on
            // every box in PerformLayoutEpilogue, including a table's own outer box, after
            // CssLayoutEngineTable.Layout has already set ActualBottom from real row geometry - Math.Max
            // against that is exactly "never shrink below the rows' real content", the same carve-out the
            // cell already gets, rather than the general §10.6.3 rule clipping a short explicit height
            // below content that CssLayoutEngineTable.PerformLayout may since have grown to satisfy it
            // (issue #1116).
            //
            // So does a flex or grid item that is a scroll container breaking across pages, with an author height of
            // auto: the commit pass pinned its height to the unbroken measurement, and every break that moved a line to
            // the next page added the strip it left at the foot, so the pinned bottom (and the overflow clip taken from
            // it) ended above its last lines. Each ancestor's height pass reached this box again and wrote the pinned
            // value back over the content's.
            //
            // On a page itself the row's own engine gives the item the height of its broken content (GrowCutLine,
            // GrowCutItem, GrowCutRow) and moves what is below by as much. Grown here already, the item left those
            // nothing to do, and the next row was printed over it.
            var neverShrinksBelowContent = box.IsTableCell
                || box.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.InlineTable
                || HasAutomaticMinimumHeight(box)
                || (box.ItemContentSizeEverPinned
                    && !(PreferredRatioOf(box) is not null && boxHeight is not null)
                    && !(box.HeightBeforeItemPin is { } authoredHeight && CssValueParser.IsValidLength(authoredHeight))
                    && !box.ShrunkByFlexBelowContent
                    && box.HtmlContainer?.CurrentFragmentainer is not { HasOwnBand: false, NestedInAColumn: false }
                    && Fragmentation.MonolithicContent.IsScrollContainer(box)
                    && !Fragmentation.MonolithicContent.IsMonolithic(box));

            // The border and padding are the least a box is tall: css-sizing-3 section 3.3 has the content no less than zero under box-sizing: border-box.
            height = Math.Max(height, box.ActualBorderTopWidth + box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderBottomWidth);

            box.ActualBottom = boxHeight is not null && !neverShrinksBelowContent
                ? box.Location.Y + height
                : Math.Max(box.ActualBottom, box.Location.Y + height);

            // Whether a DESCENDANT's percentage height/min-height/max-height resolves against this box,
            // per CSS 2.1 §10.5: only true when this box's own height is "specified explicitly" (a
            // definite, non-auto length, or a percentage against a containing block that is itself
            // height-definite), or this box is the root/initial containing block (whose used height is the
            // page height regardless of its `height` computed value) — see IsHeightDefinite, which computes
            // this on demand rather than needing it cached here. It must NOT simply mirror "GetBoxHeight
            // returned a usable number" - GetBoxHeight also returns a real number for plain content-driven
            // `height: auto` boxes (e.g. via ActualBoxSizingHeight/Words height), and treating THAT as
            // "definite" incorrectly makes every percentage-height descendant of an auto-height block
            // resolve against that content-driven height instead of being treated as auto (CSS2.1 Acid2
            // test's `.nose { height: 60% }` inside auto-height `.picture` is exactly this trap - it must
            // resolve to `auto`, not to a huge value derived from `.picture`'s own content height).
            var isRootWithPageHeight = box == box.ContainingBlock && box.HtmlContainer is not null;
            var isDefiniteHeight = HasDefiniteHeight(box);

            // Size containment (css-contain-2 §3.1): an auto height is the height of a box with no contents - its contain-intrinsic-height, or nothing - plus its
            // padding and border, however tall what it holds is; the contents are laid out into it and overflow it. A definite height, min-height and max-height
            // still apply below.
            var sizeContainedAutoHeight = !isDefiniteHeight && !isRootWithPageHeight && box.AppliesSizeContainmentInAxis(widthAxis: false);

            if (sizeContainedAutoHeight)
            {
                box.ActualBottom = box.Location.Y + (box.ContainIntrinsicLength(widthAxis: false) ?? 0)
                    + box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderTopWidth + box.ActualBorderBottomWidth;

                if (CssValueParser.IsValidLength(box.MinHeight) && (IsHeightDefinite(box.ContainingBlock) || !CssValueParser.DependsOnPercentage(box.MinHeight)))
                {
                    var minHeightBasis = ContentHeightOf(box.ContainingBlock);
                    box.ActualBottom = Math.Max(box.ActualBottom,
                        box.Location.Y + CssValueParser.ParseLength(box.MinHeight, minHeightBasis, box) + box.ActualBoxSizeIncludedHeight);
                }
            }

            // CSS 2.1 §10.6.7: a box that establishes a formatting context of its own and takes its height
            // from content grows to cover any floating descendant whose bottom margin edge falls below its
            // bottom content edge. This is the whole reason `overflow: hidden` (and a float, an
            // inline-block, an absolutely-positioned box, a flex/grid item...) "contains" its floats while
            // an ordinary block does not - and without it such a box holding nothing but a float came out
            // zero-height, which is what made Acid2's `blockquote.first.one` - the second row of the face,
            // a shrink-wrapped absolutely-positioned box whose only content is one float - invisible: its
            // 2em black side borders had no height to be drawn over.
            //
            // Gated on !isDefiniteHeight, not merely on `height: auto`: an indefinite percentage height is
            // automatic too (the same reading IsHeightDefinite's own aspect-ratio fallback already relies
            // on). A definite height is the used height regardless of content (§10.6.3), float included, so
            // it is left alone; the min/max-height clamps below then apply to the result either way, since
            // §10.6.7's increase is
            // part of computing the auto height rather than something that outranks §10.7.
            if (!sizeContainedAutoHeight && (!isDefiniteHeight || box.DerivedStyle.ActualDisplay == Keywords.TableCell) && !isRootWithPageHeight && DomUtils.ContainsItsFloats(box))
            {
                var lowestFloatBottom = DomUtils.LowestFloatBottomInOwnFormattingContext(box);

                if (!double.IsNegativeInfinity(lowestFloatBottom))
                {
                    box.ActualBottom = Math.Max(box.ActualBottom,
                        lowestFloatBottom + box.ActualPaddingBottom + box.ActualBorderBottomWidth);
                }
            }

            // Unlike min-height/explicit-height (which only ever grow ActualBottom), max-height must be
            // able to shrink the box below its content's natural extent — content simply overflows past
            // ActualBottom, mirroring the existing overflow:hidden clip elsewhere in this engine. Applied
            // last, and min-height wins over it on conflict (CSS 2.1 §10.7).
            var isContainingBlockHeightDefinite = IsHeightDefinite(box.ContainingBlock);

            if (ResolveMaxHeight(box) is { } maxHeight)
            {
                // A capped scroll container that broke across pages reaches its cap where the content it
                // placed adds up to it, not a cap's distance below its first fragment: the strips the breaks
                // skipped are not content (css-break-3 §4's consumed block size).
                var maxBottom = box.Location.Y + maxHeight;

                if (Fragmentation.CappedScrollContainer.IsCapped(box))
                {
                    if (Fragmentation.CappedScrollContainer.CapBottom(box) is { } cappedBottom)
                    {
                        maxBottom = Math.Max(cappedBottom, maxBottom);
                    }
                    else if (box.HtmlContainer is { } html
                        && html.SlotStartingAt(box.Location.Y) != html.SlotStartingAt(box.ActualBottom - 0.01))
                    {
                        // The box broke across pages and its lines have not used up the cap (a widows pull can move
                        // lines over, so the box ends lower than a cap's distance below its top): clamping at that
                        // distance would clip the lines the break moved to the next page.
                        maxBottom = double.PositiveInfinity;
                    }
                }

                if (box.ActualBottom > maxBottom)
                {
                    box.ActualBottom = maxBottom;

                    // min-height wins over max-height on conflict (CSS 2.1 §10.7)
                    if (CssValueParser.IsValidLength(box.MinHeight) &&
                        (isContainingBlockHeightDefinite || !CssValueParser.DependsOnPercentage(box.MinHeight)))
                    {
                        var minHeightBasis = ContentHeightOf(box.ContainingBlock);
                        var minHeight = CssValueParser.ParseLength(box.MinHeight, minHeightBasis, box) + box.ActualBoxSizeIncludedHeight;
                        var minBottom = box.Location.Y + minHeight;

                        if (box.ActualBottom < minBottom)
                        {
                            box.ActualBottom = minBottom;
                        }
                    }
                }
            }

            ApplyQuirksViewportFill(box);
        }

        /// <summary>
        /// The Quirks Mode Standard 3.6 and 3.7: in quirks mode an <c>html</c> element with an <c>auto</c> height is at least as tall as the initial
        /// containing block less its own margins, and a <c>body</c> with an <c>auto</c> height at least as tall as the <c>html</c> element's content box
        /// less its own margins, so the page fills the viewport (here the first page's area), and a background on the body covers it. Only a horizontal
        /// writing mode: the standard leaves two writing modes in one document open.
        /// </summary>
        private static void ApplyQuirksViewportFill(CssBox box)
        {
            if (box.HtmlContainer is not { DocumentMode: DocumentMode.Quirks } container || box.HtmlTag is null
                || CssValueParser.IsValidLength(box.Height) || box.WritingMode.Value.IsVertical())
                return;

            if (container.FirstPageBandHeight is not > 0) return;
            var band = container.FirstPageBandHeight.Value;

            double target;

            if (box.HtmlTag.Name == "html" && box.ParentBox is { IsRoot: true })
            {
                target = band - box.ActualMarginTop - box.ActualMarginBottom;
            }
            else if (box.HtmlTag.Name == "body" && box.ParentBox is { HtmlTag.Name: "html", ParentBox.IsRoot: true } html
                && box.Position.Value is not (PositionMode.Absolute or PositionMode.Fixed)
                && !box.IsFloated && box.DerivedStyle.ActualDisplay != Keywords.Inline)
            {
                // The html element's own height: the one it declares, or the fill it is given just above.
                var htmlBorderBoxHeight = CssValueParser.IsValidLength(html.Height)
                    ? GetBoxHeight(html) ?? 0
                    : band - html.ActualMarginTop - html.ActualMarginBottom;
                var htmlContentHeight = htmlBorderBoxHeight - html.ActualPaddingTop - html.ActualPaddingBottom - html.ActualBorderTopWidth - html.ActualBorderBottomWidth;
                target = htmlContentHeight - box.ActualMarginTop - box.ActualMarginBottom;
            }
            else
            {
                return;
            }

            box.ActualBottom = Math.Max(box.ActualBottom, box.Location.Y + target);
        }

        /// <summary>
        /// The used <c>max-height</c> of <paramref name="box"/> as a distance from its top border edge, or null
        /// when it has none or it cannot be resolved yet (a percentage of an indefinite height).
        /// </summary>
        internal static double? ResolveMaxHeight(CssBox box)
        {
            if (!CssValueParser.IsValidLength(box.MaxHeight)) return null;

            // CSS 2.1 §10.7 leaves the effect of max-height on a table cell undefined, and a cell's height is a minimum (§17.5.3): browsers ignore it.
            if (box.IsTableCell) return null;

            // css-tables-3's own "computing the table height" algorithm has no shrinking step at all - a
            // table's height is always at least the greater of its own specified height and the row
            // grid's natural extent (CSS 2.1 §17.5.3), and max-height cannot cut into that (wpt
            // css-tables/max-height-table: "max-height cannot shrink a table under its intrinsic size").
            if (box.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.InlineTable) return null;

            if (!IsHeightDefinite(box.ContainingBlock) && CssValueParser.DependsOnPercentage(box.MaxHeight)) return null;

            var maxHeightBasis = ContentHeightOf(box.ContainingBlock);

            return CssValueParser.ParseLength(box.MaxHeight, maxHeightBasis, box) + box.ActualBoxSizeIncludedHeight;
        }

        #region Private methods

        /// <summary>The <c>br</c> that <paramref name="lineBreak"/> is of: its text is that of the element or of what is generated in it.</summary>
        private static CssBox? ElementOf(CssRect lineBreak) => lineBreak.OwnerBox switch
        {
            { IsBrElement: true } br => br,
            { ParentBox: { IsBrElement: true } parent } => parent,
            _ => null,
        };

        /// <summary>
        /// Moves the line just opened after the line break <paramref name="br"/> down to the bottom of the floats the break's <c>clear</c> names,
        /// when they reach below it: every float of the formatting context that comes before the break, in <paramref name="blockBox"/> or before it.
        /// </summary>
        private static void ClearAfterBreak(CssBox blockBox, CssBox br, CssLineBoxCoordinates coordinates)
        {
            var clear = br.EffectiveClear;
            var edge = double.NegativeInfinity;

            // Everything before the break inside the block (the earlier children, and the earlier parts of the inline boxes the break is in).
            for (var node = br; node != blockBox && node.ParentBox is { } parent; node = parent)
            {
                edge = Math.Max(edge, LowestFloatBottomInChildren(parent, clear, 0, parent.IndexOfChild(node)));
            }

            edge = Math.Max(edge, LowestFloatBottomBeforeContainingBlock(blockBox, clear));

            if (edge > coordinates.CurrentY + 0.01)
            {
                coordinates.CurrentY = edge;
                coordinates.MaxBottom = Math.Max(coordinates.MaxBottom, edge);
                coordinates.Line.ContentRight = LineContentRightOf(blockBox, edge);
            }
        }

        private static void ClearBox(CssBox box, int currentBoxIdx, CssBox containingBox)
        {
            var clearance = Math.Max(containingBox.ClientTop, box.Location.Y);
            // A float is not held to the containing block's content top: a negative margin-top lets it start above it, as in a browser.
            var floor = box.IsFloated ? box.Location.Y : clearance;

            // The lowest float edge the box clears, apart from the containing block's own content top that
            // `clearance` is seeded with: only a float's edge is clearance (§9.5.2).
            var floatEdge = double.NegativeInfinity;

            // CSS 2.1 §9.5.2: clearance places the cleared box's top border edge even with the float's bottom OUTER (margin) edge, not its
            // border edge - a float with a negative bottom margin (Acid2's ".nose { margin: -2em 2em -1em }") is cleared 1em higher than its
            // visible bottom.
            var earlierEdge = LowestFloatBottomInChildren(containingBox, box.EffectiveClear, 0, currentBoxIdx);

            // And the floats before the containing block itself, in the same formatting context (§9.5.2: every earlier float of the context, whatever
            // box it is in).
            earlierEdge = Math.Max(earlierEdge, LowestFloatBottomBeforeContainingBlock(containingBox, box.EffectiveClear));

            floatEdge = Math.Max(floatEdge, earlierEdge);
            clearance = Math.Max(clearance, earlierEdge);

            // Clearance exists only when a float's margin edge is below where the box would have been (§9.5.2).
            // Not when the box merely sits above its containing block's content top, which `clearance` also
            // folds in: a multi-column child does, and the empty clearing div in it then stopped being
            // collapsed through although no float had cleared it.
            box.HasClearance = floatEdge > box.Location.Y + 0.01;

            // A float's top OUTER edge goes below the bottom outer edges of the floats it clears (CSS 2.1 §9.5.2's last constraint on floats), so
            // its own margin-top sits between the lowest float's edge and its border box, and a negative one reaches back above it. The rule
            // that puts the top BORDER edge at that bottom outer edge is clearance, for a block-level box.
            if (box.IsFloated) clearance = Math.Max(floor, floatEdge + box.ActualMarginTop);

            box.Location = box.Location with { Y = clearance };
        }

        /// <summary>
        /// The lowest bottom outer (margin) edge among the floats <paramref name="box"/> is or holds that a box with <paramref name="clearPropValue"/>
        /// clears, or <see cref="double.NegativeInfinity"/> when it has none. Every level is looked at, down to a box that is a formatting
        /// context of its own: what a float does there stays there (CSS 2.1 §9.4.1), and a float is one, so its contents are not looked into.
        /// </summary>
        /// <param name="box">The box to look in, which may be a float itself.</param>
        /// <param name="clearPropValue">The <c>clear</c> value of the box that is clearing, not the <c>clear</c> of the box searched (usually
        /// <c>none</c>, which would filter nothing): it says which sides' floats count.</param>
        /// <param name="offsetAbove">How far the boxes above <paramref name="box"/>, down from the sibling the clearing box looks into, have been
        /// moved by relative positioning; a float's static bottom is its bottom less those and its own (CSS 2.1 §9.4.3).</param>
        private static double LowestFloatBottomIn(CssBox box, ClearMode clearPropValue, double offsetAbove)
        {
            // A box with nothing in it that is not itself a float (most of the boxes a search visits) has nothing to find.
            if (box.Boxes.Count == 0 && !box.IsFloated) return double.NegativeInfinity;

            // Not content of the flow at all (the same boxes DomUtils.LowestFloatBottomInOwnFormattingContext leaves out): a box that is not
            // displayed is never laid out, and an absolutely positioned one computes to float: none (CSS 2.1 section 9.7).
            if (box.DerivedStyle.ActualDisplay == Keywords.None
                || box.Position.Value is PositionMode.Absolute or PositionMode.Fixed
                || box.IsRunningPositioned)
            {
                return double.NegativeInfinity;
            }

            var offset = offsetAbove + box.RelativeOffsetY;

            if (box.IsFloated)
            {
                switch (box.EffectiveFloatSide)
                {
                    case Floating.Left when clearPropValue is ClearMode.Right:
                    case Floating.Right when clearPropValue is ClearMode.Left:
                        return double.NegativeInfinity;
                }

                // At the static position, so that a float that is itself position:relative clears where it is in the flow (CSS 2.1 §9.4.3).
                return box.ActualBottom - offset + box.ActualMarginBottom;
            }

            if (DomUtils.ContainsItsFloats(box)) return double.NegativeInfinity;

            return LowestFloatBottomInChildren(box, clearPropValue, offset, int.MaxValue);
        }

        /// <summary>
        /// The lowest bottom outer edge among the floats that come before <paramref name="containingBox"/> in its formatting context, which a box
        /// inside it with <paramref name="clearPropValue"/> clears: the earlier siblings of the containing block and of each ancestor above it,
        /// up to the block that establishes the formatting context (whose floats are the only ones in play; a float outside it is not in the
        /// context, CSS 2.1 section 9.4.1). The same climb as <see cref="DomUtils.GetLowestEarlierFloatTop"/>, which measures tops for rule 5.
        /// </summary>
        internal static double LowestFloatBottomBeforeContainingBlock(CssBox containingBox, ClearMode clearPropValue)
        {
            var lowest = double.NegativeInfinity;

            // What the relative offsets of the boxes the cleared box lies in have moved it by: the boxes it lies in are laid out in their moved
            // frame, while an earlier sibling's floats are in their own, so the offset is taken off every float found (CSS 2.1 section 9.4.3).
            var frameOffsetY = 0d;

            for (var reference = containingBox; reference.ParentBox is { } parent; reference = parent)
            {
                // The context ends at its root: nothing outside it is a float of the context. A multi-column container's columns each measure
                // from their own top, so what is before it does not hold a box inside it either.
                if (DomUtils.ContainsItsFloats(reference) || reference.ColumnsBesideFloats is not null) break;

                frameOffsetY += reference.RelativeOffsetY;

                var index = parent.IndexOfChild(reference);

                // A multi-column parent's children are in columns: only the earlier siblings in the column being filled count, which the
                // mark says, and an earlier column's are never in play.
                if (parent.EstablishesMultiColumnContext && parent.CurrentColumnFirstChild is null) break;

                lowest = Math.Max(lowest, LowestFloatBottomInChildren(parent, clearPropValue, -frameOffsetY, index));

                if (parent.EstablishesMultiColumnContext) break;
            }

            return lowest;
        }

        /// <summary>
        /// <see cref="LowestFloatBottomIn"/> over the children of <paramref name="box"/> before the <paramref name="before"/>th, in the column
        /// being filled when <paramref name="box"/> is in the chain of blocks a multi-column container resumes in: a float of an earlier column
        /// is measured from that column's own top, so the search starts at the child this column starts at
        /// (<see cref="CssBox.CurrentColumnFirstChild"/>), plus the floats an earlier column could not hold that were laid out at its top
        /// (<see cref="CssBox.CarriedFloatsInThisColumn"/>), which come before it.
        /// </summary>
        private static double LowestFloatBottomInChildren(CssBox box, ClearMode clearPropValue, double offset, int before)
        {
            var lowest = double.NegativeInfinity;

            var first = box.CurrentColumnFirstChild is { } columnStart ? Math.Max(0, box.Boxes.IndexOf(columnStart)) : 0;

            for (var i = first; i < before && i < box.Boxes.Count; i++)
            {
                lowest = Math.Max(lowest, LowestFloatBottomIn(box.Boxes[i], clearPropValue, offset));
            }

            if (box.CarriedFloatsInThisColumn is { } carried)
            {
                foreach (var carriedFloat in carried)
                {
                    lowest = Math.Max(lowest, LowestFloatBottomIn(carriedFloat, clearPropValue, offset));
                }
            }

            return lowest;
        }

        /// <summary>
        /// The most blockers one float's placement walks past before it stops searching. Every drop moves the float
        /// further down, so a document needs a blocker per attempt; this is far beyond any real one.
        /// </summary>
        internal const int MaxFloatPlacementAttempts = 10_000;

        private static void FloatBoxLeft(CssBox box, CssBox containingBox, double startX, double startY)
        {
            var limitRight = ContentRightOf(containingBox, startY);

            CssFloatCoordinates coordinates = new()
            {
                Left = startX + box.ActualMarginLeft,
                Right = limitRight,
                Top = startY,
                MaxBottom = startY,
                MarginTop = box.ActualMarginTop,
                MarginLeft = box.ActualMarginLeft,
                MarginRight = box.ActualMarginRight,
                ReferenceWidth = box.ActualBoxSizingWidth
            };

            // A negative margin-left can leave a right blocker found again with nothing changed and the float still
            // fitting by the arithmetic below, so the same state would be searched for ever. As in FloatBoxRight, a
            // repeated state sends the float below its blockers.
            HashSet<(double Left, double Right, double Top)> triedPositions = [];
            var attempts = 0;
            var rightMargin = 0d;

            do
            {
                var intersectingFloat = DomUtils.GetFirstIntersectingFloatBox(box, coordinates, box.EffectiveFloatSide);

                if (intersectingFloat is null) break;

                // Backstop for the progress argument above: a placement that has not settled after this many blockers
                // is left where it is, a bounded wrong position instead of a layout that never ends.
                if (++attempts > MaxFloatPlacementAttempts) break;

                switch (intersectingFloat.EffectiveFloatSide)
                {
                    case Floating.Left:
                        coordinates.Left = intersectingFloat.ActualRight - coordinates.BlockerOffsetX + intersectingFloat.ActualMarginRight + box.ActualMarginLeft;
                        break;
                    case Floating.Right:
                        coordinates.Right = intersectingFloat.Location.X - coordinates.BlockerOffsetX - intersectingFloat.ActualMarginLeft;
                        // The blocker was found by its margin box reaching into this float's, so the float's margin-right has to
                        // clear it as well. Without this the float would be judged to fit once and sent down only when the same
                        // state is found again.
                        rightMargin = box.ActualMarginRight;
                        break;
                }

                // The blocker's static bottom, as a relative offset is visual only (CSS 2.1 §9.4.3), and its margin edge: the float goes below the
                // blocker's margin box (rule 8), which the conflict test reads as well, so a blocker the float has been moved below is not found again.
                var blockerStaticBottom = intersectingFloat.ActualBottom - coordinates.BlockerOffsetY + intersectingFloat.ActualMarginBottom;
                if (blockerStaticBottom > coordinates.MaxBottom)
                {
                    coordinates.MaxBottom = blockerStaticBottom;
                }

                if (blockerStaticBottom < coordinates.NextBottom)
                {
                    coordinates.NextBottom = blockerStaticBottom;
                }

                if (coordinates.Left + box.ActualWidth + rightMargin > coordinates.Right + DomUtils.FloatFitTolerance
                    || !triedPositions.Add((coordinates.Left, coordinates.Right, coordinates.Top)))
                {
                    triedPositions.Clear();

                    // The highest place that has room (rule 7), which is below the first blocker to end, not the last.
                    coordinates.DropTo(coordinates.DropEdge);
                    coordinates.NextBottom = double.PositiveInfinity;
                    coordinates.Left = startX + box.ActualMarginLeft;

                    // css-break-3 §5.1: this drop may have carried the float onto a fragmentainer of a
                    // different inline size, so the boundary later iterations test against is re-derived
                    // at the Y it reached, rather than kept from the band the scan opened in. A
                    // uniform-width document re-derives the same number, so nothing changes for it.
                    limitRight = ContentRightOf(containingBox, coordinates.Top);
                    coordinates.Right = limitRight;
                    rightMargin = 0;
                }
            } while (true);

            box.Location = new PaintPoint(coordinates.Left, coordinates.Top);

        }

        private static double EnclosingMulticolRight(CssBox containingBox)
        {
            for (var ancestor = containingBox; ancestor is not null; ancestor = ancestor.ParentBox)
            {
                if (ancestor.EstablishesMultiColumnContext) return ancestor.ClientRight;
            }

            return double.NegativeInfinity;
        }

        private static void FloatBoxRight(CssBox box, CssBox containingBox, double startX, double startY)
        {
            var limitRight = ContentRightOf(containingBox, startY);

            CssFloatCoordinates coordinates = new()
            {
                Left = startX,
                Right = limitRight - box.ActualMarginRight,
                ContainingRight = limitRight,
                MulticolRight = EnclosingMulticolRight(containingBox),
                Top = startY,
                MaxBottom = startY,
                MarginTop = box.ActualMarginTop,
                MarginLeft = box.ActualMarginLeft,
                MarginRight = box.ActualMarginRight,
                ReferenceWidth = box.ActualBoxSizingWidth
            };

            // Blockers on both sides that each move the right edge to a place the other then moves back (two right
            // floats past the containing block's edge, in a column too narrow for either to clear) leave the search
            // in a state it has already been in; the same state finds the same blockers, so it would never end. The
            // float goes below them instead, as it does when it no longer fits beside them.
            HashSet<(double Left, double Right, double Top)> triedPositions = [];
            var attempts = 0;

            do
            {
                var intersectingFloat = DomUtils.GetFirstIntersectingFloatBox(box, coordinates, box.EffectiveFloatSide);

                if (intersectingFloat is null) break;

                // Same backstop as FloatBoxLeft.
                if (++attempts > MaxFloatPlacementAttempts) break;

                // A blocker that is not a float is an inline-level box on the line, which sits at its start (the left, here).
                switch (intersectingFloat.IsFloated ? intersectingFloat.EffectiveFloatSide : Floating.Left)
                {
                    case Floating.Left:
                        coordinates.Left = DomUtils.BlockerRight(intersectingFloat) - coordinates.BlockerOffsetX + intersectingFloat.ActualMarginRight;
                        break;
                    case Floating.Right:
                        // The margin edges meet: this float's border box ends its own margin-right short of
                        // the blocker's margin box. A negative margin-right puts that edge inside the border
                        // box, so the border box ends that far past the blocker; otherwise the same blocker is
                        // found again and the loop never ends.
                        coordinates.Right = intersectingFloat.Location.X - coordinates.BlockerOffsetX - intersectingFloat.ActualMarginLeft
                                            - box.ActualMarginRight;
                        break;
                }

                // The next float goes below the blocker's margin box (CSS 2.1 §9.5.1 rule 8 puts it as high as
                // possible, which is the margin edge, not the border edge), which is also the edge the conflict test
                // reads, so the same blocker is not found again. An inline-level box on the line has no float margin.
                var blockerStaticBottom = DomUtils.BlockerBottom(intersectingFloat) - coordinates.BlockerOffsetY;
                var blockerBottom = blockerStaticBottom + (intersectingFloat.IsFloated ? intersectingFloat.ActualMarginBottom : 0);
                if (blockerBottom > coordinates.MaxBottom)
                {
                    coordinates.MaxBottom = blockerBottom;
                }

                if (blockerBottom < coordinates.NextBottom)
                {
                    coordinates.NextBottom = blockerBottom;
                }

                if (coordinates.Left > coordinates.FloatRightStartX - coordinates.MarginLeft + DomUtils.FloatFitTolerance
                    || !triedPositions.Add((coordinates.Left, coordinates.Right, coordinates.Top)))
                {
                    triedPositions.Clear();

                    // As in FloatBoxLeft: the first blocker bottom that frees room, not the lowest. The left edge the blockers above set is
                    // given up with them, as there: a left float that ended on the way no longer holds this one in.
                    coordinates.DropTo(coordinates.DropEdge);
                    coordinates.NextBottom = double.PositiveInfinity;
                    coordinates.Left = startX;

                    // Re-derive at the band the drop reached (css-break-3 §5.1), mirroring FloatBoxLeft.
                    limitRight = ContentRightOf(containingBox, coordinates.Top);
                    coordinates.Right = limitRight - box.ActualMarginRight;
                }
            } while (true);

            box.Location = new PaintPoint(coordinates.FloatRightStartX, coordinates.Top);
        }

        /// <summary>
        /// FlowBox's per-entry setup, before it walks box's children.
        /// </summary>
        private static bool PrepareFlowBoxEntry(CssBox box, CssBox blockBox, CssLineBoxCoordinates coordinates, int startOrdinal)
        {
            var opensHere = startOrdinal >= coordinates.ResumeOrdinal;

            // Only a box actually opening here may claim the current line as its first: §6.2 gives a
            // sliced box its leading border and padding once, at its true start, and
            // CssLineBox.UpdateRectangle reads this to decide which line gets them. A box whose own
            // first word is the resume word does open here - the line it was entered on in the earlier
            // pass is the one CreateLineBoxes discarded.
            if (opensHere) box.FirstHostingLineBox = coordinates.Line;

            // Inline elements (e.g. <b>/<span>) never get their own PerformLayoutImp call - that only
            // happens for block children (CssBox.PerformLayoutImp's childBox.PerformLayout loop), which
            // is exactly the path skipped when a block's children are ContainsInlinesOnly and flowed
            // here instead. FlowBox's own entry/exit (this method and FinalizeFlowBoxExit below) is the
            // one place that visits every inline box, in DOM order, exactly once - so it's where
            // string-set and named-page registration (normally done near the top/bottom of
            // PerformLayoutImp) have to happen for inline boxes. blockBox itself is excluded since its
            // own PerformLayoutImp already handles it correctly before CreateLineBoxes is even called.
            // Gated on opensHere for the same reason FirstHostingLineBox is above: a pass resuming this
            // box's flow into a later fragmentainer re-enters it from the top (its already-placed words
            // are only skipped by ordinal further down), so without this guard a resumed pass would
            // re-run ApplyStringSet using *this* pass's fresh coordinates - overwriting the box's true
            // position (set when it actually opened) with wherever the resumed fragmentainer happens to
            // start. string-set fires exactly once per box per opening, mirroring a block box's own
            // once-per-_prologueDone guarantee.
            if (opensHere && box != blockBox && !string.IsNullOrEmpty(box.StringSet) && box.StringSet != Keywords.None)
            {
                // Unlike a block box's PerformLayoutPrologue, nothing else withdraws this box's previous
                // registration before FlowBox re-opens it (a multicol measurement pass, a re-banding
                // re-layout, or a column-fill retry all re-run this) - so without unregistering first, a
                // stale entry from an earlier pass survives as an orphan, still eligible to match some
                // page's Y window in MarginBoxRenderer.ResolveNamedString.
                if (box.HasNamedStrings)
                {
                    box.HtmlContainer?.UnregisterNamedStrings(box.NamedStringValues);
                    box.NamedStrings.Clear();
                }

                CssNamedStringEngine.ApplyStringSet(box);

                // ApplyStringSet seeds each NamedString.Y from box.Location.Y, which is meaningless for
                // a plain inline box (only its words get a position; the box itself never does) - it
                // stays at whatever default the box happened to carry, corrupting the page attribution
                // MarginBoxRenderer.ResolveNamedString relies on. coordinates.CurrentY, read here at the
                // exact moment this box opens, is always correct regardless of how far its content later
                // continues - unlike the exit-side correction below (FinalizeFlowBoxExit), which a break
                // inside this box's own content (on this pass or the one that finally completes it, since
                // an in-progress ancestor's own FlowBox call returns before reaching its exit bookkeeping
                // whenever a break occurs anywhere in its recursion - #341) can skip forever, leaving this
                // the only assignment a straddling box is guaranteed to get.
                foreach (var namedString in box.NamedStringValues)
                {
                    namedString.Y = coordinates.CurrentY;
                }
            }

            return opensHere;
        }

        /// <summary>
        /// Assigns <paramref name="child"/>'s used width from its declared one, per
        /// <see href="https://www.w3.org/TR/CSS22/visudet.html#inlineblock-width">CSS 2.1 §10.3.9</see>:
        /// shrink-to-fit sizes a non-replaced inline-block only when its <c>width</c> is <c>auto</c>, and
        /// an explicit width is used as declared.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Nothing else assigns one on this path. An inline-block whose own content is inlines-only is
        /// flowed into <paramref name="parent"/>'s line boxes rather than laid out as a box of its own
        /// (<see cref="FlowAtomicBlockContentChild"/>, which does resolve a width, is only reached when the
        /// box holds block-level content), so <c>width</c> used to size nothing at all: the box painted its
        /// background, border and overflow clip at whatever its content happened to measure — nothing at
        /// all, for an empty one
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1091">#1091</see>).
        /// </para>
        /// <para>
        /// The resolved length is the right value for <see cref="CssBox.Size"/> under either
        /// <c>box-sizing</c>, because <c>Size.Width</c> means whichever one that property selects:
        /// <c>ActualBoxSizeIncludedWidth</c> adds the padding and border back under <c>content-box</c> and
        /// adds nothing under <c>border-box</c>. A percentage resolves against the child box's containing
        /// block using the same page-aware basis as <see cref="GetBoxWidth(Canvas, CssBox, double?)"/>. <c>auto</c> is left alone,
        /// which is exactly the case §10.3.9 hands to shrink-to-fit.
        /// </para>
        /// </remarks>
        /// <param name="child">the box being placed on the line</param>
        /// <param name="parent">
        /// the box whose children are being flowed — <paramref name="child"/> when <c>FlowBox</c> is
        /// iterating over itself, which is not a child placement and so resolves nothing
        /// </param>
        /// <param name="blockTop">
        /// the document Y of the line on which <paramref name="child"/> is being placed, used to select
        /// the containing block's page-aware percentage basis
        /// </param>
        /// <returns>
        /// the used content width, for the caller to reserve on the line — or null when this box is not
        /// one that declares its own width. Read back off the box rather than returned from the arithmetic
        /// above so that both numbers are the one assignment, whichever <c>box-sizing</c> is in play.
        /// </returns>
        private static double? ResolveAtomicInlineDeclaredWidth(CssBox child, CssBox parent, double blockTop)
        {
            if (child.DerivedStyle.ActualDisplay is not Keywords.InlineBlock
                || ReferenceEquals(child, parent)
                || !CssValueParser.IsValidLength(child.Width))
            {
                return null;
            }

            var declared = CssValueParser.ParseLength(
                child.Width, PageAwareWidthBasis(child.ContainingBlock, blockTop), child);

            if (child.BoxSizing.Value is BoxSizingMode.BorderBox)
            {
                // css-ui-3 §6.2: under `border-box` the used width is floored so that the content width
                // cannot become negative - i.e. at the box's own border and padding. Without this the
                // content width below (AvailableWidth) goes negative and the box reserves less room on
                // the line than its own border occupies.
                declared = Math.Max(declared,
                    child.ActualBorderLeftWidth + child.ActualPaddingLeft
                    + child.ActualPaddingRight + child.ActualBorderRightWidth);
            }

            child.Size = new Size(declared, child.Size.Height);
            return child.AvailableWidth;
        }

        /// <summary>
        /// The declared/used <b>border-box</b> height of an inline-flowed atomic inline-level box, from
        /// its own <c>height</c>/<c>min-height</c> — or <c>null</c> when neither applies, meaning the
        /// box's content-derived rectangle stands as-is
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1101">#1101</see>).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Unlike <see cref="ResolveAtomicInlineDeclaredWidth"/>, this does not write
        /// <see cref="CssBox.Size"/> — there is no same-pass consumer on the height axis analogous to the
        /// line's cursor advance on the width axis (the reservation this box's declared width still needs
        /// to make for what follows it on the line); this is a pure computation the caller combines with
        /// the box's own content-derived rectangle height. <see cref="FinalizeFlowBoxExit"/>'s own
        /// <c>MaxBottom</c> line-height correction
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1166">#1166</see>) calls this method
        /// too, so both the line/flow and the painted rectangle stay consistent with exactly one
        /// resolution of "what height did this box declare".
        /// </para>
        /// <para>
        /// A percentage <c>height</c>/<c>min-height</c>
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1167">#1167</see>) resolves against
        /// <see cref="ResolveDefiniteHeightValue"/> when <see cref="IsHeightDefinite"/> says the containing
        /// block's height is definite — both computed purely from declared CSS, on demand, with no
        /// dependency on the containing block's own layout epilogue having run yet (unlike the old
        /// <c>CssBox.IsHeightCalculated</c> cached flag this replaced). When the containing block's height
        /// is genuinely indefinite (content-driven, per CSS 2.1
        /// <see href="https://www.w3.org/TR/CSS21/visudet.html#the-height-property">§10.5</see>), the
        /// percentage correctly has no effect here, same as it never did.
        /// </para>
        /// <para>
        /// <c>max-height</c> is not read, matching <see cref="ResolveAtomicInlineDeclaredWidth"/>'s own
        /// scope, which never reads <c>max-width</c> either — this method only ever grows a box's
        /// rectangle (never shrinks it below its natural content), so a clamp that can shrink the used
        /// value below content, per CSS 2.1 §10.7, would need a different combining rule than the
        /// <c>Math.Max</c> this one uses for <c>min-height</c>.
        /// </para>
        /// </remarks>
        private static double? ResolveAtomicInlineDeclaredHeight(CssBox box)
        {
            double? declared = null;

            if (CssValueParser.IsValidLength(box.Height) &&
                (!CssValueParser.DependsOnPercentage(box.Height) || IsHeightDefinite(box.ContainingBlock)))
            {
                var basis = CssValueParser.DependsOnPercentage(box.Height)
                    ? ContentHeightOf(box.ContainingBlock)
                    : 0; // unused by ParseLength for a non-percentage length
                declared = CssValueParser.ParseLength(box.Height, basis, box) + box.ActualBoxSizeIncludedHeight;
            }

            if (CssValueParser.IsValidLength(box.MinHeight) &&
                (!CssValueParser.DependsOnPercentage(box.MinHeight) || IsHeightDefinite(box.ContainingBlock)))
            {
                var basis = CssValueParser.DependsOnPercentage(box.MinHeight)
                    ? ContentHeightOf(box.ContainingBlock)
                    : 0;
                var minHeight = CssValueParser.ParseLength(box.MinHeight, basis, box) + box.ActualBoxSizeIncludedHeight;
                declared = declared is { } d ? Math.Max(d, minHeight) : minHeight;
            }

            if (declared is not { } result) return null;

            if (box.BoxSizing.Value is BoxSizingMode.BorderBox)
            {
                // css-sizing-3 §6.2, the same floor ResolveAtomicInlineDeclaredWidth applies on the inline
                // axis: a border-box declared height cannot shrink the box below its own border+padding.
                result = Math.Max(result,
                    box.ActualBorderTopWidth + box.ActualPaddingTop
                    + box.ActualPaddingBottom + box.ActualBorderBottomWidth);
            }

            return result;
        }

        /// <summary>
        /// FlowBox's per-exit bookkeeping, once box's content (if any, this pass) has actually been
        /// placed and coordinates reflects where it landed.
        /// </summary>
        private static void FinalizeFlowBoxExit(CssBox box, CssBox blockBox, CssLineBoxCoordinates coordinates, bool opensHere, int startOrdinal, double startX, double startY)
        {
            // FlowBox's per-child loop pre-shifts CurrentY by box's own border-top+padding-top before
            // recursing into an atomic inline-level (display:inline-block) box's content (issue #333),
            // so when this box was reached that way, `startY` (captured at this call's own entry) names
            // the CONTENT box's top, not the border box's - while ActualHeight below is a border-box
            // measurement. The two fallbacks that follow reconstruct this box's own border-box rectangle
            // from `startY`/`ActualHeight`, so they must undo that shift first, or they double-count the
            // top inset on top of what ActualHeight already carries. A zero inset (no border/padding, or
            // a display this box's own pre-shift never applies to) leaves this a no-op.
            var trueStartY = box.DerivedStyle.ActualDisplay is Keywords.InlineBlock
                ? startY - (box.ActualBorderTopWidth + box.ActualPaddingTop)
                : startY;

            // handle height setting: the flowed content came out shorter than the box's own
            // declared height (e.g. an inline-block button whose vertical padding exceeds its one
            // small-font text line, or a declared `height`/`min-height` per #1166), so extend
            // MaxBottom to cover the box's full height from where it started. This must be
            // trueStartY-anchored: the old
            // `MaxBottom = ActualHeight - (MaxBottom - startY)` form assigned the deficit as an
            // ABSOLUTE document Y (a tiny value near the page top), dragging MaxBottom above
            // startY - when such a box was a block's last/only inline content, the block's
            // resulting ActualBottom landed above its own top (negative height), and paint-time
            // visibility culling then dropped the block's whole subtree (buttons styled like the
            // showcase's themeable-card "Learn More" were never painted at all).
            //
            // Restricted to non-plain-inline boxes: per CSS2.1 §10.8.1, the vertical padding/
            // border of a non-replaced `display: inline` box does not influence line box height
            // at all (it paints, overflowing the line, without taking vertical space) - only an
            // atomic inline-level box (inline-block/inline-table) contributes its full margin box
            // to the line it sits on (CSS2.1 §10.8: "For replaced elements, inline-block elements,
            // and inline-table elements, this is the height of their margin box").
            //
            // Compares against ResolveAtomicInlineDeclaredHeight(box), not box.ActualHeight
            // (Size.Height + ActualBoxSizeIncludedHeight): Size.Height is never assigned for an
            // inline-flowed inline-block (#1166), so box.ActualHeight was always just its own
            // border+padding here, regardless of any declared height/min-height - this branch was
            // dead in exactly the case it was meant to cover. ResolveAtomicInlineDeclaredHeight
            // resolves the actual declared border-box height/min-height (including, once #1167
            // extends it, a percentage against a definite containing block) with no dependency on
            // Size.Height ever being set.
            //
            // Like the width branch below, this compares an advance measured in this pass against the
            // box's whole height, so it only means anything for a box this pass both opened and
            // finished. For one it merely walked through the deficit is the box's entire height, which
            // it would then add to the flow all over again.
            //
            // And never for the flow root itself (box == blockBox): CreateLineBoxes flows every block,
            // grid item, flex item and table cell holding inline content as FlowBox(blockBox, blockBox), so
            // this exit runs for the root too. Its own declared height/min-height is applied by
            // ApplyHeight/GetBoxHeight (min-height, max-height, the table cell's own maximum), and its
            // startY is the CONTENT edge while ResolveAtomicInlineDeclaredHeight answers in border-box
            // terms - so comparing them here counted the root's vertical padding and border twice (a
            // padded one-line block came out P + max(content, declared) tall, since the caller adds the
            // bottom padding and border to MaxBottom again). Only a NESTED atomic inline is compared.
            if (box != blockBox && opensHere && box.DerivedStyle.ActualDisplay is not Keywords.Inline
                && ResolveAtomicInlineDeclaredHeight(box) is { } declaredFlowHeight
                && !TryGrowLineForBaselessAtomic(coordinates, box, blockBox, declaredFlowHeight))
            {
                // A box aligned to the line's top or bottom does not sit on the baseline, so its declared height cannot grow the line from there (the
                // baseline-aligned case above): the line has to be at least as tall as the box (CSS 2.1 section 10.8.1), as for an image aligned the same way.
                if (EffectiveVerticalAlignOf(box, coordinates.Line, out _).Value is { IsValue: false, Keyword: VerticalAlignment.Top or VerticalAlignment.Bottom } edgeAlign)
                {
                    var line = coordinates.Line;
                    var marginBoxHeight = declaredFlowHeight + Math.Max(0, box.ActualMarginTop) + Math.Max(0, box.ActualMarginBottom);
                    if (edgeAlign.Keyword is VerticalAlignment.Top)
                        line.TopAlignedAtomicHeight = Math.Max(line.TopAlignedAtomicHeight, marginBoxHeight);
                    else
                        line.BottomAlignedAtomicHeight = Math.Max(line.BottomAlignedAtomicHeight, marginBoxHeight);

                    // A line holding nothing else still has its strut (the same floor TryGrowLineForBaselessAtomic gives it).
                    var held = line.BaselineAlignedExtent ?? line.BaselineExtent
                               ?? (SizesLinesTheQuirkyWay(blockBox) ? default : HalfLeadingExtentOf(blockBox.ActualFont, blockBox.ActualLineHeight));
                    CommitLineExtent(coordinates, held);
                }

                // A raised box reaches that much further above the line it was placed in. The line holds the box's margin box (§10.8.1), so the bottom margin
                // adds to what it needs (a negative one is not modelled here); the top margin is above trueStartY already.
                var needed = declaredFlowHeight + Math.Max(0, box.ActualMarginBottom) + Math.Max(0, CumulativeRaiseOf(box, blockBox));

                if (coordinates.MaxBottom - trueStartY < needed)
                {
                    coordinates.MaxBottom = trueStartY + needed;
                }
            }

            // handle width setting
            //
            // Only for a box this pass both opened and finished. Whether a box's content came out
            // narrower than its declared width is a question about the whole box, and `CurrentX - startX`
            // only measures it when the whole box went through this pass: a box the pass merely walked
            // through has a delta of zero (its words are skipped, and its spacing is suppressed above),
            // and one that began pages ago has a delta covering only the part that landed here. Either
            // way the branch fires spuriously - registering a rectangle at this page's coordinates for a
            // box whose real extent is elsewhere, which AssignRectanglesToBoxes then merges into the
            // box's own rectangle for the line. A box that opens here but breaks again never reaches
            // this point, since FlowBox returns as soon as the break is recorded.
            // Both sides of the comparison are CONTENT widths, and that is the whole of it. `startX` is
            // this box's content-box left edge - FlowBox's per-child dispatch adds a child's leftSpacing
            // (margin+border+padding) to the cursor BEFORE recursing into it - and `rightSpacing` is
            // added by that same dispatch AFTER this runs, so the span measured here begins and ends at
            // the content box. `box.ActualWidth` is the BORDER-box width (Size.Width + padding + border,
            // see ActualBoxSizingWidth), so comparing a content advance against it made every inline
            // carrying left padding or a left border look narrower than it really was by exactly that
            // padding and border - and the correction below then added them to the line a second time,
            // pushing everything after the box right by one padding+border (issue #1093).
            // `Size.Width` is the declared content width this branch is actually about; for a plain
            // inline it is 0, so the branch now correctly does nothing at all - and an inline-block,
            // the one inline-level display that does declare a width and still reaches here, is taken
            // by the branch above instead (see ReserveAtomicInlineUsedWidth for the two things it needs
            // that this does not do).
            var usedContentWidth = coordinates.CurrentX - startX;

            if (opensHere && box.DerivedStyle.ActualDisplay is Keywords.InlineBlock)
            {
                ReserveAtomicInlineUsedWidth(box, coordinates, startOrdinal, startX, trueStartY, usedContentWidth);
            }
            else if (opensHere && box.IsInline && 0 <= usedContentWidth && usedContentWidth < box.Size.Width)
            {
                // hack for actual width handling
                coordinates.CurrentX += box.Size.Width - usedContentWidth;

                // The rectangle is the box's BORDER box - it is what the background and border paint
                // from - so it starts one border+padding back from the content edge `startX` names.
                // Margin is excluded on both counts, since ActualWidth does not include it either.
                coordinates.Line.Rectangles.Add(box, new Rect(
                    startX - box.ActualBorderLeftWidth - box.ActualPaddingLeft,
                    trueStartY, box.ActualWidth, box.ActualHeight));
            }

            // handle box that is only a whitespace
            //
            // ...unless the cursor is still at the beginning of a line, where
            // https://www.w3.org/TR/css-text-3/#white-space-phase-2 removes a collapsible space
            // sequence outright. The advance is only ever collapsible white space to begin with (a
            // preserved one arrives as a real IsSpaces word, which leaves Words.Count non-zero and
            // so never reaches here), so no white-space test is needed alongside the line-start one.
            // Source formatted across lines is what produces it: the newline between a `<br>` and the
            // element after it used to indent the whole line it opened by one space (issue #1087).
            if (opensHere && box.Text is { Length: > 0 } && string.IsNullOrWhiteSpace(box.Text) && !box.IsImage && box.IsInline && box.Boxes.Count == 0 && box.Words.Count == 0
                && !HoldsNoContentYet(coordinates))
            {
                coordinates.CurrentX += box.ActualWordSpacing;

                // This advance belongs to no word at all - neither neighbour records it in its own
                // HasSpaceAfter/HasSpaceBefore - so the next word placed would otherwise read as
                // contiguous with the previous one. It is a real word separator, and
                // `<span>AA</span> <span>BB</span>` is exactly the common markup that produces it.
                coordinates.PendingWordSeparator = true;
                coordinates.PendingWordSeparatorStyle = box;
            }

            // Finalize what was captured at entry, now that this box's content has actually been placed
            // and coordinates.CurrentY reflects where it landed - mirrors CssBox.PerformLayoutImp's own
            // late-stage Y-correction (done there once Location is final), which a plain inline box
            // never gets a Location for in the first place. Gated on opensHere for the same reason as
            // the entry-side guard in PrepareFlowBoxEntry: a pass merely resuming this box's
            // already-placed content into a later fragmentainer must not re-stamp its NamedStrings' Y
            // to wherever *this* pass's cursor happens to sit (typically the resumed fragmentainer's own
            // top, since the walk hasn't advanced past already-placed words yet) - that would discard
            // the box's true position from when it actually opened.
            //
            // `page` is deliberately NOT registered for an inline box here (issue #149): per css-page-3
            // §7.2, `page` only applies to boxes that create class-A break points, which are block-level
            // by definition - an inline box is not one, so registering it was already spec-marginal, and
            // doing so at its own (unsnapped, mid-line) Y made it a real source of corruption on its own
            // (see .claude/recent-fixes/2026-08-02-inline-string-set-and-named-page-corruption-across-reflow.md,
            // whose unregister-before-register/opensHere fixes protected this dead-end registration
            // along with the still-needed NamedStrings one above).
            if (opensHere && box != blockBox && box.HasNamedStrings)
            {
                foreach (var namedString in box.NamedStringValues)
                {
                    namedString.Y = coordinates.CurrentY;
                }
            }

            // The mirror of the entry guard: a box this pass placed nothing for closed in an earlier
            // fragmentainer, and its last hosting line is the one it closed on there. Nothing reads a
            // clobbered value today - BubbleRectangles never reaches such a box on this page's lines,
            // and earlier lines are not re-finalized - but that is a property of two other methods, not
            // an invariant of this pair, and #336's whole difficulty was that one half of it could not
            // be trusted.
            if (coordinates.PlacedSince(startOrdinal)) box.LastHostingLineBox = coordinates.Line;
        }

        /// <summary>
        /// <see cref="FinalizeFlowBoxExit"/>'s width handling for an atomic inline-level box, per
        /// <see href="https://www.w3.org/TR/CSS22/visudet.html#inlineblock-width">CSS 2.1 §10.3.9</see>:
        /// such a box occupies its own used width, and paints its border box at that width whether or not
        /// its content fills it. The declared width was assigned to <see cref="CssBox.Size"/> before this
        /// box's content was placed (<see cref="ResolveAtomicInlineDeclaredWidth"/>).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Two things separate this from the plain-inline branch beside it, which is otherwise the same
        /// idea. First, <c>Size.Width</c> is the <i>border</i>-box width under
        /// <c>box-sizing: border-box</c>, so it is not the width to reserve between a content-box left
        /// edge and a trailing spacing the caller adds afterwards; <see cref="CssBox.AvailableWidth"/> is,
        /// under either value. Second, that branch states the box's rectangle whenever its content came
        /// out narrower — which for a box whose words <i>did</i> land on this line is then merged with
        /// the rectangle those words bubble up (<see cref="CssLineBox.UpdateRectangle"/>), an edge-wise
        /// min/max that moves the box's block axis: a rectangle spanning <c>trueStartY</c> to
        /// <see cref="CssBox.ActualHeight"/> pulls its top up from the ink to the line's flow top, since
        /// neither names where the box's content finally settles (<c>ApplyVerticalAlignment</c> has not
        /// run). Here the rectangle is stated only for a box that visited no word at all — the empty
        /// checkbox-glyph shape, which has nothing to bubble — and every other one keeps its words'
        /// rectangle and is widened on the inline axis alone afterwards
        /// (<see cref="WidenAtomicInlineRectangles"/>).
        /// </para>
        /// <para>
        /// The rectangle is the BORDER box, so it starts one leading border+padding left of
        /// <paramref name="startX"/> — exactly as <paramref name="trueStartY"/> already steps back over
        /// the top border and padding. Its content span is whichever is the greater of the declared width
        /// and what the box did advance the cursor by: a box holding no word of its own can still hold
        /// something that took room on the line, another empty inline-block's padding say.
        /// </para>
        /// </remarks>
        /// <param name="box">the atomic inline-level box whose flow has just finished</param>
        /// <param name="coordinates">the line being flowed</param>
        /// <param name="startOrdinal">the word ordinal when this box was entered</param>
        /// <param name="startX">this box's content-box left edge on the line</param>
        /// <param name="trueStartY">this box's border-box top</param>
        /// <param name="usedContentWidth">how far this box's own content advanced the cursor</param>
        private static void ReserveAtomicInlineUsedWidth(CssBox box, CssLineBoxCoordinates coordinates,
            int startOrdinal, double startX, double trueStartY, double usedContentWidth)
        {
            // Only on the line this box opened on, which for an atomic inline is the one it closes on
            // too. One whose own content wrapped has an extent spread over lines that neither a single
            // advance nor a single rectangle describes - and FlowBox's per-child loop reserves the
            // declared width on the cursor regardless, so nothing is lost by declining here.
            if (usedContentWidth < 0 || !ReferenceEquals(box.FirstHostingLineBox, coordinates.Line)) return;

            // Zero for an auto width, where the content's own advance is all there is.
            var contentWidth = box.AvailableWidth;

            // A declared width (zero included) is the box's width: content wider than it overflows the box rather than widening it
            // (css 2.1 §10.3.9), so the line advances by the declared width alone.
            var declaredWidth = CssValueParser.IsValidLength(box.Width) && !CssValueParser.DependsOnPercentage(box.Width);

            if (declaredWidth || usedContentWidth < contentWidth)
            {
                coordinates.CurrentX = startX + contentWidth;
                if (declaredWidth) usedContentWidth = Math.Min(usedContentWidth, contentWidth);
            }

            var leadingSpacing = box.ActualBorderLeftWidth + box.ActualPaddingLeft;
            var trailingSpacing = box.ActualBorderRightWidth + box.ActualPaddingRight;

            if (coordinates.WordOrdinal != startOrdinal && !HoldsOnlyEmptyInlineBlocks(box)) return;

            coordinates.Line.Rectangles[box] = new Rect(
                startX - leadingSpacing,
                trueStartY,
                leadingSpacing + Math.Max(usedContentWidth, contentWidth) + trailingSpacing,
                box.ActualHeight);
        }

        /// <summary>
        /// Treats an inline-flex child as an atomic inline element: positions it, runs flex layout over
        /// its children, applies its own string-set/named-page-name, then advances the cursor by its
        /// outer size and registers it in the line so its border/background paints.
        /// </summary>
        private static async ValueTask FlowInlineFlexChild(Canvas g, CssBox b, CssLineBoxCoordinates coordinates)
        {
            b.IsPrecededByWordSeparator = coordinates.PendingWordSeparator && !HoldsNoContentYet(coordinates);

            // coordinates.CurrentX is already past the left margin+border+padding (leftSpacing was added
            // by the caller), so Location.X sits at the border-left edge (after margin).
            // The line holds the box's margin box (CSS 2.1 §10.8.1): it starts below the box's top margin (a negative one is not modelled here).
            b.Location = new PaintPoint(
                coordinates.CurrentX - b.ActualPaddingLeft - b.ActualBorderLeftWidth,
                coordinates.CurrentY + Math.Max(0, b.ActualMarginTop));

            // Unlike a plain inline box, b.Location is already final here, so string-set can be applied
            // and finalized in one step rather than split across entry/exit like plain inlines. `page`
            // is deliberately NOT registered for an inline-flex box (issue #149) - see the plain-inline
            // exit path above (FlowBox) for why: an inline-level box never creates a class-A break point,
            // so `page` doesn't apply to it per css-page-3 §7.2.
            if (!string.IsNullOrEmpty(b.StringSet) && b.StringSet != Keywords.None)
            {
                if (b.HasNamedStrings)
                {
                    b.HtmlContainer?.UnregisterNamedStrings(b.NamedStringValues);
                    b.NamedStrings.Clear();
                }

                CssNamedStringEngine.ApplyStringSet(b);
                foreach (var namedString in b.NamedStringValues)
                {
                    namedString.Y = b.Location.Y;
                }
            }

            await CssLayoutEngineFlex.PerformLayout(g, b);

            // The flex engine never positions out-of-flow children (css-flexbox-1 §4.1); a block-level
            // flex container gets them from CssBox.LayoutEngineContent, which this path bypasses.
            await b.LayoutOutOfFlowChildrenDetached(g);

            // Advance to content-right so that the outer rightSpacing addition lands correctly.
            coordinates.CurrentX = b.ClientRight;
            coordinates.MaxRight = Math.Max(coordinates.MaxRight, b.Location.X + b.ActualBoxSizingWidth);
            RegisterAtomicInline(b, coordinates);
        }

        /// <summary>
        /// Resolves an atomic inline-level box's used border-box width under the ordinary CSS 2.1 §10.3.9
        /// width algorithm - a declared, non-auto <c>width</c> (length, percentage, or <c>calc()</c>,
        /// via <see cref="GetBoxWidth(Canvas, CssBox, double?)"/>'s own already-correct resolution of all three against the
        /// containing block's real, page-aware basis) as-is, or otherwise shrink-to-fit, floored by
        /// the box's own min-content width and held between <c>min-width</c> and <c>max-width</c> - without committing any
        /// placement geometry.
        /// <para>
        /// For <c>inline-block</c> this IS the box's real used width, applied by the caller
        /// (<see cref="PrepareAtomicBlockContentChild"/>) once the line fit check
        /// (<see cref="FitAtomicInlineOnLine"/>) passes, and the flex algorithm asks for it again for an
        /// <c>inline-flex</c> in horizontal text. For <c>inline-table</c>/<c>inline-grid</c>, called with
        /// the very same box and blockTop, it is only an ESTIMATE for that fit check - never a value used
        /// to size the box - since each of those settles its own real used width independently once its own
        /// layout (column/track algorithm) actually runs. Sharing this one resolution rather than a second, narrower
        /// reimplementation for the other three displays is what a fit check needs: an
        /// <c>inline-table</c> with a percentage <c>width</c>'s wrap decision has to reflect the same
        /// percentage/<c>calc()</c>/min-width-floored width its own layout will actually use, or the two
        /// can disagree about whether it fits (issue #1105).
        /// </para>
        /// </summary>
        internal static async ValueTask<double> ResolveAtomicInlineBlockWidth(
            Canvas g, CssBox b, double blockTop)
        {
            var stretchWidth = await GetBoxWidth(g, b, blockTop);

            if (!CssValueParser.IsValidLength(b.Width))
            {
                if (TakesItsWidthFromItsHeight(b) && await WidthFromHeightAsync(g, b) is not null)
                    return stretchWidth + b.ActualBoxSizeIncludedWidth;

                // The width of an auto-width box is that of its content, and what is compared with it is the border box.
                var fitContentWidth = await GetFitContentWidth(g, b, stretchWidth + b.ActualBoxSizeIncludedWidth);
                fitContentWidth = Math.Max(fitContentWidth, await GetMinContentWidth(g, b));
                fitContentWidth = WithinTheHeightLimits(b, fitContentWidth - b.ActualBoxSizeIncludedWidth) + b.ActualBoxSizeIncludedWidth;

                // A table is never narrower than what is in it, whatever it states (CSS 2.1 section 17.5.2).
                return b.DerivedStyle.ActualDisplay == Keywords.InlineTable
                    ? Math.Max(fitContentWidth, WithinStatedWidths(b, 0, blockTop))
                    : WithinStatedWidths(b, fitContentWidth, blockTop);
            }

            // GetBoxWidth returns a declared `width` exactly as declared, so under
            // `box-sizing: content-box` it names the CONTENT box while Location.X will name the border
            // box's own left edge. ActualBoxSizeIncludedWidth is the conversion between the two
            // (zero under `border-box`, where the declared length already is the border box), and it is
            // what keeps a box that reaches this path because its own inline content wraps
            // (LaysOutAsAnAtomicBox) the same painted width as the identical box whose content happens
            // to fit on one line - that one is sized by ResolveAtomicInlineDeclaredWidth, which reads
            // the declared length the same way.
            return stretchWidth + b.ActualBoxSizeIncludedWidth;
        }

        /// <summary>
        /// The border-box width <paramref name="width"/> of a box sized by its content, held between its <c>min-width</c> and <c>max-width</c>: they apply to the
        /// result, so a longest word wider than <c>max-width</c> runs out of the box (CSS 2.1 section 10.4).
        /// </summary>
        internal static double WithinStatedWidths(CssBox box, double width, double blockTop)
        {
            if (CssValueParser.IsValidLength(box.MaxWidth)) width = Math.Min(width, BorderBoxOf(box.MaxWidth));
            if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth)) width = Math.Max(width, BorderBoxOf(box.MinWidth));

            return Math.Max(width, box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth);

            double BorderBoxOf(string stated) =>
                CssValueParser.ParseLength(stated, PageAwareWidthBasis(box.ContainingBlock, blockTop), box) + box.ActualBoxSizeIncludedWidth;
        }

        /// <summary>
        /// The three-way result of preflighting an atomic inline-level box against what is left of the
        /// current line (CSS 2.1 §9.4.2) - see <see cref="FitAtomicInlineOnLine"/>.
        /// </summary>
        private enum AtomicInlineLineFit
        {
            /// <summary>The box fits (or the block's own <c>white-space</c> forbids wrapping, or it is
            /// already at the start of the line, where wrapping could never help) - lay it out where it
            /// already sits.</summary>
            Fits,

            /// <summary>The box did not fit and the line was closed for it. <c>coordinates.CurrentX</c>
            /// now names its position on the freshly-opened line, and the caller should re-resolve any
            /// width of its own that can depend on the line's position (an inline-block's does; an
            /// inline-table/-grid/-flex's does not, since their own layout settles it independently).</summary>
            Wrapped,

            /// <summary>line-clamp stopped the layout instead of wrapping the box onto a new line. The
            /// caller must return immediately without laying the box out at all.</summary>
            ClampedStop
        }

        /// <summary>
        /// The left float that narrows the line at its own start. Asked from there: the lookup is a point test, and by the time an atomic inline is
        /// being fitted the cursor has already been pushed past the float, which would then report nothing.
        /// </summary>
        private static CssBox? LeftFloatAtTheLineStart(Canvas g, CssBox box, CssLineBoxCoordinates coordinates)
        {
            var arrivedAtX = coordinates.CurrentX;
            coordinates.CurrentX = coordinates.Line.ContentLeft;
            try
            {
                return LeftFloatAt(coordinates, box, g);
            }
            finally
            {
                coordinates.CurrentX = arrivedAtX;
            }
        }

        /// <summary>
        /// Preflights an atomic inline-level box's estimated outer (margin-box) width against what is
        /// left of the current line and, if it does not fit, closes the line for it (CSS 2.1 §9.4.2) -
        /// shared by inline-block (issue #1103) and, since issue #1105, by inline-table/inline-grid/
        /// inline-flex, which previously reached <see cref="FlowAtomicBlockContentChild"/>/
        /// <see cref="FlowInlineFlexChild"/> with no fit check of any kind and so never wrapped no matter
        /// how far they overflowed the line.
        /// </summary>
        /// <param name="g">Graphics context, forwarded to <see cref="TryApplyLineClamp"/>.</param>
        /// <param name="blockBox">The block establishing the inline formatting context <paramref name="b"/>
        /// flows within - the box whose own <c>white-space</c>/line-clamp/text-indent govern the line.</param>
        /// <param name="box">The box whose recursive <c>FlowBox</c> call is placing <paramref name="b"/> -
        /// passed through to <see cref="LeftFloatAt"/>/<see cref="RightFloatAt"/>, which query floats
        /// relative to it - both a float preceding <paramref name="box"/> as an ordinary sibling AND one
        /// living among <paramref name="box"/>'s own inline content (issue #1038), so an atomic inline-level
        /// box sharing a line with an inline float wraps around it exactly as an ordinary word would.</param>
        /// <param name="b">The atomic inline-level box being preflighted.</param>
        /// <param name="outerContentWidth">
        /// The box's estimated outer content-box width (border/padding included, margin excluded) - for
        /// this fit check ONLY, never a value later used to size the box itself. All four displays resolve
        /// this the same way, via <see cref="ResolveAtomicInlineBlockWidth"/> (see its own remarks for why
        /// that one resolution is shared rather than reimplemented per display): a declared width (length,
        /// percentage, or <c>calc()</c>) as-is, or otherwise shrink-to-fit floored by min-content and by an
        /// explicit <c>min-width</c>. For inline-block this IS the value <see cref="FlowAtomicBlockContentChild"/>
        /// goes on to apply; inline-table/inline-grid/inline-flex settle their real used width
        /// independently once their own layout actually runs, so their estimate is discarded either way.
        /// </param>
        /// <param name="coordinates">The line-building state being advanced.</param>
        /// <param name="lineSpacing">Passed through to <see cref="OpenNextLine"/> for the new line's leading.</param>
        /// <param name="lineStartX">Passed through to <see cref="OpenNextLine"/> as the new line's left edge.</param>
        /// <param name="leftSpacing"><paramref name="b"/>'s own margin+border+padding, re-applied after a wrap
        /// re-establishes the line start from scratch.</param>
        /// <param name="clonedTrailing">Room reserved for a <c>box-decoration-break: clone</c> ancestor's
        /// re-inserted trailing border/padding, subtracted from the fit check the same way the ordinary
        /// per-word wrap decision does.</param>
        /// <param name="clonesDecorations">Whether <paramref name="b"/>'s container clones decorations across
        /// breaks, so a wrap must re-apply the cloned leading inset too.</param>
        /// <param name="isRtl">Whether <paramref name="blockBox"/> flows right-to-left, which flips which
        /// side of the line the fit check and the reopened line's text-indent are measured from.</param>
        private static async ValueTask<AtomicInlineLineFit> FitAtomicInlineOnLine(Canvas g,
            CssBox blockBox, CssBox box, CssBox b, double outerContentWidth,
            CssLineBoxCoordinates coordinates, double lineSpacing, double lineStartX, double leftSpacing,
            double clonedTrailing, bool clonesDecorations, bool isRtl)
        {
            var actualLimitRight = coordinates.Line.ContentRight - coordinates.BalanceInset;
            var rightFloat = RightFloatAt(coordinates, box);
            if (rightFloat is not null)
            {
                actualLimitRight = FloatRightEdge(g, rightFloat, coordinates, box);
            }

            if (isRtl)
            {
                actualLimitRight -= GetLineTextIndent(blockBox,
                    coordinates.Line.Equals(blockBox.LineBoxes[0]), coordinates.Line.FollowsForcedBreak);
            }

            var borderLeft = coordinates.CurrentX - b.ActualPaddingLeft - b.ActualBorderLeftWidth;
            // An annotation hangs over text of its line, never out of the line.
            var outerRight = borderLeft + outerContentWidth + (b.IsRubyColumn ? 0 : b.ActualMarginRight) + clonedTrailing + InlineEndsAfter(b, blockBox);
            var blockPermitsWrap = blockBox.WhiteSpacePermitsWrapping;

            if (blockPermitsWrap && IsAtLineStart(coordinates) && outerRight > actualLimitRight + 0.01
                && (rightFloat is not null || LeftFloatAtTheLineStart(g, box, coordinates) is not null))
            {
                // CSS 2.1 section 9.5: a line box shortened by floats that is too small for what it has to hold is shifted down until the content fits or no
                // float is beside it. An atomic inline has nothing to wrap away from on an empty line, so without this it sat beside the float, past the
                // edge (an inline-block with side margins after a full-width float went off to the right of it).
                var originalY = coordinates.CurrentY;
                var itemWidth = outerContentWidth - b.ActualPaddingLeft - b.ActualBorderLeftWidth + b.ActualMarginRight;
                ShiftEmptyLineBelowCrowdingFloats(blockBox, box, coordinates, itemWidth, 0, 0, clonedTrailing, isRtl, static () => { });

                return coordinates.CurrentY > originalY + 0.01 ? AtomicInlineLineFit.Wrapped : AtomicInlineLineFit.Fits;
            }

            if (!blockPermitsWrap || HoldsNoContentYet(coordinates) || outerRight <= actualLimitRight + 0.01)
            {
                return AtomicInlineLineFit.Fits;
            }

            if (TryApplyLineClamp(g, blockBox, coordinates, actualLimitRight, 0, clonedTrailing))
            {
                b.SuppressFragmentEmissionForCurrentLayout();
                coordinates.ClampedStop = true;
                return AtomicInlineLineFit.ClampedStop;
            }

            OpenNextLine(blockBox, coordinates, lineSpacing, lineStartX,
                coordinates.WordOrdinal, followsForcedBreak: false, isRtl);

            StepBesideLeftFloat(g, blockBox, box, coordinates, 0, atLineStart: true, isRtl);

            coordinates.CurrentX += leftSpacing + (clonesDecorations
                ? DomUtils.ClonedInlineStart(b.ParentBox, blockBox)
                : 0);
            if (!ReferenceEquals(b, box) && IsFirstChildOfItsParent(b)) BeginTheBoxesAroundOnTheLine(b, box, coordinates);

            return AtomicInlineLineFit.Wrapped;
        }

        /// <summary>
        /// What begins with <paramref name="b"/> begins on the line that <paramref name="b"/>, or its first word, was just moved to: the inline boxes around it get their margin,
        /// border and padding there and name that line as their first (<see cref="CssBox.FirstHostingLineBox"/>, by which <see cref="CssLineBox.UpdateRectangle"/> finds
        /// the edge of their rectangle). FlowBox stamped and advanced past each of them when it entered them, on the line that was then closed. A box with
        /// <c>box-decoration-break: clone</c> is opened on every line by the caller (<see cref="DomUtils.ClonedInlineStart"/>).
        /// </summary>
        private static void BeginTheBoxesAroundOnTheLine(CssBox b, CssBox box, CssLineBoxCoordinates coordinates)
        {
            for (var ancestor = box; ancestor is { IsInline: true }; ancestor = ancestor.ParentBox)
            {
                if (!ReferenceEquals(ancestor, b) && ancestor.BoxDecorationBreak.Value != BoxDecorationBreakMode.Clone
                    && ancestor.Position.Value is not (PositionMode.Absolute or PositionMode.Fixed))
                {
                    coordinates.CurrentX += ancestor.ActualMarginLeft + ancestor.ActualBorderLeftWidth + ancestor.ActualPaddingLeft;
                }

                ancestor.FirstHostingLineBox = coordinates.Line;

                // A string-set of the box is attributed to the page of its opening line, not of the one PrepareFlowBoxEntry stamped it with (#341).
                foreach (var namedString in ancestor.NamedStringValues)
                    namedString.Y = coordinates.CurrentY;

                if (!IsFirstChildOfItsParent(ancestor)) break;
            }
        }

        /// <summary>
        /// Positions an inline-table/inline-grid, or an inline-block whose content needs an independent
        /// formatting context, at the current parent-line cursor. For an inline-block it also commits the
        /// already-resolved used width before child layout. The actual child layout and parent-line
        /// registration remain in <see cref="FlowAtomicBlockContentChild"/>.
        /// </summary>
        private static async ValueTask PrepareAtomicBlockContentChild(Canvas g, CssBox b,
            CssLineBoxCoordinates coordinates, double? resolvedInlineBlockWidth = null)
        {
            // coordinates.CurrentX is already past the left margin+border+padding (leftSpacing was added
            // by the caller), so Location.X sits at the border-left edge (after margin).
            // Below the box's top margin: the line holds the margin box (CSS 2.1 §10.8.1; the bottom margin is in the MaxBottom FlowAtomicBlockContentChild
            // sets). A negative margin is not modelled here.
            b.Location = new PaintPoint(
                coordinates.CurrentX - b.ActualPaddingLeft - b.ActualBorderLeftWidth,
                coordinates.CurrentY + Math.Max(0, b.ActualMarginTop));
            b.ActualBottom = b.Location.Y;

            // An inline-table/inline-grid resolves its own width internally via its own column/track
            // algorithm and needs no pre-step. A plain inline-block never gets ActualRight resolved by
            // anything else on this path - unlike the ordinary inline-block-with-inline-content case (which
            // never reaches this helper at all), so it's resolved here unconditionally: GetBoxWidth alone
            // handles an explicit length/percentage width, and an auto width additionally needs the
            // shrink-to-fit refinement (CSS2.1 §10.3.9) GetFitContentWidth/GetMinContentWidth add, mirroring
            // the orthogonal-flow-child shrink-to-fit case at CssBox.PlaceAndSizeBlockChild (~line
            // 4269-4300). Without this, CssBox.LayoutContents' own ContainsInlinesOnly/LayoutBlockChildren
            // dispatch for this box's content - reached next, via LayoutContentAtItsAssignedPosition - would
            // run against an unresolved (zero) ClientRight.
            if (b.DerivedStyle.ActualDisplay == Keywords.InlineBlock)
            {
                var usedWidth = resolvedInlineBlockWidth
                    ?? await ResolveAtomicInlineBlockWidth(g, b, coordinates.CurrentY);
                b.ActualRight = b.Location.X + usedWidth;
            }
        }

        private static async ValueTask FlowAtomicBlockContentChild(Canvas g, CssBox b,
            CssLineBoxCoordinates coordinates, double? resolvedInlineBlockWidth = null)
        {
            // A speculative wrap may have rejected this box earlier in the same layout generation.
            // Reaching real placement is the authoritative point at which it becomes fragment-visible.
            b.AllowFragmentEmissionForCurrentLayout();
            b.IsPrecededByWordSeparator = coordinates.PendingWordSeparator && !HoldsNoContentYet(coordinates);
            if (b.IsRubyColumn && b.ActualMarginLeft < 0 && IsAtLineStart(coordinates))
            {
                // Nothing on this line is there to hang over.
                coordinates.CurrentX -= b.ActualMarginLeft;
                b.MarginLeft = MarginOf(0);
            }

            await PrepareAtomicBlockContentChild(g, b, coordinates, resolvedInlineBlockWidth);
            b.ActualBottom = b.Location.Y;
            b.FirstHostingLineBox = coordinates.Line;
            b.LastHostingLineBox = coordinates.Line;

            // Same as FlowInlineFlexChild: b.Location is already final here, so string-set can be applied
            // and finalized in one step. `page` is deliberately not registered here either (issue #149) -
            // an inline-level box never creates a class-A break point.
            if (!string.IsNullOrEmpty(b.StringSet) && b.StringSet != Keywords.None)
            {
                if (b.HasNamedStrings)
                {
                    b.HtmlContainer?.UnregisterNamedStrings(b.NamedStringValues);
                    b.NamedStrings.Clear();
                }

                CssNamedStringEngine.ApplyStringSet(b);
                foreach (var namedString in b.NamedStringValues)
                {
                    namedString.Y = b.Location.Y;
                }
            }

            await LayoutContentUnbroken(g, b);
            if (b.IsRubyColumn) ArrangeRubyColumn(b, coordinates.Line);

            // A box whose own content is inlines-only just laid out line boxes of its own, and came back
            // out of that machinery carrying one rectangle per line - the shape an INLINE box needs, so
            // that its background and border follow its content line by line. This box is not inline: it
            // is an atomic box whose border box is the single rectangle registered on the parent's line
            // below. Leaving the per-line ones behind paints its border once per internal line, as a
            // short box around each of them on top of the real one. Nothing else reads them - the box's
            // own lines address their content through their own rectangles, not through the box's.
            b.ClearRectangles();

            // Advance to content-right so that the outer rightSpacing addition lands correctly.
            coordinates.CurrentX = b.ClientRight;
            coordinates.MaxRight = Math.Max(coordinates.MaxRight, b.Location.X + b.ActualBoxSizingWidth);
            RegisterAtomicInline(b, coordinates);
        }

        /// <summary>
        /// Puts the laid out atomic inline <paramref name="b"/> on the open line, so that its border and background are painted, and makes the line as tall as the
        /// margin box needs where <c>vertical-align</c> puts it (CSS 2.1 section 10.8.1): around the box's own baseline, around the parent's baseline plus half its
        /// x-height for <c>middle</c>, against the parent's font box for <c>text-top</c> and <c>text-bottom</c>, and anywhere in the line for <c>top</c> and
        /// <c>bottom</c>. <see cref="ApplyVerticalAlignment"/> places the box by the same rules once the line is closed.
        /// </summary>
        private static void RegisterAtomicInline(CssBox b, CssLineBoxCoordinates coordinates)
        {
            var line = coordinates.Line;
            var rect = new Rect(b.Location.X, b.Location.Y, b.ActualBoxSizingWidth, b.ActualBoxSizingHeight);
            line.Rectangles[b] = rect;

            var height = b.ActualMarginTop + rect.Height + b.ActualMarginBottom;
            var align = EffectiveVerticalAlignOf(b, line, out var styledBox).Value;
            var parentFont = (styledBox.ParentBox ?? styledBox).ActualFont;
            LineBoxExtent? extent = null;

            switch (align)
            {
                case { IsValue: false, Keyword: VerticalAlignment.Top }:
                    line.TopAlignedAtomicHeight = Math.Max(line.TopAlignedAtomicHeight, height);
                    break;
                case { IsValue: false, Keyword: VerticalAlignment.Bottom }:
                    line.BottomAlignedAtomicHeight = Math.Max(line.BottomAlignedAtomicHeight, height);
                    break;
                case { IsValue: false, Keyword: VerticalAlignment.Middle }:
                    var halfXHeight = XHeightOf(parentFont) / 2;
                    extent = new LineBoxExtent(height / 2 + halfXHeight, height / 2 - halfXHeight);
                    break;
                case { IsValue: false, Keyword: VerticalAlignment.TextTop }:
                    extent = new LineBoxExtent(parentFont.Ascent, height - parentFont.Ascent);
                    break;
                case { IsValue: false, Keyword: VerticalAlignment.TextBottom }:
                    extent = new LineBoxExtent(height - (parentFont.Height - parentFont.Ascent), parentFont.Height - parentFont.Ascent);
                    break;
                default:
                    var baseline = AtomicInlineBaselineOf(b, line, rect) ?? rect.Bottom + b.ActualMarginBottom;
                    extent = new LineBoxExtent(baseline - rect.Top + b.ActualMarginTop, rect.Bottom + b.ActualMarginBottom - baseline);
                    break;
            }

            // A line holding nothing but such boxes still has its strut (CSS 2.1 section 10.8.1), whose descent hangs below the baseline a box sits on.
            var owner = line.OwnerBox;
            var held = line.BaselineAlignedExtent ?? line.BaselineExtent;
            if (held is null && !owner.IsReplacedBlockWrapper && !owner.IsLaidOutAsItsOwnWord && owner is not CssBoxMath && !SizesLinesTheQuirkyWay(owner))
                held = HalfLeadingExtentOf(owner.ActualFont, owner.ActualLineHeight);

            if (extent is { } own)
            {
                own = RaisedBy(own, CumulativeRaiseOf(b, owner));
                if (EdgeAlignedInlineAround(b, owner) is { } around) line.HoldEdgeAlignedText(around, own);
                else held = held is { } known ? known.Union(own) : own;
            }

            CommitLineExtent(coordinates, held ?? default);

            // The space before the box is drawn with its first word (<c>FragmentPainter.PaintWordSeparator</c>): the box has no word on this line.
            if (FirstWordIn(b) is { } first)
            {
                first.FollowsASpaceBeforeItsBox = b.IsPrecededByWordSeparator;
                if (b.IsPrecededByWordSeparator) first.WordSeparatorStyle = coordinates.PendingWordSeparatorStyle;
            }

            coordinates.PendingWordSeparator = false;
            return;

            static CssRect? FirstWordIn(CssBox box)
            {
                if (box.Words.Count > 0) return box.Words[0];

                foreach (var child in box.Boxes)
                {
                    if (child.IsExcludedFromFlow || child.DerivedStyle.ActualDisplay == Keywords.None) continue;
                    if (FirstWordIn(child) is { } word) return word;
                }

                return null;
            }
        }

        /// <summary>
        /// Shifts a line that holds nothing yet down past the floats that leave it no room for
        /// <paramref name="word"/>, until the word fits or no float remains to narrow it.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/CSS21/visuren.html#floats">CSS 2.1 §9.5</see>: "If a shortened line
        /// box is too small to contain any content, then the line box is shifted downward (and its width
        /// recomputed) until either some content fits or there are no more floats present." An empty line has
        /// nothing to wrap away from, so without this the word was placed in whatever room was left - beside a
        /// right float's left edge or past the content edge - and a word placed there past the page's
        /// right edge is clipped away. The cursor arrives already pushed past a left float, so the line's own
        /// start is rebuilt from the line's content edge and the push re-derived at each new Y.
        /// </remarks>

        private static void ShiftEmptyLineBelowCrowdingFloats(CssBox blockBox, CssBox box,
            CssLineBoxCoordinates coordinates, CssRect word, double rightSpacing, double clonedTrailing, bool isRtl,
            Action<CssRect> growLineToItsExtent) =>
            ShiftEmptyLineBelowCrowdingFloats(blockBox, box, coordinates, word.Width, word.Height, rightSpacing, clonedTrailing, isRtl,
                () => growLineToItsExtent(word));

        private static bool IsAllHangingSpaceSeparators(string text)
        {
            foreach (var c in text)
                if (!HtmlUtils.IsHangingSpaceSeparator(c))
                    return false;

            return true;
        }

        /// <summary>
        /// The width of the words of <paramref name="box"/> after the one at <paramref name="wordIndex"/> that a line may not end before,
        /// so they stay on the line the word does (the fragments one word is cut into when its characters come from different fonts, the
        /// words the Unicode line breaking algorithm glues together), on into the boxes after it when they go on to its end. The margins, borders and
        /// padding of the inline boxes that end with them, or with the word, stand on the line too.
        /// <paramref name="room"/> is what is left of the line after the word.
        /// </summary>
        private static async ValueTask<double> GluedRunWidthAfter(Canvas g, CssBox blockBox, CssBox box, int wordIndex, CssLineBoxCoordinates coordinates, double room)
        {
            var width = GluedWordsWidthAfter(g, box, wordIndex, out var reachesEnd);
            return reachesEnd ? width + await WidthGluedAfterBox(g, blockBox, box, box.Words[^1], coordinates, room - width) : width;
        }

        private static double GluedWordsWidthAfter(Canvas g, CssBox box, int wordIndex, out bool reachesEnd)
        {
            reachesEnd = false;
            var width = 0d;

            for (var i = wordIndex + 1; i < box.Words.Count; i++)
            {
                var next = box.Words[i];
                // An ideographic space is a word of its own that the algorithm keeps with the character before it; the part of it that
                // hangs is not measured.
                var isIdeographicSpace = next is CssRectWord { Text: { Length: > 0 } text } && IsAllHangingSpaceSeparators(text);
                // A preserved space that does not hang (break-spaces) stays with the word it follows, so it counts.
                var staysOnTheLine = next.IsSpaces && next.OwnerBox.WhiteSpaceCollapse.Value == PeachBrackets.Css.WhiteSpaceCollapse.BreakSpaces;
                if ((next.IsSpaces && !isIdeographicSpace && !staysOnTheLine) || next.IsLineBreak
                    || (!next.SuppressWrapBefore && HasOrdinaryWrapOpportunityBefore(box.Words[i - 1], next))) return width;

                width += next.Width - MeasureTrailingHangingSpace(g, next);
            }

            reachesEnd = true;
            return width;
        }

        /// <summary>
        /// The width of what stands after <paramref name="box"/>, whose last word is <paramref name="last"/>, up to the first place a line may end: the comma of
        /// `<i>word</i>,`, the word after a generated quotation mark, the rest of a word that is only partly emphasized. An element boundary is no place a line
        /// may end (css-text-3 section 5.1), so all of it stays on the line of the word. The margins, borders and padding between and at the end are part of it, and so is a
        /// float between that the line has room for: it is placed beside the line and leaves the rest that much less.
        /// <paramref name="room"/> is what is left of the line after the box.
        /// </summary>
        private static async ValueTask<double> WidthGluedAfterBox(Canvas g, CssBox blockBox, CssBox box, CssRect last, CssLineBoxCoordinates coordinates, double room)
        {
            var width = 0d;
            var lineWidth = coordinates.Line.ContentRight - coordinates.Line.ContentLeft;
            var floats = new List<CssBox>();
            var aFloatGoesBelow = false;

            while (width <= lineWidth && !last.HasSpaceAfter && !last.IsLineBreak && last is CssRectWord)
            {
                floats.Clear();
                if (NextOnTheLine(box, blockBox, out var spacing, floats) is not { } next) break;

                if (next.IsRubyColumn)
                {
                    var column = await GetMaxContentWidth(g, next);
                    if (FirstWordOf(next.Boxes[0]) is { } first && !HasOrdinaryWrapOpportunityBefore(last, first)) return width + spacing + column;
                    break;
                }

                if (next.Words is not [CssRectWord, ..] || DomUtils.IsAtomicInline(next)) break;

                await next.MeasureWordsSize(g);
                if (blockBox.ResolvedFirstLineStyle is not null && coordinates.Line == blockBox.LineBoxes[0])
                    next.ApplyFirstLineStyleOverride(g, next.FirstLineInlineStyle ?? blockBox.ResolvedFirstLineStyle);

                var word = next.Words[0];
                if (word.IsSpaces || word.IsLineBreak || HasOrdinaryWrapOpportunityBefore(last, word, DomUtils.IsBoxHasWhitespace(next))) break;

                foreach (var floated in floats)
                {
                    if (aFloatGoesBelow) break;

                    var floatWidth = await GetBoxWidth(g, floated, coordinates.CurrentY) + floated.ActualBoxSizeIncludedWidth + floated.ActualMarginLeft + floated.ActualMarginRight;
                    // One without room goes below the line, and no later one stands higher than it (CSS 2.1 section 9.5.1, rule 5).
                    if (width + floatWidth > room + DomUtils.FloatFitTolerance) aFloatGoesBelow = true;
                    else width += Math.Max(0, floatWidth);
                }

                width += spacing + next.ActualMarginLeft + next.ActualBorderLeftWidth + next.ActualPaddingLeft;

                if (word is CssRectWord { HyphenationCandidates.Count: > 0 } hyphenated && next.WhiteSpacePermitsWrapping)
                {
                    // The line may end inside it.
                    var first = MeasureHyphenatedParts(g, hyphenated).First;
                    width += first;
                    if (first != word.Width) return width;
                }
                else
                {
                    width += word.Width;
                }

                var reachesEnd = true;
                width += next.WhiteSpacePermitsWrapping
                    ? GluedWordsWidthAfter(g, next, 0, out reachesEnd)
                    : next.Words.Skip(1).Sum(rest => rest.FullWidth);

                if (!reachesEnd) return width;

                box = next;
                last = next.Words[^1];
                width -= Math.Min(width, MeasureEndHang(g, blockBox, last, HangingPunctuationFlags.AllowEnd | HangingPunctuationFlags.ForceEnd));
            }

            return width + InlineEndsAfter(box, blockBox);
        }

        /// <summary>
        /// The margins, borders and padding at the ends of the inline boxes around <paramref name="box"/> that end with it, which have to fit on the line its last
        /// word is on. Those a <c>box-decoration-break: clone</c> box has on every line are counted there (<see cref="DomUtils.ClonedInlineEnd"/>).
        /// </summary>
        private static double InlineEndsAfter(CssBox box, CssBox blockBox)
        {
            var width = 0d;

            while (box.ParentBox is { IsInline: true } parent && !ReferenceEquals(parent, blockBox) && !DomUtils.IsAtomicInline(parent))
            {
                for (var index = parent.Boxes.IndexOf(box) + 1; index < parent.Boxes.Count; index++)
                {
                    var next = parent.Boxes[index];
                    if (next.DerivedStyle.ActualDisplay == Keywords.None || next.IsOutOfFlow) continue;
                    // The target of a link (`<a id="p12"></a>`) takes no room.
                    if (next.Boxes.Count > 0 || next.Text is { Length: > 0 } || next.Words.Exists(word => !IsEmptyInline(word)) || DomUtils.IsAtomicInline(next)) return width;
                }

                if (parent.BoxDecorationBreak.Value != BoxDecorationBreakMode.Clone)
                    width += parent.ActualMarginRight + parent.ActualBorderRightWidth + parent.ActualPaddingRight;

                box = parent;
            }

            return width;
        }

        /// <summary>
        /// The next box on the line after <paramref name="box"/> that holds words or is atomic, with the margins, borders and padding of the inline boxes that end and begin on
        /// the way. Null at the end of the block, before a block, and where a box ends whose content is not of the same line.
        /// <paramref name="floats"/> takes the floats passed on the way.
        /// </summary>
        private static CssBox? NextOnTheLine(CssBox box, CssBox blockBox, out double spacing, List<CssBox> floats)
        {
            spacing = 0;

            while (!ReferenceEquals(box, blockBox) && box.ParentBox is { } parent)
            {
                for (var index = parent.Boxes.IndexOf(box) + 1; index < parent.Boxes.Count; index++)
                {
                    var next = parent.Boxes[index];
                    if (next.DerivedStyle.ActualDisplay == Keywords.None || CssBox.IsOutsideMarker(next)) continue;
                    if (next.IsFloated) floats.Add(next);
                    if (next.IsOutOfFlow) continue;
                    if (!next.IsInline) return null;
                    if (next.Words.Count > 0 || DomUtils.IsAtomicInline(next) || next.IsRubyColumn) return next;

                    spacing += next.ActualMarginLeft + next.ActualBorderLeftWidth + next.ActualPaddingLeft;

                    if (next.Boxes.Count > 0)
                    {
                        // Its first child is reached as the one after nothing.
                        parent = next;
                        index = -1;
                        continue;
                    }

                    spacing += next.ActualMarginRight + next.ActualBorderRightWidth + next.ActualPaddingRight;
                }

                if (ReferenceEquals(parent, blockBox) || !parent.IsInline || DomUtils.IsAtomicInline(parent)) return null;

                spacing += parent.ActualMarginRight + parent.ActualBorderRightWidth + parent.ActualPaddingRight;
                box = parent;
            }

            return null;
        }

        /// <summary>
        /// How wide what has to stay on one line is, starting at <paramref name="word"/>: its own width, or for the word of a
        /// <c>white-space: nowrap</c> run that is not wrapped away from the rest, the run from it to its end.
        /// </summary>
        private static double WidthThatCannotBeBrokenFrom(Canvas g, CssBox box, int wordIndex, CssRect word)
        {
            if (box.WhiteSpacePermitsWrapping) return word is CssRectWord text ? MeasureHyphenatedParts(g, text).First : word.Width;

            var width = 0d;

            for (var i = wordIndex; i < box.Words.Count; i++)
                width += i == wordIndex ? word.Width : box.Words[i].FullWidth;

            return width;
        }

        // itemWidth: what the line has to hold from its start to the end of the item (a word's width, or an atomic inline's content edge to its margin edge).
        // itemHeight: how tall the item is, for the check that it would fit below the floats on a fresh page.
        private static void ShiftEmptyLineBelowCrowdingFloats(CssBox blockBox, CssBox box,
            CssLineBoxCoordinates coordinates, double itemWidth, double itemHeight, double rightSpacing, double clonedTrailing, bool isRtl,
            Action growLineToItsExtent)
        {
            // Inside a column only a float that reaches into this column crowds the line: one in another column
            // does not narrow it (css-multicol-1 §2), and heeding it made every column shift its first line past a
            // float it is not beside, so the fill never settled. A float wider than the column does reach in, and
            // the lines beside it have no room: they have to move below it rather than sit where no column claims
            // them (columns are told apart by the inline axis), which loses the words.
            var inColumn = blockBox.HtmlContainer is { CurrentFragmentainer: { HasOwnBand: true } };
            var columnLeft = coordinates.Line.ContentLeft;
            var columnRight = coordinates.Line.ContentRight;

            CssBox? InThisColumn(CssBox? floated) =>
                !inColumn || floated is null
                || (floated.FlowLeftEdgeIn(blockBox) - floated.ActualMarginLeft < columnRight
                    && floated.FlowRightEdgeIn(blockBox) + floated.ActualMarginRight > columnLeft)
                    ? floated
                    : null;

            var arrivedAtX = coordinates.CurrentX;
            var originalY = coordinates.CurrentY;
            var originalMaxBottom = coordinates.MaxBottom;
            var originalFlowTop = coordinates.Line.FlowTop;
            var originalContentRight = coordinates.Line.ContentRight;
            var bandBottom = blockBox.HtmlContainer is { CurrentFragmentainer: { IsFragmenting: true } fragmentainer }
                ? fragmentainer.BandBottom
                : double.PositiveInfinity;

            // A column's own band is a poor bound when a float leaves the column no room at all: a balanced container's
            // starts as an even share of its content, shorter than the float, and grows only while a fill carries
            // something over. Then the page's foot is the bound, so the line is shifted as long as it still ends there.
            var pageFoot = blockBox.HtmlContainer is
                { HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: true, NestedInAColumn: false } columnContext } pageContainer
                ? pageContainer.PageBottomOf(columnContext.SlotIndex) - pageContainer.TotalBandEndReservationFor(columnContext.SlotIndex)
                : bandBottom;
            var baseX = coordinates.Line.ContentLeft;
            var indent = isRtl
                ? 0
                : GetLineTextIndent(blockBox, coordinates.Line.Equals(blockBox.LineBoxes[0]),
                    coordinates.Line.FollowsForcedBreak);

            // Asked from the line's own start: the point-collision lookup for a left float reports nothing
            // once the cursor is already beyond it.
            coordinates.CurrentX = baseX;
            var firstLeft = InThisColumn(LeftFloatAt(coordinates, box));
            var firstEdge = firstLeft is null ? baseX : firstLeft.FlowRightEdgeIn(box) + firstLeft.ActualMarginRight;
            var inset = Math.Max(0, arrivedAtX - Math.Max(firstEdge, baseX) - indent);
            coordinates.CurrentX = arrivedAtX;

            for (var shifts = 0; ; shifts++)
            {
                coordinates.CurrentX = baseX;
                var leftFloat = InThisColumn(LeftFloatAt(coordinates, box));
                var rightFloat = InThisColumn(RightFloatAt(coordinates, box));

                var startX = (leftFloat is null ? baseX : leftFloat.FlowRightEdgeIn(box) + leftFloat.ActualMarginRight) + indent + inset;
                var limitRight = rightFloat is null
                    ? coordinates.Line.ContentRight
                    : rightFloat.FlowLeftEdgeIn(box) - rightFloat.ActualMarginLeft - rightSpacing;
                if (isRtl)
                {
                    limitRight -= GetLineTextIndent(blockBox, coordinates.Line.Equals(blockBox.LineBoxes[0]),
                        coordinates.Line.FollowsForcedBreak);
                }

                var fits = startX + itemWidth + rightSpacing + clonedTrailing <= limitRight + LineFitTolerance;
                // Only floats of this container's own columns make the page's foot the bound: one from a container nested
                // in a column of it is that container's to place, and shifting the lines past it doubled words there.
                var ownFloatsOnly = (leftFloat is null || ColumnsContainerOf(leftFloat) == ColumnsContainerOf(blockBox))
                    && (rightFloat is null || ColumnsContainerOf(rightFloat) == ColumnsContainerOf(blockBox));

                // The margin edge, which is where the lookup that found the float ends it.
                var nextY = double.PositiveInfinity;
                if (leftFloat is not null) nextY = Math.Min(nextY, leftFloat.FlowOuterBottomEdgeIn(box));
                if (rightFloat is not null) nextY = Math.Min(nextY, rightFloat.FlowOuterBottomEdgeIn(box));

                // The cursor stays where the first lookup left it unless the line really moves down.
                if (fits || double.IsPositiveInfinity(nextY) || nextY <= coordinates.CurrentY)
                {
                    coordinates.CurrentX = shifts == 0 ? arrivedAtX : startX;
                    return;
                }

                // Below the fragmentainer being filled the line would be broken away from the floats and the next
                // fragmentainer asked the same question, so a shift that long is not taken: the line stays where
                // it was and keeps the room that is left. The same way out for a document that would keep shifting for
                // ever (a bound, not an expected path).
                // A float placed before this line is where it is whichever fragmentainer the line goes to, and it ends in a later one when it is taller
                // than what is left: a line shifted below it is a line of that later fragmentainer (CSS 2.1 §9.5 moves it down until content fits,
                // and css-break-3 §4.4 does not drop it), and every fragmentainer asked leaves less of the float to clear. The refusals below are
                // for floats on the line itself, which move with it.
                //
                // Only for a line of the page-level flow, and a float outside every multi-column container: fragments of a page-level float are told
                // apart by the page they are on, but the columns of a container share one band, so a float continuing from one column into the next
                // has no geometry of its own there, and a line deferred out of a column fill takes the container's carry with it.
                var floatsEndInALaterFragmentainer = (leftFloat is not null || rightFloat is not null)
                    && (leftFloat is null || ColumnsContainerOf(leftFloat) == (inColumn ? ColumnsContainerOf(blockBox) : null))
                    && (rightFloat is null || ColumnsContainerOf(rightFloat) == (inColumn ? ColumnsContainerOf(blockBox) : null))
                    && !(coordinates.FloatsPlacedOnThisLine?.Contains(leftFloat!) == true || coordinates.FloatsPlacedOnThisLine?.Contains(rightFloat!) == true);

                if (!floatsEndInALaterFragmentainer && !GoesOnWithItsFloats(blockBox, coordinates, originalY, nextY + itemHeight)
                    && (nextY >= (ownFloatsOnly || startX >= limitRight - LineFitTolerance ? pageFoot : bandBottom) || shifts >= 1000
                        || CannotFitBelowTheFloatsEvenOnAFreshPage(blockBox, originalY, nextY, itemHeight)))
                {                    coordinates.CurrentY = originalY;
                    coordinates.MaxBottom = originalMaxBottom;
                    coordinates.Line.FlowTop = originalFlowTop;
                    coordinates.Line.ContentRight = originalContentRight;
                    coordinates.CurrentX = arrivedAtX;
                    growLineToItsExtent();
                    return;
                }

                coordinates.CurrentY = nextY;
                coordinates.MaxBottom = nextY;
                // The line's top was stated at the Y it was first grown at; it has moved, and the recorded top is a minimum.
                coordinates.Line.FlowTop = null;
                coordinates.Line.ContentRight = LineContentRightOf(blockBox, nextY);
                coordinates.Line.FloatLimitRight = null;
                growLineToItsExtent();
            }
        }

        /// <summary>
        /// Whether a line that ends at <paramref name="bottom"/>, past the foot of its column, when it is moved below the floats placed on it has room below them at
        /// the top of the next column, or of the next page where the columns begin lower on this one. Then it is moved, which breaks the column before it, and its
        /// floats go with it. Left beside them, where there is no room, its words were drawn over the text of the next column.
        /// </summary>
        private static bool GoesOnWithItsFloats(CssBox blockBox, CssLineBoxCoordinates coordinates, double lineTop, double bottom)
        {
            if (coordinates.FloatsPlacedOnThisLine is not { Count: > 0 }
                || blockBox.HtmlContainer is not { HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: true, NestedInAColumn: false } column } container) return false;

            var foot = container.PageBottomOf(column.SlotIndex) - container.TotalBandEndReservationFor(column.SlotIndex);
            var pageTop = container.PageTopOf(column.SlotIndex);
            var depth = bottom - lineTop;

            return (lineTop - column.BandTop > LineFitTolerance && depth <= foot - column.BandTop)
                || (column.BandTop - pageTop > LineFitTolerance && depth <= foot - pageTop);
        }

        /// <summary>
        /// Whether a line at the top of its page, moved down to <paramref name="nextY"/> to clear the floats, would still not fit on the page.
        /// </summary>
        /// <remarks>
        /// A line that does not fit below the floats goes, with them, to the next fragmentainer, which is right while that
        /// one has room for it. A float nearly as tall as the page leaves none even there: the line is again at the top,
        /// moves below the float again, and does not fit again, page after page for ever. Such a line stays where it is,
        /// beside the float, which is where a fresh page would put it too.
        /// </remarks>
        private static bool CannotFitBelowTheFloatsEvenOnAFreshPage(CssBox blockBox, double lineTop, double nextY, double lineHeight)
        {
            if (blockBox.HtmlContainer is not { HasRealPageGrid: true, CurrentFragmentainer: { } fragmentainer } container) return false;

            var slot = fragmentainer.SlotIndex;

            // A table repeating a header draws it at the top of every page, so a fresh page leaves the line that much less room,
            // and a line inside the table is never at the very top of the page (the header is above it): the question is then
            // asked of any such line, since what matters is whether it could fit anywhere.
            var repeatedAtTop = fragmentainer.ResumeContentInset;

            return (lineTop - container.PageTopOf(slot) <= LineFitTolerance || repeatedAtTop > 0)
                   && nextY - lineTop + lineHeight > container.PageBandHeightOf(slot) - container.TotalBandEndReservationFor(slot) - repeatedAtTop;
        }

        /// <summary>
        /// Takes a break before the line <paramref name="atomic"/> sits on when the box, now placed, crosses the foot of the page or column being
        /// filled and would fit a fresh one. Returns whether it did. Only for an inline-block or inline-table, which css-break-3 §4.1 names as
        /// boxes that may be treated as monolithic.
        /// </summary>
        /// <remarks>
        /// The break is at the start of the line, as for a word that straddles: a line box is unbreakable (css-break-3 §4.1), so the box
        /// goes with whatever else is on it. A box too deep for any fragmentainer begins a page, where it is left to be sliced, since moving it again would repeat the
        /// question on every page.
        /// </remarks>
        private static bool BreaksBeforeAnAtomicInlineThatStraddles(
            CssBox blockBox, CssBox box, CssBox atomic, CssLineBoxCoordinates coordinates, double? lineBottom = null)
        {
            if (box.IsFixed || coordinates.Fragmentainer is null
                || atomic.DerivedStyle.ActualDisplay is not (Keywords.InlineBlock or Keywords.InlineTable)
                || blockBox.HtmlContainer is not { HasRealPageGrid: true, SuppressWordPageBreaks: false, CurrentFragmentainer: { } filling } container)
            {
                return false;
            }

            var lineTop = coordinates.Line.FlowTop ?? atomic.Location.Y - atomic.ActualMarginTop;
            var bottom = lineBottom ?? atomic.Location.Y + atomic.ActualBoxSizingHeight + atomic.ActualMarginBottom;
            var (clonedTop, clonedBottom) = MonolithicContent.ClonedBlockInsets(blockBox, container);
            var slot = container.SlotStartingAt(lineTop);
            var reservedEnd = clonedBottom + (container.CurrentFragmentainer?.BandEndInsetOf(slot) ?? 0);

            if (MonolithicContent.FitsNoFragmentainer(bottom - lineTop, clonedTop, container.ReservedOnEveryPage(lineTop, reservedEnd), container)
                && !StandsBelowSomethingOnItsPage(blockBox, coordinates)) return false;

            // Every column shares one page band, so in a column the question is that of its own band, as it is for a word.
            if (!(filling.HasOwnBand
                ? CssRect.StraddlesColumn(container, filling, bottom, bottom - lineTop, clonedTop, reservedEnd)
                : HtmlContainerInt.FallsPast(bottom + reservedEnd, container.BandBeingFilled(lineTop, container.BandStartingAt(lineTop))))) return false;

            var resumeSlot = HtmlContainerInt.FallsPast(bottom + reservedEnd, container.BandOfSlot(slot)) ? slot + 1 : slot;

            coordinates.Break = new InlineBreakToken(
                blockBox, resumeSlot, [], coordinates.LineStartOrdinal, CompletedLineCount: 0,
                FollowsForcedBreak: coordinates.Line.FollowsForcedBreak,
                ConsecutiveHyphenatedLines: coordinates.ConsecutiveHyphenatedLines);

            return true;
        }

        /// <summary>
        /// Whether <paramref name="box"/> is an inline-block without any words, which takes one place in the order of the flow all the same: the flow was at
        /// <paramref name="before"/> in front of it and is at <paramref name="after"/> behind what it holds.
        /// </summary>
        internal static bool TakesAPlaceWithoutWords(CssBox box, int before, int after) =>
            before == after && box.DerivedStyle.ActualDisplay is Keywords.InlineBlock && !box.IsFloated && !box.IsAbsolutelyPositioned;

        /// <summary>Whether nothing below <paramref name="box"/> has a place in the order of the flow but inline-blocks without words (<see cref="TakesAPlaceWithoutWords"/>).</summary>
        private static bool HoldsOnlyEmptyInlineBlocks(CssBox box) =>
            box.Words.Count == 0 && box.Boxes.TrueForAll(child => child.IsExcludedFromFlow
                || child.DerivedStyle.ActualDisplay is Keywords.None
                || (child.DerivedStyle.ActualDisplay is Keywords.Inline or Keywords.InlineBlock && HoldsOnlyEmptyInlineBlocks(child)));

        /// <summary>
        /// Leaves out of the fragmentainer being filled the boxes on the discarded <paramref name="line"/> that keep their content in lines of their own: their words are not among
        /// the line's, and they were drawn both where the line was tried and where it went. Placing one again brings it back.
        /// </summary>
        internal static void SetAsideAtomicLineUnitsOf(CssLineBox line)
        {
            foreach (var box in line.Rectangles.Keys)
            {
                if (!IsAtomicLineUnit(line, box)) continue;

                box.AwaitPlacement();
                box.SuppressFragmentEmissionForCurrentLayout();
            }
        }

        /// <summary>The nearest multi-column container at or above <paramref name="box"/>.</summary>
        private static CssBox? ColumnsContainerOf(CssBox box)
        {
            for (var up = box; up is not null; up = up.ParentBox)
            {
                if (up.EstablishesMultiColumnContext) return up;
            }

            return null;
        }

        /// <summary>
        /// A float that did not fit beside the words of a line goes below it, and the line goes on after the float: it was placed at the bottom of the line as
        /// it stood, which words after it can make taller. When the line closes, the floats are moved down to where the line ended.
        /// </summary>
        private static void LowerFloatsDeferredBelowTheLine(CssLineBoxCoordinates coordinates)
        {
            if (coordinates.FloatsDeferredBelowTheLine is not { Count: > 0 } deferred) return;

            coordinates.FloatsDeferredBelowTheLine = null;

            foreach (var floated in deferred)
            {
                var lineBottom = coordinates.MaxBottom;
                var top = floated.Location.Y - floated.ActualMarginTop;

                if (lineBottom > top + DomUtils.FloatFitTolerance) floated.OffsetTop(lineBottom - top);
            }
        }

        /// <summary>
        /// Closes the current inline-formatting line and opens its successor. The caller owns the
        /// content-specific work on either side of that boundary (speculative extent rollback,
        /// line-clamp, first-line remeasurement, float intersection, and leading decorations).
        /// </summary>
        private static void OpenNextLine(CssBox blockBox, CssLineBoxCoordinates coordinates,
            double lineSpacing, double lineStartX, int startOrdinal, bool followsForcedBreak, bool isRtl)
        {
            LowerFloatsDeferredBelowTheLine(coordinates);
            coordinates.ConsecutiveHyphenatedLines =
                coordinates.CurrentLineHyphenated ? coordinates.ConsecutiveHyphenatedLines + 1 : 0;
            coordinates.CurrentLineHyphenated = false;
            coordinates.Line.PrecedesForcedBreak = followsForcedBreak;
            coordinates.CurrentX = lineStartX;
            coordinates.CurrentY = coordinates.MaxBottom + lineSpacing;
            coordinates.FloatsOnTheLastClosedLine = coordinates.FloatsPlacedOnThisLine;
            coordinates.FloatsPlacedOnThisLine = null;
            coordinates.Line = new CssLineBox(blockBox)
            {
                FollowsForcedBreak = followsForcedBreak,
                ContentRight = LineContentRightOf(blockBox, coordinates.CurrentY),
                ContentLeft = lineStartX,
                StartOrdinal = startOrdinal
            };
            coordinates.LineStartOrdinal = startOrdinal;
            coordinates.TrailingRegionalIndicatorCount = 0;
            coordinates.TrailingGraphemeContext = string.Empty;

            if (!isRtl)
            {
                coordinates.CurrentX += GetLineTextIndent(blockBox, isFirstLine: false,
                    coordinates.Line.FollowsForcedBreak);
            }
        }

        /// <summary>
        /// Places a floated child encountered mid-inline-flow (issue #1038: a float that is a sibling of
        /// ordinary inline content within one inline formatting context, rather than a separate block-level
        /// box that merely precedes or follows one) and lays out its own content.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Positioned directly from the live inline cursor rather than through
        /// <see cref="CssBox.PerformLayoutImp"/>'s ordinary block-child path
        /// (<c>CssBox.PlaceAndSizeBlockChild</c>/<c>ResolveBlockChildOffset</c>): that path resolves a
        /// block-level child's top from its previous BLOCK-level sibling's bottom edge, which has no
        /// relationship to <paramref name="coordinates"/>'s current line - and CSS 2.1 §9.5.1 rule 6 puts a
        /// float's outer top no higher than the top of THAT line, the one this flow is building right now.
        /// This mirrors <see cref="PrepareAtomicBlockContentChild"/>'s own direct-from-cursor placement for
        /// an inline-block.
        /// </para>
        /// <para>
        /// Content is then laid out through <see cref="CssBox.LayoutContentAtItsAssignedPosition"/> - the
        /// same entry point <see cref="FlowAtomicBlockContentChild"/> already uses for an inline-block
        /// holding real block-level content - so a float with block-level children of its own gets the
        /// identical, already-tested block-content layout machinery an ordinary block-level floated
        /// sibling already gets via <c>CssBox.PlaceAndSizeBlockChild</c>: <c>framePlacesChild: false</c> is
        /// what makes that shared entry point skip re-resolving a position this method has already
        /// assigned, while still running the box's own prologue/content/epilogue phases unchanged.
        /// </para>
        /// <para>
        /// <b>Scope</b>: like <see cref="CssLayoutEngine.FloatBox"/> itself (via
        /// <c>containingBox.Boxes.IndexOf(box)</c>), this assumes <paramref name="b"/> is a direct child of
        /// <paramref name="blockBox"/>'s own <see cref="CssBox.Boxes"/> - the shape #1038 and every existing
        /// float-placement call site already assume. A float nested deeper inside another inline element's
        /// own children is placed here too (FlowBox recurses into nested inlines regardless), but
        /// <c>ClearBox</c>'s own sibling scan would not find it among the right list in that shape, exactly
        /// as it already would not for an ordinary block-level float in that position today.
        /// </para>
        /// <para>
        /// <b>Pagination</b>: on a page the float goes on page by page as one between blocks does (<see cref="LayoutContentOfAFloat"/>), and in a column the block whose
        /// formatting context it is in carries it to the next one (<see cref="LayoutContentOfAFloatInAColumn"/>), for nothing up this inline flow resumes a record
        /// that a box it places itself leaves behind. Where nothing breaks it is one unbroken run (<see cref="LayoutContentUnbroken"/>, issue #1201).
        /// </para>
        /// </remarks>
        private static async ValueTask FlowFloatChild(Canvas g, CssBox blockBox, CssBox b, CssLineBoxCoordinates coordinates,
            double lineSpacing, double lineStartX, bool isRtl)
        {
            // A speculative wrap may have rejected this box earlier in the same layout generation -
            // reaching real placement is the authoritative point at which it becomes fragment-visible,
            // exactly as for FlowAtomicBlockContentChild's identical call.
            b.AllowFragmentEmissionForCurrentLayout();

            await PlaceFloatAtLineTop(g, blockBox, b, coordinates);

            // The words already on this line are moved beside a float placed after them, as a browser lays the
            // line out again around it. Where they would no longer fit, the float starts the next line instead.
            // The zero-width marker a <br> leaves on the line it opens is not content to move: counted as words it
            // sent a float wider than the line to a third line and left the line before it drawn twice.
            // A line that cannot wrap (white-space: nowrap or pre) stays one line, as in a browser: it may be wider
            // than the column, and moving it or opening a line after it draws its words twice or on top of each other.
            // A float that went below an earlier float is not beside the line at all, whatever the words' horizontal extent: it leaves them where
            // they are (CSS 2.1 section 9.5.1 rule 6 puts the float below the line only when it does not fit beside it).
            var floatIsBesideTheLine = b.Location.Y - b.ActualMarginTop < coordinates.MaxBottom - DomUtils.FloatFitTolerance;

            // A line that cannot wrap (white-space: nowrap or pre) stays one line: when the float fits beside the words so far the line moves right, as in a
            // browser, and when it does not the line is left alone and no new one is opened (that drew its words twice or on top of each other).
            var lineCanWrap = coordinates.Line.Words.All(w => w.OwnerBox.WhiteSpacePermitsWrapping);
            var shiftedLine = 0.0;

            if (!IsAtLineStart(coordinates) && floatIsBesideTheLine
                && (LowerThanTheTopOfTheLine(b, coordinates) || FloatOverlapsLineWords(b, coordinates.Line, LineStartIndent(blockBox, b, coordinates.Line))
                    || FloatOverlapsMovableAtomics(b, coordinates.Line)))
            {
                if (!LowerThanTheTopOfTheLine(b, coordinates) && ShiftLineBesideFloat(g, blockBox, b, coordinates) is { } shift)
                {
                    ShiftLine(coordinates, shift);
                    shiftedLine = shift;
                }
                else if (blockBox.HtmlContainer is { CurrentFragmentainer: { HasOwnBand: true } } && CssBox.FormattingContextThatKeeps(b) is null)
                {
                    // Inside a column the float and the line it follows are tied together by the column fill and the crowded-line shift, which a float placed
                    // below a line that goes on does not fit (a float's own line is what the refusals there name): the line is closed and the float opens the next.
                    if (lineCanWrap)
                    {
                        coordinates.InlineFloats?.Remove(b);
                        OpenNextLine(blockBox, coordinates, lineSpacing, lineStartX, coordinates.WordOrdinal,
                            followsForcedBreak: false, isRtl);
                        await PlaceFloatAtLineTop(g, blockBox, b, coordinates);
                    }
                }
                else
                {
                    // The words cannot be moved beside the float: it goes below the line they are on, which goes on after them, as in a browser. The
                    // line is not closed, so a line that cannot wrap is left as one too.
                    coordinates.InlineFloats?.Remove(b);
                    await PlaceFloatAtLineTop(g, blockBox, b, coordinates, coordinates.MaxBottom);
                    (coordinates.FloatsDeferredBelowTheLine ??= []).Add(b);
                }
            }

            (b.IsPlacedOnALine, b.BelongsOnTheNextPage, b.TopOnThePageItLeft) = (true, false, null);

            if (b.HtmlContainer is { CurrentFragmentainer: { IsFragmenting: true, HasOwnBand: true } column }
                && CssBox.FormattingContextThatKeeps(b) is { } keeper)
            {
                await LayoutContentOfAFloatInAColumn(g, b, column, keeper);

                if (!keeper.IsLeftWholeToTheNextColumn(b)) return;

                // Nothing of it is in this column: the text goes on here as if it were not there.
                ShiftLine(coordinates, -shiftedLine);
                coordinates.InlineFloats?.Remove(b);
                coordinates.FloatsDeferredBelowTheLine?.Remove(b);
                return;
            }

            await LayoutContentOfAFloat(g, b);

            if ((PageThatHoldsAllOf(b) ?? NextPageOf(b) ?? PageWithRoomForTheMarginBelow(b)) is not { } pageTop) return;

            // Nothing of the float is on this page: it begins on the next one, and the text goes on here as if it were not there. Left where it was placed,
            // it kept its room beside the text of this page, and on the next one the text ran under a picture whose foot was taken to be further up.
            ShiftLine(coordinates, -shiftedLine);
            coordinates.InlineFloats?.Remove(b);
            coordinates.FloatsDeferredBelowTheLine?.Remove(b);
            b.TopOnThePageItLeft = b.StaticTop - b.ActualMarginTop;
            await PlaceFloatAtLineTop(g, blockBox, b, coordinates, pageTop + (b.HtmlContainer!.CurrentFragmentainer?.HeaderRoomOnTheNextPage ?? 0));
            Fragmentation.PassRewind.RollBackTo(null, b.Boxes);
            b.BelongsOnTheNextPage = true;
            await LayoutContentOfAFloat(g, b);

            static double? NextPageOf(CssBox floated) =>
                floated is { BelongsOnTheNextPage: true, HtmlContainer: { } container } ? container.PageTopOf(container.SlotStartingAt(floated.Location.Y) + 1) : null;

            static double? PageWithRoomForTheMarginBelow(CssBox floated) =>
                floated is { FragmentedAcrossFloatPasses: false, HtmlContainer: { } container } && container.PageIndexOf(floated.StaticTop) is var slot && floated.HasNoRoomForTheMarginBelowIt(slot)
                    ? container.PageTopOf(slot + 1)
                    : null;
        }

        /// <summary>
        /// Lays out the content of a float among text in a column at the place it was given. What the column has no room for goes on in the next one, beside the text there.
        /// </summary>
        private static async ValueTask LayoutContentOfAFloatInAColumn(Canvas g, CssBox b, Fragmentation.FragmentainerContext column, CssBox keeper)
        {
            if (!MonolithicContent.IsMonolithicForFragmentation(b))
            {
                await b.LayoutContentAtItsAssignedPosition(g);

                if (b.BelongsOnTheNextPage)
                {
                    keeper.LeaveWholeToTheNextColumn(b);
                    return;
                }

                if (keeper.GoesToTheNextColumn(b, column) || b.PendingBreakToken is null) return;

                // It has nowhere better to be, or holds a forced page break, which no column takes.
                b.TakePendingBreakToken();
                Fragmentation.PassRewind.RollBackTo(null, b.Boxes);
            }

            await LayoutContentUnbroken(g, b);
            keeper.GoesToTheNextColumn(b, column);
        }

        /// <summary>
        /// Lays out the content of a float at the place it was given. On a page the float goes on page by page, as one between blocks does; where
        /// nothing breaks it is one run, whose lines are kept off the foot of the page. So is one that cannot be broken, as a picture.
        /// </summary>
        private static ValueTask LayoutContentOfAFloat(Canvas g, CssBox b) =>
            b.HtmlContainer is { CurrentFragmentainer: { IsFragmenting: true, HasOwnBand: false } } && !MonolithicContent.IsMonolithicForFragmentation(b)
                ? b.LayoutContentAtItsAssignedPosition(g)
                : LayoutContentUnbroken(g, b, pushLinesPastThePageFoot: true);

        /// <summary>Moves what is on the line being flowed by <paramref name="shift"/>.</summary>
        private static void ShiftLine(CssLineBoxCoordinates coordinates, double shift)
        {
            if (shift == 0) return;

            foreach (var word in coordinates.Line.Words)
            {
                word.Left += shift;
            }

            foreach (var atomic in MovableAtomics(coordinates.Line))
            {
                // With all that is in it, unless that is among the words of the line.
                if (IsAtomicLineUnit(coordinates.Line, atomic))
                {
                    atomic.OffsetLeft(shift);
                    MoveStaticallyPlacedDescendants(atomic, atomic, shift, isVertical: true);
                }
                else
                {
                    atomic.Location = atomic.Location with { X = atomic.Location.X + shift };
                }

                var rectangle = coordinates.Line.Rectangles[atomic];
                coordinates.Line.Rectangles[atomic] = new Rect(rectangle.X + shift, rectangle.Y, rectangle.Width, rectangle.Height);
            }

            coordinates.CurrentX += shift;
        }

        /// <summary>
        /// The top of the page <paramref name="floated"/> belongs on, where its first line had no room on the page it was placed on
        /// (<see cref="PushLineBelowThePageFoot"/>), or null where it begins on that page.
        /// </summary>
        private static double? PageThatHoldsAllOf(CssBox floated)
        {
            if (floated.HtmlContainer is not { HasRealPageGrid: true } container) return null;

            for (var box = floated; box is not null; box = Fragmentation.BreakPropagation.FirstInFlowChild(box))
            {
                if (box.LineBoxes.Count == 0 && box.Words.Count == 0) continue;

                var first = container.SlotStartingAt(box.LineBoxes.Count > 0 ? box.LineBoxes[0].LineTop : box.Words[0].Top);
                return first > container.SlotStartingAt(floated.Location.Y - Math.Min(0, floated.ActualMarginTop)) ? container.PageTopOf(first) : null;
            }

            return null;
        }

        /// <param name="g">The canvas the box's width is resolved against.</param>
        /// <param name="blockBox">The block whose lines are being flowed.</param>
        /// <param name="b">The float.</param>
        /// <param name="coordinates">The line being flowed.</param>
        /// <param name="top">Where the float's margin box starts when it is not at the top of the line.</param>
        private static async ValueTask PlaceFloatAtLineTop(Canvas g, CssBox blockBox, CssBox b, CssLineBoxCoordinates coordinates, double? top = null)
        {
            // The float's margin box starts at the line top (CSS 2.1 section 9.5.1 rule 6) and its margins never
            // collapse (section 8.3.1), so the border box sits margin-top below it, a negative one above.
            b.RelativeOffsetX = 0;
            b.RelativeOffsetY = 0;
            b.Location = new PaintPoint(
                blockBox.ClientLeft + b.ActualMarginLeft,
                (top ?? coordinates.Line.FlowTop ?? coordinates.CurrentY) + b.ActualMarginTop);
            b.ActualBottom = b.Location.Y;

            var width = await GetBoxWidth(g, b, b.Location.Y);
            b.ActualRight = b.Location.X + width + b.ActualBoxSizeIncludedWidth;

            // The actual left/right placement scan (past any other already-placed float) and `clear`
            // handling - the same call the ordinary block-child float path makes from
            // CssBox.CommitBlockChildOffset.
            FloatBox(b);

            // A float flowed with inline content is placed here rather than as a block-level child, so the relative offset that ends that placement is applied here too.
            if (b.Position.Value is PositionMode.Relative)
                CssBox.ApplyRelativeOffset(b);

            (coordinates.InlineFloats ??= []).Add(b);
        }

        /// <summary>The atomic inline-level boxes on <paramref name="line"/>, which move beside a float with the words of the line.</summary>
        private static List<CssBox> MovableAtomics(CssLineBox line)
        {
            List<CssBox> found = [];

            foreach (var box in line.Rectangles.Keys)
            {
                if (box.DerivedStyle.ActualDisplay is Keywords.InlineBlock or Keywords.InlineTable or Keywords.InlineFlex or Keywords.InlineGrid) found.Add(box);
            }

            return found;
        }

        /// <summary>
        /// Whether an earlier float left no room for <paramref name="floated"/> at the top of the line it was placed on, so it stands beside a lower part of it. Such a
        /// float goes below the line, which already has words (CSS 2.1 section 9.5.1 rule 6), and does not take room from the words that follow on it.
        /// </summary>
        private static bool LowerThanTheTopOfTheLine(CssBox floated, CssLineBoxCoordinates coordinates) =>
            floated.Location.Y - floated.ActualMarginTop > (coordinates.Line.FlowTop ?? coordinates.CurrentY) + DomUtils.FloatFitTolerance;

        private static bool FloatOverlapsMovableAtomics(CssBox floated, CssLineBox line)
        {
            var left = floated.FlowLeftEdge - floated.ActualMarginLeft;
            var right = floated.FlowRightEdge + floated.ActualMarginRight;

            foreach (var box in MovableAtomics(line))
            {
                var rectangle = line.Rectangles[box];
                if (rectangle.X < right - DomUtils.FloatFitTolerance && rectangle.X + rectangle.Width > left + DomUtils.FloatFitTolerance) return true;
            }

            return false;
        }

        /// <summary>The `text-indent` of a line at the side <paramref name="floated"/> stands on, or 0 when that is not the side the line begins at.</summary>
        private static double LineStartIndent(CssBox blockBox, CssBox floated, CssLineBox line) =>
            floated.EffectiveFloatSide == (blockBox.Direction.Value == DirectionMode.Rtl ? Floating.Right : Floating.Left)
                ? GetLineTextIndent(blockBox, line.Equals(blockBox.LineBoxes[0]), line.FollowsForcedBreak)
                : 0;

        private static bool FloatOverlapsLineWords(CssBox floated, CssLineBox line, double indent)
        {
            // The indent is measured from the float, so words in it have to move too.
            var isLeft = floated.EffectiveFloatSide == Floating.Left;
            var left = floated.FlowLeftEdge - floated.ActualMarginLeft - (isLeft ? 0 : Math.Max(0, indent));
            var right = floated.FlowRightEdge + floated.ActualMarginRight + (isLeft ? Math.Max(0, indent) : 0);

            return line.Words.Any(w => w.Left < right && w.Right > left);
        }

        // The horizontal move that clears the words on the line from a float placed at its top, or null when the
        // moved words would leave the line's space.
        private static double? ShiftLineBesideFloat(Canvas g, CssBox blockBox, CssBox floated, CssLineBoxCoordinates coordinates)
        {
            var line = coordinates.Line;
            var firstLeft = double.PositiveInfinity;
            var lastRight = double.NegativeInfinity;

            foreach (var word in line.Words)
            {
                firstLeft = Math.Min(firstLeft, word.Left);
                lastRight = Math.Max(lastRight, word.Right);
            }

            foreach (var atomic in MovableAtomics(line))
            {
                var rectangle = line.Rectangles[atomic];
                firstLeft = Math.Min(firstLeft, rectangle.X);
                lastRight = Math.Max(lastRight, rectangle.X + rectangle.Width);
            }

            if (double.IsPositiveInfinity(firstLeft)) return null;

            if (floated.EffectiveFloatSide == Floating.Right)
            {
                var move = floated.FlowLeftEdge - floated.ActualMarginLeft - LineStartIndent(blockBox, floated, line) - lastRight;
                var leftFloat = LeftFloatAtTheLineStart(g, blockBox, coordinates);
                var leftLimit = leftFloat is null ? line.ContentLeft : leftFloat.FlowRightEdgeIn(blockBox) + leftFloat.ActualMarginRight;

                // The line keeps its indent at the side it begins at.
                if (blockBox.Direction.Value != DirectionMode.Rtl) leftLimit += GetLineTextIndent(blockBox, line.Equals(blockBox.LineBoxes[0]), line.FollowsForcedBreak);

                return firstLeft + move >= leftLimit - LineFitTolerance ? move : null;
            }

            var shift = floated.FlowRightEdge + floated.ActualMarginRight + LineStartIndent(blockBox, floated, line) - firstLeft;
            var rightFloat = RightFloatAt(coordinates, blockBox);
            var rightLimit = rightFloat is null ? line.ContentRight : rightFloat.FlowLeftEdgeIn(blockBox) - rightFloat.ActualMarginLeft;
            if (blockBox.Direction.Value == DirectionMode.Rtl) rightLimit -= GetLineTextIndent(blockBox, line.Equals(blockBox.LineBoxes[0]), line.FollowsForcedBreak);

            return lastRight + shift <= rightLimit + LineFitTolerance ? shift : null;
        }

        /// <summary>
        /// Lays out <paramref name="b"/>'s own content at the position it was given, as one unbroken run:
        /// with the fragmentainer detached and per-word page breaks suppressed, the way an unbreakable box's
        /// content is laid out (<c>CssBox.LayoutContents</c>'s monolithic path).
        /// </summary>
        /// <remarks>
        /// For a box the inline flow places itself - a float among inline content, an inline-block holding
        /// block-level content. Nothing up that flow resumes a record such a box leaves behind, so a break
        /// taken inside it would drop everything after the break: a float of twenty lines on pages that hold
        /// eight showed eight (issues #1201, #1332). Laid out whole, its geometry runs on past the page's
        /// foot and each page's fragment shows the slice that falls in it, as an unbreakable box's does
        /// (css-break-3 §2: content that cannot be broken may be sliced to avoid losing it, §4.4).
        /// </remarks>
        private static async ValueTask LayoutContentUnbroken(Canvas g, CssBox b, bool pushLinesPastThePageFoot = false)
        {
            var container = b.HtmlContainer;
            var previousFragmentainer = container?.DetachFragmentainer();
            var previousSuppress = container?.SuppressWordPageBreaks ?? false;
            var previousPush = container?.PushUnbrokenLinesPastThePageFoot ?? false;
            var previousPages = container?.UnbrokenIn;
            if (container is not null)
            {
                container.UnbrokenIn = previousFragmentainer ?? previousPages;
                container.SuppressWordPageBreaks = true;
                container.PushUnbrokenLinesPastThePageFoot = previousPush || pushLinesPastThePageFoot;
            }

            try
            {
                await b.LayoutContentAtItsAssignedPosition(g);
                if (b.IsFloated && container?.UnbrokenIn is { HasOwnBand: false }) container.RecordFloatOverPages(b);
            }
            finally
            {
                if (container is not null)
                {
                    container.RestoreFragmentainer(previousFragmentainer);
                    container.SuppressWordPageBreaks = previousSuppress;
                    container.PushUnbrokenLinesPastThePageFoot = previousPush;
                    container.UnbrokenIn = previousPages;
                }
            }
        }

        /// <summary>
        /// Moves the line being opened to the top of the next page when, laid out where it is, it would cross the foot of
        /// the page it is on and would fit one: a line box is monolithic (css-break-3 §4.1), and in content laid out
        /// unbroken nothing else keeps one from straddling the foot, which left it on neither page's slice.
        /// </summary>
        private static void PushLineBelowThePageFoot(CssBox blockBox, CssLineBoxCoordinates coordinates, CssRect word,
            Action<CssRect> growLineToItsExtent)
        {
            if (blockBox.HtmlContainer is not { PushUnbrokenLinesPastThePageFoot: true, HasRealPageGrid: true } container
                || blockBox.IsFixed || word.IsLineBreak)
            {
                return;
            }

            var lineTop = coordinates.Line.FlowTop ?? coordinates.CurrentY;
            var onPageFrom = coordinates.Line.TopForItsPage(lineTop, coordinates.MaxBottom);
            var band = container.BandStartingAt(onPageFrom);
            var foot = container.UnbrokenIn?.BandEndInsetOf(container.SlotStartingAt(onPageFrom)) ?? 0;

            if (!HtmlContainerInt.FallsPast(coordinates.MaxBottom + foot, band)
                || (coordinates.MaxBottom - lineTop > band.Bottom - band.Top - foot && !(word.IsImage && StandsBelowSomethingOnItsPage(blockBox, coordinates))))
            {
                return;
            }

            var nextTop = container.PageTopOf(container.SlotStartingAt(onPageFrom) + 1);

            coordinates.CurrentY = nextTop;
            coordinates.MaxBottom = nextTop;
            coordinates.Line.FlowTop = null;
            coordinates.Line.ContentRight = LineContentRightOf(blockBox, nextTop);
            growLineToItsExtent(word);
        }

        /// <summary>
        /// The most restrictive of <paramref name="coordinates"/>'s own
        /// <see cref="CssLineBoxCoordinates.InlineFloats"/> on <paramref name="side"/> whose vertical span
        /// covers the line currently being built - the counterpart, for a float <see cref="FlowBox"/> has
        /// placed directly among a box's own inline content, of what
        /// <see cref="DomUtils.GetLastLeftIntersectingFloatBox"/> (furthest reach wins) and
        /// <see cref="DomUtils.GetLastRightIntersectingFloatBox"/> (narrowest reach wins) already do for a
        /// float that precedes the box being flowed as a SIBLING of it. Kept as a separate, small,
        /// unoptimized scan over <see cref="CssLineBoxCoordinates.InlineFloats"/> (typically holding very
        /// few floats) rather than folded into those two: they walk ancestors and preceding siblings by
        /// index for performance reasons that do not apply here, and would need an index bound to safely
        /// avoid reading a not-yet-placed float's stale geometry if changed to scan a box's own children.
        /// </summary>
        /// <remarks>
        /// A left float is a POINT-collision test against <see cref="CssLineBoxCoordinates.CurrentX"/> -
        /// the same convention <see cref="DomUtils.GetLastLeftIntersectingFloatBox"/> already uses (see its
        /// own remarks) - not merely a vertical-span one: once the cursor has genuinely advanced past the
        /// float's right edge (placing earlier words on this same line), it must stop being reported as
        /// intersecting, or every later word on the line is clamped straight back to that edge instead of
        /// being left where it actually landed. A right float keeps the lookahead convention
        /// <see cref="DomUtils.GetLastRightIntersectingFloatBox"/> already documents instead (its own
        /// remarks: "independent of the cursor's current position") - it caps how far right content on
        /// this row may extend in advance, not where the cursor happens to sit right now.
        /// </remarks>
        private static CssBox? GetIntersectingInlineFloat(CssLineBoxCoordinates coordinates, Floating side)
        {
            if (coordinates.InlineFloats is not { Count: > 0 } floats) return null;

            CssBox? best = null;

            foreach (var floatBox in floats)
            {
                // The resolved physical side, not the specified keyword: an `inside`/`outside` float
                // placed among inline content is a left or a right one depending on its page.
                if (floatBox.EffectiveFloatSide != side) continue;

                var top = floatBox.FlowOuterTopEdge;
                var bottom = floatBox.FlowOuterBottomEdge;

                if (coordinates.CurrentY < top || coordinates.CurrentY >= bottom) continue;

                if (side == Floating.Left)
                {
                    var rightEdge = floatBox.FlowRightEdge + floatBox.ActualMarginRight;

                    // The cursor has already moved past this float's right edge (earlier words on this
                    // line advanced it there) - it no longer constrains anything further along the line.
                    if (coordinates.CurrentX >= rightEdge) continue;

                    if (best is null || rightEdge > best.ActualRight + best.ActualMarginRight)
                    {
                        best = floatBox;
                    }
                }
                else if (floatBox.FlowRightEdge + floatBox.ActualMarginRight > coordinates.Line.ContentLeft
                         && (best is null || floatBox.FlowLeftEdge - floatBox.ActualMarginLeft
                             < best.Location.X - best.ActualMarginLeft))
                {
                    // Not one lying wholly left of the line: a float in an earlier column of a multi-column
                    // container covers the same rows as this column's lines without being beside them.
                    best = floatBox;
                }
            }

            return best;
        }

        /// <summary>
        /// Where an inline-level absolute box among a block's block-level children is put (css-position-3 section 3.4): at the start of a line of its own at
        /// <paramref name="top"/>, which is as narrow as the floats there leave it, aligned by the block's <c>text-align</c> as an empty line is. In a right-to-left
        /// block the box's right edge is there, as at any place of an odd bidi level.
        /// </summary>
        /// <returns>the inline position of the place, and whether it is where the box's right edge goes</returns>
        internal static (double X, bool IsRightEdge) StaticPositionOfALineAt(CssBox block, CssBox box, double top)
        {
            // The floats before the block reach into it unless it is a formatting context of its own.
            var (left, right) = DomUtils.KeepsOuterFloatsOut(block) ? (block.ClientLeft, block.ClientRight) : LinesBesideEarlierFloats(block, top);

            // The floats before the box among the block's children that reach down to the line's top: the line is narrowed to leave them clear.
            foreach (var sibling in block.Boxes)
            {
                if (ReferenceEquals(sibling, box)) break;
                if (!sibling.IsFloated || sibling.DerivedStyle.ActualDisplay == Keywords.None) continue;
                if (sibling.FlowOuterBottomEdgeIn(block) <= top || sibling.Location.Y - sibling.ActualMarginTop > top) continue;

                if (sibling.EffectiveFloatSide == Floating.Right) right = Math.Min(right, sibling.FlowLeftEdgeIn(block) - sibling.ActualMarginLeft);
                else left = Math.Max(left, sibling.FlowRightEdgeIn(block) + sibling.ActualMarginRight);
            }

            var rtl = block.Direction.Value == DirectionMode.Rtl;
            var alignment = ResolveLogicalAlignment(block.ActualTextAlignAll,
                rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left, rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right);

            var x = alignment switch
            {
                HorizontalAlignment.Left => left,
                HorizontalAlignment.Right => right,
                HorizontalAlignment.Center => (left + right) / 2,
                _ => rtl ? right : left
            };

            return (x, rtl);
        }

        /// <summary>
        /// The inline extent <paramref name="block"/> may take beside the floats that reach its top edge:
        /// <paramref name="left"/> and <paramref name="right"/> narrowed to leave them clear.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/CSS21/visuren.html#floats">CSS 2.1 §9.5</see>: the border box of an
        /// in-flow box that establishes a new block formatting context (a multi-column container is one,
        /// css-multicol-1 §2) must not overlap the margin box of a float in the same context, and is narrowed or
        /// moved below it. Left to the line flow, the floats narrowed the lines <i>inside</i> a container whose columns
        /// are placed by their own geometry, pushing them past every column's extent where nothing claimed them.
        /// A box that is itself a float, absolutely positioned, a table cell or a flex or grid item is isolated from
        /// outer floats (<see cref="LineOwnerIsIsolatedFromOuterFloats"/>), so this returns the extent unchanged.
        /// </remarks>
        internal static (double Left, double Right) ExtentBesideFloats(CssBox block, double top, double left, double right)
        {
            var (extentLeft, extentRight, _) = ExtentBesideFloatsWithBottom(block, top, left, right);
            return (extentLeft, extentRight);
        }

        /// <summary>
        /// <see cref="ExtentBesideFloats"/>, and the lowest bottom margin edge of the floats that narrow it (null when none does): where a box that
        /// does not fit beside them goes below.
        /// </summary>
        internal static (double Left, double Right, double? FloatsBottom) ExtentBesideFloatsWithBottom(CssBox block, double top, double left, double right)
        {
            var (extentLeft, extentRight, _, bottom) = MeasureExtentBesideFloats(block, top, left, right);
            return (extentLeft, extentRight, bottom);
        }

        /// <summary>
        /// The first place at or below <paramref name="top"/> where a border box of width <paramref name="needed"/> fits beside the floats, for a block in normal
        /// flow that is a formatting context of its own (CSS 2.1 section 9.5). Its margins may reach over the floats; those of the block around a picture are the ones of
        /// <paramref name="picture"/>.
        /// </summary>
        /// <returns>The edges the border box may reach to and its top edge, or null when no float is beside it at <paramref name="top"/>.</returns>
        internal static (double Left, double Right, double Top)? FindRoomBesideFloats(CssBox box, double top, double needed, CssBox? picture = null)
        {
            var block = box.ContainingBlock;
            // With a stated width the margin at the end is the one that gives way (CSS 2.1 section 10.3.3).
            var hasWidth = picture is not null || box.Width != Keywords.Auto && !string.IsNullOrEmpty(box.Width);
            var isRtl = block.Direction.Value == DirectionMode.Rtl;
            var margins = picture ?? box;
            var marginLeft = margins.MarginLeft.Value.IsKeyword ? 0 : margins.ActualMarginLeft;
            var marginRight = margins.MarginRight.Value.IsKeyword ? 0 : margins.ActualMarginRight;

            // Each step down clears at least one more float, so the walk ends; the bound is only a guard.
            for (var step = 0; step < 1000; step++)
            {
                var contentRight = ContentRightOf(block, top);
                var beside = MeasureExtentBesideFloats(box, top, block.ClientLeft, contentRight);
                if (box.HeightBesideFloats > 0) NarrowByLowerFloats(box, top, ref beside);
                if (beside.FirstBottom is null && step == 0) return null;

                // Where no float is, a negative margin may take the box out of its containing block.
                if (beside.FirstBottom is null)
                {
                    beside.Left = Math.Min(beside.Left, block.ClientLeft + marginLeft);
                    beside.Right = Math.Max(beside.Right, contentRight - marginRight);
                }

                var left = Math.Max(beside.Left, block.ClientLeft + marginLeft);
                var right = Math.Min(beside.Right, contentRight - marginRight);

                var room = Math.Min(beside.Right, right + (hasWidth && !isRtl ? marginRight : 0)) - Math.Max(beside.Left, left - (hasWidth && isRtl ? marginLeft : 0));

                // Under the last float there is no more room to be found.
                if (needed <= room + 0.5 || beside.FirstBottom is not { } bottom || bottom <= top + 0.01) return (left, right, top);

                top = bottom;
            }

            return null;
        }

        /// <summary>
        /// Narrows the room at <paramref name="top"/> by the earlier floats that begin lower but still beside a box of the height
        /// <see cref="CssBox.HeightBesideFloats"/>: one with `clear` below another, or one that found no room higher up.
        /// </summary>
        private static void NarrowByLowerFloats(CssBox box, double top, ref (double Left, double Right, double? FirstBottom, double? LastBottom) room)
        {
            foreach (var floated in FloatsPushedDownBefore(box))
            {
                var floatTop = floated.FlowOuterTopEdgeIn(box);
                var floatBottom = floated.FlowOuterBottomEdgeIn(box);
                if (floatTop <= top || floatTop >= top + box.HeightBesideFloats - 0.01 || floatBottom <= floatTop) continue;

                if (floated.EffectiveFloatSide == Floating.Left) room.Left = Math.Max(room.Left, floated.FlowRightEdgeIn(box) + floated.ActualMarginRight);
                else room.Right = Math.Min(room.Right, floated.FlowLeftEdgeIn(box) - floated.ActualMarginLeft);

                room.FirstBottom = Math.Min(room.FirstBottom ?? double.PositiveInfinity, floatBottom);
            }
        }

        /// <summary>The floats before <paramref name="box"/> in its formatting context that stand lower than the content they are written in.</summary>
        private static IEnumerable<CssBox> FloatsPushedDownBefore(CssBox box)
        {
            if (box.HtmlContainer is not { FloatsPushedDown.Count: > 0 } container || box.ParentBox is null) yield break;

            var context = DomUtils.FormattingContextOf(box.ParentBox);

            foreach (var floated in container.FloatsPushedDown)
            {
                if (floated.ParentBox is { } parent && DomUtils.FormattingContextOf(parent) == context && DomUtils.ComesBefore(floated, box)) yield return floated;
            }
        }

        /// <summary>
        /// Whether a block that keeps clear of the floats, now that it is laid out and its height is known, lies on an earlier float that begins below its top
        /// edge. It then has to be placed again with that height.
        /// </summary>
        internal static bool LiesOnALowerFloat(CssBox box)
        {
            var bottom = box.ActualBottom;

            // One that goes on in the next fragmentainer is taken to fill it: how far it goes is not known, and it cannot become narrower there.
            if (box.PendingBreakToken is { } goesOn && box.HtmlContainer is { HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: false } } container)
            {
                bottom = Math.Max(bottom, container.PageTopOf(goesOn.ResumeSlotIndex + 1));
            }

            var height = bottom - box.Location.Y;
            if (height <= box.HeightBesideFloats + 0.01) return false;

            foreach (var floated in FloatsPushedDownBefore(box))
            {
                if (floated.FlowOuterTopEdgeIn(box) is var top && top > box.Location.Y && top < bottom - 0.01
                    && floated.FlowOuterBottomEdgeIn(box) > top
                    && floated.FlowLeftEdgeIn(box) - floated.ActualMarginLeft < box.ActualRight - 0.01
                    && floated.FlowRightEdgeIn(box) + floated.ActualMarginRight > box.Location.X + 0.01)
                {
                    box.HeightBesideFloats = height;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The left edge of a border box of the given width between two edges: automatic margins share what is left over, and in a <c>rtl</c> block it stands at the right.</summary>
        internal static double PlaceInRoom(CssBox box, double left, double right, double width)
        {
            var isRightAuto = box.MarginRight.Value.IsKeyword;

            if (box.MarginLeft.Value.IsKeyword) return left + Math.Max(0, right - left - width) * (isRightAuto ? 0.5 : 1);

            return box.ContainingBlock.Direction.Value == DirectionMode.Rtl && !isRightAuto ? right - width : left;
        }

        /// <summary>Where a line of <paramref name="block"/> at <paramref name="top"/> begins and ends between the floats that come before the block.</summary>
        internal static (double Left, double Right) LinesBesideEarlierFloats(CssBox block, double top)
        {
            var (left, right, _, _) = MeasureExtentBesideFloats(block, top, block.ClientLeft, block.ClientRight);
            return (left, right);
        }

        private static (double Left, double Right, double? FirstBottom, double? LastBottom) MeasureExtentBesideFloats(CssBox block, double top, double left, double right)
        {
            // No float anywhere in the document: nothing can narrow the extent, so skip the transient line box.
            if (block.HtmlContainer is { HasFloatedBoxes: false })
                return (left, right, null, null);

            // The line box only carries the coordinates the lookups read, but its constructor adds it to the owner's
            // line boxes, so it is taken off again: a container left with a line box of its own was read as holding
            // inline content and its children's words were emitted a second time.
            var line = new CssLineBox(block) { ContentLeft = left, ContentRight = right };
            var coordinates = new CssLineBoxCoordinates
            {
                Line = line,
                CurrentX = left,
                CurrentY = top,
                MaxRight = right,
                MaxBottom = top,
                PlacesTheOwner = true
            };

            try
            {
                var leftFloat = LeftFloatAt(coordinates, block);
                var rightFloat = RightFloatAt(coordinates, block);

                var leftBottom = leftFloat?.FlowOuterBottomEdgeIn(block);
                var rightBottom = rightFloat?.FlowOuterBottomEdgeIn(block);
                var first = leftBottom is { } a && rightBottom is { } b ? Math.Min(a, b) : leftBottom ?? rightBottom;
                var last = leftBottom is { } c && rightBottom is { } d ? Math.Max(c, d) : leftBottom ?? rightBottom;

                return (leftFloat is null ? left : Math.Max(left, leftFloat.FlowRightEdgeIn(block) + leftFloat.ActualMarginRight),
                    rightFloat is null ? right : Math.Min(right, rightFloat.FlowLeftEdgeIn(block) - rightFloat.ActualMarginLeft), first, last);
            }
            finally
            {
                block.LineBoxes.Remove(line);
            }
        }

        /// <summary>The x a line at <paramref name="coordinates"/> must start at to clear the left float <paramref name="floatBox"/>: its margin edge, or its <c>shape-outside</c> edge over the line's band.</summary>
        private static double FloatLeftEdge(Canvas g, CssBox floatBox, CssLineBoxCoordinates coordinates, CssBox reader) =>
            FloatShapeOutline.LeftEdge(g, floatBox, coordinates.CurrentY, coordinates.Line.OwnerBox.ActualLineHeight, coordinates.Line.ContentLeft, reader);

        /// <summary>
        /// Moves the cursor past the left float it stands in, with <paramref name="spacing"/>. The line box begins at the float (CSS 2.1 section 9.5), so the
        /// `text-indent` of the line is measured from there: the float is looked for from where the line would begin without the indent, and the indent is added to its edge.
        /// </summary>
        /// <returns>Whether there is such a float.</returns>
        private static bool StepBesideLeftFloat(Canvas g, CssBox blockBox, CssBox reader, CssLineBoxCoordinates coordinates, double spacing, bool atLineStart, bool isRtl)
        {
            var indent = isRtl ? 0 : GetLineTextIndent(blockBox, coordinates.Line.Equals(blockBox.LineBoxes[0]), coordinates.Line.FollowsForcedBreak);
            // After the first word only a negative one counts: the words it lets stand over the edge of the float are where they belong.
            if (!atLineStart) indent = Math.Min(0, indent);

            coordinates.CurrentX -= indent;
            var leftFloat = LeftFloatAt(coordinates, reader, g);
            if (leftFloat is not null) coordinates.CurrentX = FloatLeftEdge(g, leftFloat, coordinates, reader) + spacing;
            coordinates.CurrentX += indent;

            return leftFloat is not null;
        }

        /// <summary>The right-float counterpart of <see cref="FloatLeftEdge"/>: the x a line must end at.</summary>
        private static double FloatRightEdge(Canvas g, CssBox floatBox, CssLineBoxCoordinates coordinates, CssBox reader) =>
            FloatShapeOutline.RightEdge(g, floatBox, coordinates.CurrentY, coordinates.Line.OwnerBox.ActualLineHeight, coordinates.Line.ContentRight, reader);

        /// <summary>
        /// The more restrictive of the last LEFT float intersecting the line at <paramref name="reference"/>'s
        /// position - combining <see cref="DomUtils.GetLastLeftIntersectingFloatBox"/> (a float preceding
        /// <paramref name="reference"/> as a sibling of it, or of one of its ancestors) with
        /// <see cref="GetIntersectingInlineFloat"/> (a float <see cref="FlowBox"/> placed directly among
        /// <paramref name="reference"/>'s own inline content, issue #1038) - since neither one alone can
        /// discover a float the other shape reaches. A document with no float in the #1038 shape leaves
        /// <see cref="CssLineBoxCoordinates.InlineFloats"/> empty, so this returns exactly what the
        /// ancestor-only lookup already did on its own.
        /// </summary>
        /// <remarks>
        /// Shared rather than duplicated: originally a local function inside <see cref="FlowBox"/> (which
        /// still calls it, passing its own <c>coordinates</c>/<c>box</c>), promoted to a standalone method
        /// once <see cref="FitAtomicInlineOnLine"/> needed the identical combining logic for an atomic
        /// inline-level box's own line-fit check (issue #1105) - a float living among the SAME box's
        /// inline content must narrow that check's available width exactly as it narrows an ordinary
        /// word's, and a plain <see cref="DomUtils.GetLastLeftIntersectingFloatBox"/> call there would miss
        /// it precisely as this method's own remarks describe.
        /// </remarks>
        private static CssBox? LeftFloatAt(CssLineBoxCoordinates coordinates, CssBox reference, Canvas? g = null)
        {
            var found = LeftFloatAtCore(coordinates, reference);

            if (HoldsFloats(coordinates, reference))
            {
                var top = coordinates.CurrentY;
                coordinates.CurrentY = FootOfTheLine(coordinates);
                var atTheFoot = LeftFloatAtCore(coordinates, reference);
                coordinates.CurrentY = top;

                if (BeginsBesideTheLine(atTheFoot, coordinates)
                    && (found is null || atTheFoot!.FlowRightEdgeIn(reference) + atTheFoot.ActualMarginRight > found.FlowRightEdgeIn(reference) + found.ActualMarginRight)) found = atTheFoot;
            }

            // A float of another column does not narrow a line of this one (css-multicol-1 section 2: a float belongs to the column box it appears in):
            // a float in the next column of an earlier page, still ending below a line's top where a later page starts, found a line of the first column
            // by its Y alone, and the line was started at the float's far edge, past the container.
            if (found is not null && reference.HtmlContainer is { CurrentFragmentainer: { HasOwnBand: true } }
                && (found.FlowRightEdgeIn(reference) + found.ActualMarginRight <= coordinates.Line.ContentLeft
                    || found.FlowLeftEdgeIn(reference) - found.ActualMarginLeft >= coordinates.Line.ContentRight))
            {
                found = null;
            }

            // A float with a shape-outside narrows only the lines its shape reaches, and only until the cursor is past the
            // shape's edge at this line's band: past it, the float no longer collides with the cursor (css-shapes-1 §2.1).
            return found is not null && g is not null && FloatShapeOutline.HasShape(found)
                   && coordinates.CurrentX >= FloatLeftEdge(g, found, coordinates, reference) - 0.01
                ? null
                : found;
        }

        private static bool HoldsFloats(CssLineBoxCoordinates coordinates, CssBox reference) =>
            coordinates.InlineFloats is { Count: > 0 } || reference.HtmlContainer is { HasFloatedBoxes: true };

        /// <summary>
        /// Just above the foot of a line of the block's own <c>line-height</c> at the cursor. A line is shortened by every float beside any part of it (CSS 2.1 section 9.5), and one
        /// may begin below its top: a picture under another one whose foot is between two lines.
        /// </summary>
        private static double FootOfTheLine(CssLineBoxCoordinates coordinates) =>
            coordinates.CurrentY + Math.Max(0, coordinates.Line.OwnerBox.ActualLineHeight - DomUtils.FloatFitTolerance);

        /// <summary>Whether <paramref name="floated"/> begins below the top of the line in progress and is not one that was put below that line.</summary>
        private static bool BeginsBesideTheLine(CssBox? floated, CssLineBoxCoordinates coordinates) =>
            floated is not null && floated.FlowOuterTopEdge > coordinates.CurrentY && coordinates.FloatsDeferredBelowTheLine?.Contains(floated) != true;

        private static CssBox? LeftFloatAtCore(CssLineBoxCoordinates coordinates, CssBox reference)
        {
            var ancestorFloat = LineOwnerIsIsolatedFromOuterFloats(coordinates, reference)
                ? null
                : DomUtils.GetLastLeftIntersectingFloatBox(reference, coordinates);
            var inlineFloat = GetIntersectingInlineFloat(coordinates, Floating.Left);

            if (ancestorFloat is null) return inlineFloat;
            if (inlineFloat is null) return ancestorFloat;

            return inlineFloat.FlowRightEdgeIn(reference) + inlineFloat.ActualMarginRight
                   > ancestorFloat.FlowRightEdgeIn(reference) + ancestorFloat.ActualMarginRight
                ? inlineFloat
                : ancestorFloat;
        }

        /// <summary>
        /// Whether <paramref name="reference"/> is the block whose lines are being laid out AND that block
        /// is an out-of-flow box, a table cell, or a grid or flex item - a formatting-context root that is
        /// not itself placed beside outside floats - so no float outside it can shorten those lines.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/CSS21/visuren.html#block-formatting">CSS 2.1 §9.4.1</see>: a line
        /// box is shortened only by floats in its own block formatting context, and a box that establishes a
        /// new one contains its floats and is unaffected by any outside it (issue #1335 - a preceding
        /// <c>float: left</c> pushed an absolutely positioned box's inline content 523pt to the right, off
        /// the page). The ancestor walk in <see cref="DomUtils.GetLastLeftIntersectingFloatBox"/> cannot
        /// apply this itself at its starting level: the box it starts from is also the box being
        /// <i>placed</i> by <c>FloatBoxLeft</c>, and a float must still see its own preceding siblings (see
        /// the note in <c>FindIntersectingFloatBox</c>). Line flow knows its own owner, so it asks here
        /// instead. Only the owner itself is tested: when <paramref name="reference"/> is a descendant, the
        /// walk climbs to the owner and its non-starting-level check already stops there.
        /// </remarks>
        private static bool LineOwnerIsIsolatedFromOuterFloats(CssLineBoxCoordinates coordinates, CssBox reference)
        {
            if (!ReferenceEquals(reference, coordinates.Line.OwnerBox)) return false;

            // Only the roots that are not themselves placed beside a float: an in-flow root
            // (`overflow: hidden`, a table caption) has to avoid the floats next to it (CSS 2.1 §9.5), and
            // this engine does that by narrowing its lines, so those keep the outer float lookup.
            return reference.IsFloated
                   || reference.IsPageFloated
                   || reference.IsAbsolutelyPositioned
                   || reference.DerivedStyle.ActualDisplay == Keywords.TableCell
                   // Horizontal lines in vertical text: their block is placed clear of the floats along the vertical lines.
                   || !reference.WritingMode.Value.IsVertical() && reference.ParentBox?.WritingMode.Value.IsVertical() == true
                   || reference.ParentBox?.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.InlineFlex
                       or Keywords.Grid or Keywords.InlineGrid;
        }

        /// <summary>
        /// The RIGHT-float counterpart of <see cref="LeftFloatAt"/> - see its own remarks for why this is
        /// shared between <see cref="FlowBox"/> and <see cref="FitAtomicInlineOnLine"/> rather than
        /// duplicated, and why the two sides combine <see cref="DomUtils.GetLastRightIntersectingFloatBox"/>
        /// with <see cref="GetIntersectingInlineFloat"/> differently (narrowest reach wins here, matching
        /// <see cref="DomUtils.GetLastRightIntersectingFloatBox"/>'s own lookahead convention).
        /// </summary>
        private static CssBox? RightFloatAt(CssLineBoxCoordinates coordinates, CssBox reference)
        {
            var found = RightFloatAtCore(coordinates, reference);
            if (!HoldsFloats(coordinates, reference)) return found;

            var top = coordinates.CurrentY;
            coordinates.CurrentY = FootOfTheLine(coordinates);
            var atTheFoot = RightFloatAtCore(coordinates, reference);
            coordinates.CurrentY = top;

            return BeginsBesideTheLine(atTheFoot, coordinates)
                   && (found is null || atTheFoot!.FlowLeftEdgeIn(reference) - atTheFoot.ActualMarginLeft < found.FlowLeftEdgeIn(reference) - found.ActualMarginLeft) ? atTheFoot : found;
        }

        private static CssBox? RightFloatAtCore(CssLineBoxCoordinates coordinates, CssBox reference)
        {
            var ancestorFloat = NotPastTheLine(DomUtils.GetLastRightIntersectingFloatBox(reference, coordinates));
            var inlineFloat = NotPastTheLine(GetIntersectingInlineFloat(coordinates, Floating.Right));

            if (ancestorFloat is null) return inlineFloat;
            if (inlineFloat is null) return ancestorFloat;

            return inlineFloat.FlowLeftEdgeIn(reference) - inlineFloat.ActualMarginLeft
                   < ancestorFloat.FlowLeftEdgeIn(reference) - ancestorFloat.ActualMarginLeft
                ? inlineFloat
                : ancestorFloat;

            // A float that begins where the line ends or later does not shorten it: one in the second column that goes on to the next page is beside the lines of
            // the first column there by its Y alone, and gave them its own edge to end at, over the text of the second column.
            CssBox? NotPastTheLine(CssBox? floated) =>
                floated is not null && floated.FlowLeftEdgeIn(reference) - floated.ActualMarginLeft >= coordinates.Line.ContentRight ? null : floated;
        }

        /// <summary>
        /// Whether <paramref name="child"/> is an <c>inline-block</c> that has to be laid out as a
        /// genuine atomic box (<see cref="FlowAtomicBlockContentChild"/>) rather than have its content
        /// flowed into <paramref name="parent"/>'s own line boxes.
        /// </summary>
        /// <remarks>
        /// <para>
        /// An atomic inline establishes its own formatting context
        /// (<see href="https://www.w3.org/TR/css-display-3/#atomic-inline">css-display-3 §2.3</see>): its lines are its own, wrapped inside its own width, and the line it stands
        /// on is made around its margin box. Flattened, its words went to the line breaker of the parent, which wrapped them at the parent's measure
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1053">#1053</see>), and the line was as high as their text was, not as the box.
        /// </para>
        /// <para>
        /// The exception is a box of text alone whose forced line breaks make it longer than a page: as an atomic box it could not be broken, and its lines past the
        /// foot of the page would be cut. It is one only where its content does not fit on one line inside it (issue #1053), holds a block (issue #473), or is placed
        /// against the box's own edges.
        /// </para>
        /// <para>
        /// The measurement is made in border-box terms on both sides, because
        /// <see cref="GetMaxContentWidth"/> reports a box's own border and padding along with its
        /// content. A declared <c>width</c> names the used width directly
        /// (<see cref="ResolveAtomicInlineDeclaredWidth"/>'s rule, deliberately not assigned here — this
        /// runs before the cursor reaches the box's content edge); an <c>auto</c> one is shrink-to-fit
        /// (CSS 2.1 §10.3.9), which only wraps when the content cannot fit the containing block either.
        /// </para>
        /// </remarks>
        private static async ValueTask<bool> LaysOutAsAnAtomicBox(Canvas g, CssBox child, CssBox parent, double blockTop)
        {
            if (child.DerivedStyle.ActualDisplay is not Keywords.InlineBlock || child.IsImage || ReferenceEquals(child, parent))
            {
                return false;
            }

            // Any other is laid out by itself as well: its lines are its own, and the line it is on is made around its margin box (RegisterAtomicInline). Only a box
            // of so many lines that no page holds it is not, so that its lines are on both sides of a break.
            var forcedBreaks = CountForcedLineBreaks(child);
            if (forcedBreaks == 0 || FitsAFragmentainer(child, forcedBreaks)) return true;

            if (HasBlockLevelDescendant(child)) return true;

            // Content aligned within the box, or flowing right to left, is placed against the box's own edges, which the lines of its parent do not know. And in text of
            // both directions the box is one character of the paragraph around it (UAX#9 section 3.3.2), so its words are put in order among themselves.
            if ((child.Boxes.Count > 0 || child.IsGeneratedBlockOfText) && (AlignsItsOwnLines(child) || child.PlaceholderLevel > 0 || HoldsRightToLeftText(child) || child.Boxes.Any(static b => b is CssBoxMath))) return true;

            var available = PageAwareWidthBasis(child.ContainingBlock, blockTop);

            if (CssValueParser.IsValidLength(child.Width))
            {
                var declared = CssValueParser.ParseLength(child.Width, available, child);

                available = child.BoxSizing.Value is BoxSizingMode.BorderBox
                    ? Math.Max(declared, child.ActualBorderLeftWidth + child.ActualPaddingLeft
                        + child.ActualPaddingRight + child.ActualBorderRightWidth)
                    : declared + child.ActualBoxSizeIncludedWidth;
            }
            else
            {
                available -= child.ActualMarginLeft + child.ActualMarginRight;
            }

            if (available <= 0) return false;


            // A hair of slack, so a box whose content measures its own width exactly - the overwhelmingly
            // common `width` set to fit its label - is not pushed onto the atomic path by rounding.
            return await GetMaxContentWidth(g, child) > available + 0.01;
        }

        /// <summary>Whether the inline content of <paramref name="box"/> is aligned within it (<c>text-align</c> other than start in a left-to-right box) or runs right to left, so its lines have to be the box's own.</summary>
        private static bool AlignsItsOwnLines(CssBox box) =>
            box.Direction.Value == DirectionMode.Rtl
            || box.ActualTextAlignAll is HorizontalAlignment.Right or HorizontalAlignment.Center or HorizontalAlignment.Justify or HorizontalAlignment.End;

        /// <summary>Whether the inline content of <paramref name="box"/>, down to the atomic inlines in it, has a character that is not of plain left-to-right text.</summary>
        private static bool HoldsRightToLeftText(CssBox box)
        {
            if (box.IsGeneratedBlockOfText && box.BidiLevels is { } own && Array.Exists(own, static level => level != 0)) return true;

            foreach (var child in box.Boxes)
            {
                if (child.BidiLevels is { } levels && Array.Exists(levels, static level => level != 0)) return true;
                if (!DomUtils.IsAtomicInline(child) && HoldsRightToLeftText(child)) return true;
            }

            return false;
        }

        /// <summary>
        /// How many forced line breaks (<c>&lt;br&gt;</c>, or a newline a <c>white-space</c> value preserves) <paramref name="box"/> holds in its own inline content. Any makes
        /// more than one line, and flowed into its parent's lines instead, a break would end the parent's line, not the box's. Nested atomic inlines have lines of their own and
        /// are not looked into.
        /// </summary>
        private static int CountForcedLineBreaks(CssBox box)
        {
            var count = 0;

            foreach (var childBox in box.Boxes)
            {
                if (childBox.DerivedStyle.ActualDisplay == Keywords.None) continue;
                if (childBox.IsBrElement) count++;
                else if (childBox.PreservesBreaks && childBox.Text is { } text) count += text.Count(static c => c == '\n');
                else if (!DomUtils.IsAtomicInline(childBox)) count += CountForcedLineBreaks(childBox);
            }

            return count;
        }

        /// <summary>
        /// Whether an inline-block with <paramref name="forcedBreaks"/> forced breaks fits a fragmentainer. An atomic box does not split across fragmentainers: one that
        /// would straddle a break goes to the next with its line (<see cref="BreaksBeforeAnAtomicInlineThatStraddles"/>), and one too tall for any is flowed line by line into
        /// its parent, where its lines can be on both sides of the break.
        /// </summary>
        private static bool FitsAFragmentainer(CssBox box, int forcedBreaks)
        {
            if (box.HtmlContainer is not { CurrentFragmentainer: { IsFragmenting: true } fragmentainer } container) return true;

            var height = (forcedBreaks + 1) * box.ActualLineHeight
                         + box.ActualBorderTopWidth + box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderBottomWidth;

            // Of a column too it is the page that counts: one that is short, under the text above its container, is not the last the box can go to.
            return height <= container.PageBandHeightOf(fragmentainer.SlotIndex) - (fragmentainer.HeaderRoomOnTheNextPage ?? 0) - fragmentainer.BandEndInsetOf(fragmentainer.SlotIndex);
        }

        /// <summary>
        /// Whether <paramref name="box"/> has a genuinely block-level box anywhere in its subtree - looking
        /// THROUGH nested atomic inline-level boxes rather than stopping at them, unlike
        /// <see cref="DomUtils.ContainsInlinesOnly"/>'s own deep-descent counterpart in <c>DomParser</c>
        /// (which deliberately treats an atomic box as opaque for DOM-fixup purposes - see issue #473).
        /// Used to decide whether an inline-block box needs FlowAtomicBlockContentChild's block-content
        /// layout path rather than the ordinary recursive-inline-flow one: a
        /// <c>&lt;table style="display:inline-block"&gt;</c> whose rows were wrapped in a synthesized,
        /// <c>Display=InlineTable</c> anonymous box (an inline-block table isn't <see cref="CssBox.IsBlock"/>,
        /// so <c>DomParser.CorrectAnonymousTablesGenerateMissingParents</c> gives it an inline-table wrapper
        /// rather than a block one) has only ONE direct child, and that child is itself
        /// <see cref="CssBox.IsInline"/> - a shallow check reports "purely inline content" for a box that in
        /// fact holds a whole table's worth of block-level rows one level further down.
        /// </summary>
        private static bool HasBlockLevelDescendant(CssBox box)
        {
            foreach (var childBox in box.Boxes)
            {
                if (childBox.DerivedStyle.ActualDisplay == Keywords.None) continue;
                if (!childBox.IsInline) return true;
                if (HasBlockLevelDescendant(childBox)) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether the lines of a vertical box have their content on a common center line (CSS Writing Modes 4 section 4.2: the dominant baseline is the central
        /// one, except where all text lies on its side, which is set on its alphabetic baseline as in a horizontal line).
        /// </summary>
        private static bool AlignsLinesOnTheCentralBaseline(CssBox blockBox) => blockBox.EffectiveTextOrientation is not TextOrientation.Sideways;

        /// <summary>What the content area of <paramref name="word"/> takes on the two sides of the baseline of a vertical line.</summary>
        private static LineBoxExtent OwnExtentInVerticalLine(CssRect word, double thickness, bool isCentral, CssBox blockBox)
        {
            if (word is CssRectAtomicInline { OwnerBox: var atomic } && VerticalBaselineOf(atomic) is { } own)
            {
                var above = atomic.ParentBox!.WritingMode.Value == WritingMode.SidewaysLr
                    ? own - atomic.Location.X + atomic.ActualMarginLeft
                    : atomic.ActualRight + atomic.ActualMarginRight - own;
                return new LineBoxExtent(above, thickness - above);
            }

            // A picture takes its margin box of the line (CSS 2.1 section 10.8.1), as in a horizontal one.
            var (over, under) = EdgesOfAPictureAcross(word, blockBox);
            thickness += over + under;

            if (isCentral) return new LineBoxExtent(thickness / 2, thickness / 2);
            if (word.IsImage) return new LineBoxExtent(thickness, 0);

            var ascent = (word.FirstLineStyle ?? word.OwnerBox).ActualFont.Ascent;

            return new LineBoxExtent(ascent, thickness - ascent);
        }

        /// <summary>
        /// The margin, border and padding of a picture in a vertical line of <paramref name="blockBox"/> on the side over its text and on the other one; none for a word that is no
        /// picture, and for one that is laid out by itself, whose edges are those of the block.
        /// </summary>
        private static (double Over, double Under) EdgesOfAPictureAcross(CssRect word, CssBox blockBox)
        {
            if (!word.IsImage || word is CssRectAtomicInline || ReferenceEquals(word.OwnerBox, blockBox)) return (0, 0);

            var box = word.OwnerBox;
            var left = box.ActualMarginLeft + box.ActualBorderLeftWidth + box.ActualPaddingLeft;
            var right = box.ActualMarginRight + box.ActualBorderRightWidth + box.ActualPaddingRight;

            return box.WritingMode.Value == WritingMode.SidewaysLr ? (left, right) : (right, left);
        }

        /// <summary>
        /// Where the baseline of an atomic inline box of vertical text in a vertical line is, as physical X: that of the last line of an <c>inline-block</c> and of the first of a table, as
        /// in a horizontal line (CSS 2.1 section 10.8.1). Null where it has none of its own, and the middle of its margin box stands for it.
        /// </summary>
        private static double? VerticalBaselineOf(CssBox box)
        {
            var takesTheFirst = box.DerivedStyle.ActualDisplay != Keywords.InlineBlock;
            return box.IsRubyColumn || !takesTheFirst && box.Overflow.Value != Overflow.Visible || DomUtils.AppliesLayoutContainment(box) ? null : In(box, takesTheFirst);

            static double? In(CssBox box, bool takesTheFirst)
            {
                if (!box.WritingMode.Value.IsVertical()) return null;

                for (var i = 0; i < box.LineBoxes.Count; i++)
                {
                    var line = box.LineBoxes[takesTheFirst ? i : box.LineBoxes.Count - 1 - i];
                    if (line.Words.Count == 0) continue;

                    var startsAtRight = WritingModeFrame.For(box).BlockStartIsRight;
                    var (left, right) = line.VerticalLineEdges(startsAtRight);
                    return startsAtRight ? right - line.VerticalBaselineOffset : left + line.VerticalBaselineOffset;
                }

                for (var i = 0; i < box.Boxes.Count; i++)
                {
                    var child = box.Boxes[takesTheFirst ? i : box.Boxes.Count - 1 - i];
                    if (!child.IsExcludedFromFlow && child.DerivedStyle.ActualDisplay != Keywords.None && !child.IsInline && In(child, takesTheFirst) is { } baseline) return baseline;
                }

                return null;
            }
        }

        /// <summary>
        /// Moves the words of a filled vertical line across it, from the block-start edge they were placed at onto the baseline they share: the leading is then on
        /// both sides of the text, and text of another size or font has the same axis.
        /// </summary>
        private static void AlignVerticalLine(CssLineBox line, WritingModeFrame frame, LineBoxExtent extent, double thickness, double blockOffset, bool isCentral)
        {
            var block = line.OwnerBox;
            var overIsBlockStart = frame.BlockStartIsRight || block.WritingMode.Value == WritingMode.SidewaysLr;
            extent = IncludeEdgeAlignedHeights(extent, line);
            var lineOver = (thickness - extent.Height) / 2;
            var baseline = lineOver + extent.AboveBaseline;

            double first = double.MaxValue, last = double.MinValue;

            foreach (var word in line.Words)
            {
                var own = OwnExtentInVerticalLine(word, word.Width, isCentral, block);
                var over = BaselineOf(word) - own.AboveBaseline - RaiseInVerticalLine(word, own, block, isCentral) + EdgesOfAPictureAcross(word, block).Over;
                var start = overIsBlockStart ? over : thickness - over - word.Width;

                word.Left = frame.ToPhysical(new Rect(0, blockOffset + start, word.Height, word.Width)).X;
                first = Math.Min(first, start);
                last = Math.Max(last, start + word.Width);
            }

            if (first > last) return;

            line.VerticalStartLeading = first;
            line.VerticalEndLeading = thickness - last;
            line.VerticalBaselineOffset = overIsBlockStart ? baseline : thickness - baseline;

            // What `vertical-align` puts at an edge of the line has a baseline of its own there (CSS 2.1 section 10.8.1).
            double BaselineOf(CssRect word)
            {
                if (EdgeAlignedBoxAround(word, block) is not { } aligned || !line.EdgeAlignedText.TryGetValue(aligned, out var held)) return baseline;

                return aligned.VerticalAlign.Value.Keyword is VerticalAlignment.Top ? lineOver + held.AboveBaseline : lineOver + extent.Height - held.BelowBaseline;
            }
        }

        /// <summary>
        /// The box that <c>vertical-align: top</c> or <c>bottom</c> puts at an edge of a vertical line of <paramref name="blockBox"/> with <paramref name="word"/> in it: a picture or
        /// an atomic box itself, or an inline around the word. Null when the baseline of the line governs it.
        /// </summary>
        private static CssBox? EdgeAlignedBoxAround(CssRect word, CssBox blockBox)
        {
            var box = word.OwnerBox;
            if (ReferenceEquals(box, blockBox)) return null;
            if (word.IsImage && box.VerticalAlign.Value is { IsValue: false, Keyword: VerticalAlignment.Top or VerticalAlignment.Bottom }) return box;

            return EdgeAlignedInlineAround(box, blockBox);
        }

        /// <summary>
        /// <see cref="CumulativeRaiseOf"/> of a word of a vertical line that takes <paramref name="own"/> of it: a picture and an atomic box are aligned by their margin box
        /// where <c>vertical-align</c> refers to the extent of the box itself (CSS 2.1 section 10.8.1).
        /// </summary>
        private static double RaiseInVerticalLine(CssRect word, LineBoxExtent own, CssBox blockBox, bool isCentral)
        {
            var box = word.OwnerBox;
            var raise = CumulativeRaiseOf(box, blockBox, isCentral);

            return word.IsImage && !ReferenceEquals(box, blockBox) && HasStyleOfItsOwn(box) && box.VerticalAlign.Value is { IsValue: false, Keyword: var keyword }
                ? raise + RaiseByItsExtent(keyword, (box.ParentBox ?? box).ActualFont, own, isCentral)
                : raise;
        }

        /// <summary>
        /// How far <c>vertical-align: middle</c>, <c>text-top</c> or <c>text-bottom</c> raises a box that takes <paramref name="own"/> of its line above the baseline of its parent, whose
        /// font is <paramref name="parentFont"/>; 0 for every other keyword. With <paramref name="isCentral"/> the baseline is the middle of the content area.
        /// </summary>
        private static double RaiseByItsExtent(VerticalAlignment? keyword, Font parentFont, LineBoxExtent own, bool isCentral)
        {
            var parentAbove = isCentral ? parentFont.Height / 2 : parentFont.Ascent;

            return keyword switch
            {
                VerticalAlignment.Middle => XHeightOf(parentFont) / 2 - (own.AboveBaseline - own.BelowBaseline) / 2,
                VerticalAlignment.TextTop => parentAbove - own.AboveBaseline,
                VerticalAlignment.TextBottom => own.BelowBaseline - (parentFont.Height - parentAbove),
                _ => 0
            };
        }

        /// <summary>
        /// The total thickness a line box holding <paramref name="word"/> is obliged to occupy — the
        /// two sides of <see cref="LineBoxContributionOf"/> summed. Used by the vertical-writing-mode
        /// engine to look for the room of a line it has not filled yet.
        /// </summary>
        private static double LineBoxExtentOf(CssRect word, CssBox blockBox) =>
            // No double-overline reservation here: vertical-writing-mode decoration geometry is still
            // horizontal-only (issue #1075's own remaining scope), so reserving ascent-side headroom for
            // a decoration that direction doesn't even apply to yet would only inflate the column for no
            // current benefit.
            LineBoxContributionOf(word, blockBox, pixelsPerPoint: 0, reserveDoubleOverlineReach: false, AlignsLinesOnTheCentralBaseline(blockBox)).Height;

        /// <summary>
        /// Whether <paramref name="blockBox"/>'s document is in quirks or limited-quirks mode, which size line boxes by the Quirks Mode Standard 3.3 and 3.4:
        /// the block's own <c>line-height</c> gives its line boxes no minimum height (no strut), and an inline box with no text and no border or padding
        /// along the line does not make a line taller.
        /// </summary>
        private static bool SizesLinesTheQuirkyWay(CssBox blockBox) =>
            blockBox.HtmlContainer?.DocumentMode is DocumentMode.Quirks or DocumentMode.LimitedQuirks;

        /// <summary>
        /// The line height calculation quirk (Quirks Mode Standard 3.3): an inline element box with no text, or only collapsed white space, and with no
        /// border or padding on the sides the line runs along acts as if its <c>line-height</c> were zero, so it adds nothing to the line's height.
        /// </summary>
        private static bool IsQuirkyEmptyInline(CssBox inline)
        {
            if (inline.HtmlTag is null || !SizesLinesTheQuirkyWay(inline)) return false;

            var spacing = inline.WritingMode.Value.IsVertical()
                ? inline.ActualBorderTopWidth + inline.ActualBorderBottomWidth + inline.ActualPaddingTop + inline.ActualPaddingBottom
                : inline.ActualBorderLeftWidth + inline.ActualBorderRightWidth + inline.ActualPaddingLeft + inline.ActualPaddingRight;

            return spacing == 0 && !HoldsText(inline);
        }

        // Whether anything inside holds text that is not collapsible white space, in an inline box or one it contains. It stops at the first.
        private static bool HoldsText(CssBox box)
        {
            foreach (var child in box.Boxes)
            {
                if (!HtmlUtils.IsNullOrCollapsibleWhitespace(child.Text) || HoldsText(child)) return true;
            }

            return false;
        }

        /// <summary>
        /// One inline box's share of a line box, split at the baseline, per
        /// <see href="https://www.w3.org/TR/CSS21/visudet.html#line-height">CSS 2.1 §10.8.1</see>: its
        /// glyph content area (<c>ascent</c>/<c>descent</c>) with the <b>leading</b> —
        /// <c>line-height - (ascent + descent)</c> — split in half and added to each side. A
        /// <c>line-height</c> larger than the font centres the content area in the line box rather than
        /// hanging it from the top; a smaller one makes the leading negative and the glyphs deliberately
        /// overflow the line on both sides.
        /// </summary>
        private static LineBoxExtent HalfLeadingExtentOf(Font font, double lineHeight)
        {
            var halfLeading = (lineHeight - font.Height) / 2;

            return new LineBoxExtent(font.Ascent + halfLeading, font.Height - font.Ascent + halfLeading);
        }

        /// <summary>
        /// <see cref="HalfLeadingExtentOf"/> for <paramref name="box"/>, extended on the ascent side by
        /// <see cref="FragmentPainter.DoubleOverlineExtraReachAbove"/> when <paramref name="box"/> itself
        /// carries a <c>double</c> overline (issue #1124) - so a line box reserves the headroom that
        /// decoration's outer stroke needs above the box's own top edge, rather than leaving it to
        /// whatever margin/pagination happens to already be there. Zero extra reach is the overwhelming
        /// common case and this is then identical to <see cref="HalfLeadingExtentOf"/>.
        /// </summary>
        private static LineBoxExtent HalfLeadingExtentWithDecoration(CssBox box, double pixelsPerPoint)
        {
            var extent = HalfLeadingExtentOf(box.ActualFont, box.ActualLineHeight);
            var reach = FragmentPainter.DoubleOverlineExtraReachAbove(box, pixelsPerPoint);
            return reach > 0 ? extent with { AboveBaseline = extent.AboveBaseline + reach } : extent;
        }

        /// <summary>
        /// CSS Text Decoration 4 section 4.4: the line box makes room for <c>text-emphasis</c> marks that would overflow it. A mark is a half-size
        /// glyph set just beyond the text's em box, so the side it is on has to reach the em box's edge plus the mark's height; the leading the
        /// line already has there counts towards that rather than adding to it. In a vertical writing mode the marks are beside the column on the
        /// side <c>right</c>/<c>left</c> names; either way it is one side's reach, which is all a column's thickness reads.
        /// </summary>
        private static LineBoxExtent WithEmphasisReach(CssBox box, LineBoxExtent extent)
        {
            var style = box.TextEmphasisStyle;
            if (string.IsNullOrEmpty(style) || style.Equals(Keywords.None, StringComparison.OrdinalIgnoreCase)) return extent;
            if (!TextEmphasisGrammar.TryParseStyle(style, out var mark) || mark.Glyph() is not { } glyph) return extent;

            var over = true;
            var right = true;
            if (box.TextEmphasisPosition is { Length: > 0 } position)
                TextEmphasisGrammar.TryParsePosition(position, out over, out right);
            if (box.WritingMode.Value.IsVertical()) over = right;

            var font = box.ActualFont;
            var markHeight = box.ActualFontForCodepoint(System.Text.Rune.GetRuneAt(glyph, 0), 0.5).Height;

            return over
                ? extent with { AboveBaseline = Math.Max(extent.AboveBaseline, font.Ascent + markHeight) }
                : extent with { BelowBaseline = Math.Max(extent.BelowBaseline, font.Height - font.Ascent + markHeight) };
        }

        /// <summary>
        /// How far a line box holding <paramref name="word"/> is obliged to reach on each side of its
        /// baseline, per <see href="https://www.w3.org/TR/CSS21/visudet.html#line-height">CSS 2.1
        /// §10.8.1</see>: the per-side largest <see cref="HalfLeadingExtentOf"/> among every inline box
        /// the text sits inside — the word's effective style and its owner's inline ancestors up to
        /// <paramref name="blockBox"/> — and the <b>strut</b>, an imaginary inline box carrying
        /// <paramref name="blockBox"/>'s own font and <c>line-height</c> that is present on every line
        /// box holding content.
        /// </summary>
        /// <remarks>
        /// The two sides are maximised <i>independently</i>, which is the whole reason this returns a
        /// pair rather than a height: a line's tallest box above the baseline need not be its deepest
        /// below, so the line can be taller than any single <c>line-height</c> on it. Summing to a
        /// height first — as this did before real baseline alignment existed — silently assumed every
        /// box shared one baseline offset, which is true only while every font on the line is the same
        /// size.
        /// <para>
        /// Replaced and atomic inline content is deliberately absent here: §10.8 sizes those from the
        /// element's own margin box rather than from font metrics. <see cref="ApplyVerticalAlignment"/>
        /// folds that geometry into the closed line's baseline extent; <c>MaxBottom</c> at the call site
        /// keeps the still-open line large enough for wrapping and fragmentation decisions.
        /// </para>
        /// <para>
        /// Shared by both line-layout engines — <see cref="FlowBox"/> for horizontal writing modes and
        /// <see cref="CreateVerticalLineBoxes"/> (via <see cref="LineBoxExtentOf"/>, which wants only the
        /// summed thickness) for vertical ones — so the two cannot drift into disagreeing about how tall
        /// a line is. The effective style is <see cref="CssRect.FirstLineStyle"/> when present, because a
        /// <c>::first-line</c> font or line-height can differ from the owner's normal style, and per
        /// CSS Pseudo 4 it replaces the root inline box's own contribution rather than joining it.
        /// </para>
        /// <para>
        /// The strut itself is skipped entirely when <paramref name="blockBox"/>.<see
        /// cref="CssBox.IsReplacedBlockWrapper"/>: that box is never a real inline formatting context an
        /// author could see, only the single-child bookkeeping wrapper built around a <c>display: block</c>
        /// replaced element so it has somewhere to be an atomic inline word. Reserving the strut there
        /// re-added the exact gap <c>display: block</c> exists to remove, and the excess compounded once
        /// per element (issue #1127).
        /// </para>
        /// </remarks>
        private static LineBoxExtent LineBoxContributionOf(CssRect word, CssBox blockBox, double pixelsPerPoint,
            bool reserveDoubleOverlineReach, bool isCentral = false, CssLineBox? line = null)
        {
            // The first-line pseudo wraps the root inline box, so its inherited font and line-height
            // replace the block's ordinary strut on that line and can reduce as well as increase the
            // line box. With no ::first-line in play the strut is the block's own, and the word's own
            // inline box contributes separately alongside it.
            var ownerBox = word.OwnerBox;
            // The strut is the block's own first-line style; the word's is its inline's (CssBox.FirstLineInlineStyle), which can differ.
            var strutStyle = word.FirstLineStyle is null ? blockBox : blockBox.ResolvedFirstLineStyle ?? word.FirstLineStyle;

            // The strut is not text: emphasis marks only make room where text they sit on is, not on a line holding nothing but an image.
            LineBoxExtent ExtentOf(CssBox box, bool text = true)
            {
                var extent = reserveDoubleOverlineReach
                    ? HalfLeadingExtentWithDecoration(box, pixelsPerPoint)
                    : HalfLeadingExtentOf(box.ActualFont, box.ActualLineHeight);
                if (text) extent = WithEmphasisReach(box, extent);

                return isCentral ? FromTheCenter(extent, box.ActualFont) : extent;
            }

            // A replaced flex/grid item is its own block container (the cascade blockifies it and
            // CorrectReplacedElementBoxes leaves it unwrapped), so it holds only its own atomic word and
            // no text a strut could serve: the same bookkeeping-only line as the wrapper's.
            //
            // In quirks and limited-quirks mode a line with no text has no strut (Quirks Mode Standard 3.4): a line holding only an image is the image's
            // height, with no descent hanging below it. A line with text keeps the block's own strut, as in a browser; the standard's "ignored" is for
            // the minimum height a line of nothing but replaced content would get.
            var extent = blockBox.IsReplacedBlockWrapper || blockBox.IsLaidOutAsItsOwnWord || blockBox is CssBoxMath || (word.IsImage && SizesLinesTheQuirkyWay(blockBox))
                ? default
                : ExtentOf(strutStyle, text: false);

            // An inline box with its own vertical-align (sub, super, a length...) is moved off the baseline
            // by that offset, and everything inside it moves too: CSS 2.1 §10.8 sizes the line from the
            // boxes where they end up, so a raised box reaches further above the baseline. Each box on the
            // chain from the word's owner outwards is shifted by its own offset plus every enclosing one's,
            // running down from the total as the loop passes each.
            var raise = CumulativeRaiseOf(ownerBox, blockBox, isCentral);

            // A replaced element's own line-height does not contribute; its margin box is added by
            // GrowLineToItsExtent instead. A non-replaced inline ancestor around it still owns an
            // ordinary inline box, so the loop below deliberately continues to include those.
            if (!word.IsImage)
                extent = Hold(ownerBox, extent, RaisedBy(ExtentOf(word.FirstLineStyle ?? ownerBox), raise));

            if (!ReferenceEquals(ownerBox, blockBox)) raise = AlignsItsTextToAnEdge(ownerBox) ? EnclosingRaiseOf(ownerBox, blockBox, isCentral) : raise - OwnRaiseOf(ownerBox, isCentral);

            // A word owned by the block itself has no inline ancestors. Starting at its parent in
            // that case would walk *outside* the line's formatting context and let an outer element's
            // larger font inflate this line (e.g. an 8pt chart value inside a 12pt table cell).
            for (var inlineAncestor = ReferenceEquals(ownerBox, blockBox) ? null : ownerBox.ParentBox;
                 inlineAncestor is not null && !ReferenceEquals(inlineAncestor, blockBox);
                 inlineAncestor = inlineAncestor.ParentBox)
            {
                // An ancestor with no text of its own to put on the line does not size it in quirks mode (Quirks Mode Standard 3.3).
                if (IsQuirkyEmptyInline(inlineAncestor))
                {
                    raise -= OwnRaiseOf(inlineAncestor, isCentral);
                    continue;
                }

                // On the first line an inline ancestor contributes the font it has there, which inherits from ::first-line.
                extent = Hold(inlineAncestor, extent, RaisedBy(
                    ExtentOf(word.FirstLineStyle is null ? inlineAncestor : inlineAncestor.FirstLineInlineStyle ?? inlineAncestor), raise));
                raise = AlignsItsTextToAnEdge(inlineAncestor) ? EnclosingRaiseOf(inlineAncestor, blockBox, isCentral) : raise - OwnRaiseOf(inlineAncestor, isCentral);
            }

            return extent;

            LineBoxExtent Hold(CssBox inline, LineBoxExtent ofTheLine, LineBoxExtent own)
            {
                if (line is null || EdgeAlignedInlineAround(inline, blockBox) is not { } edgeAligned) return ofTheLine.Union(own);

                line.HoldEdgeAlignedText(edgeAligned, own);
                return ofTheLine;
            }
        }

        /// <summary><paramref name="extent"/> of a box with the font <paramref name="font"/>, seen from the middle of the content area instead of from the alphabetic baseline.</summary>
        private static LineBoxExtent FromTheCenter(LineBoxExtent extent, Font font) => RaisedBy(extent, font.Height / 2 - font.Ascent);

        /// <summary>
        /// Whether <paramref name="box"/> has a <c>vertical-align</c> of its own: an element, a pseudo-element, or a picture in generated content, which is on the
        /// baseline of the box it is in. Text has the value of the box it is directly in.
        /// </summary>
        private static bool HasStyleOfItsOwn(CssBox box) => box.HtmlTag is not null || box.IsPseudoElement || box.ContentImage is not null;

        /// <summary>
        /// Whether <paramref name="box"/> is an inline box that <c>vertical-align: top</c> or <c>bottom</c> puts at an edge of its line, with everything in it: its aligned
        /// subtree (CSS 2.1 section 10.8.1) has a baseline of its own, which the raises inside count from.
        /// </summary>
        private static bool AlignsItsTextToAnEdge(CssBox box) =>
            HasStyleOfItsOwn(box) && !box.IsImage && box.DerivedStyle.ActualDisplay is Keywords.Inline
            && box.VerticalAlign.Value is { IsValue: false, Keyword: VerticalAlignment.Top or VerticalAlignment.Bottom };

        /// <summary>The inline whose aligned subtree <paramref name="box"/> is in on a line of <paramref name="lineOwner"/>, itself included, or null when the line's baseline governs it.</summary>
        private static CssBox? EdgeAlignedInlineAround(CssBox box, CssBox lineOwner)
        {
            CssBox? found = null;
            for (var inline = box; inline is not null; inline = inline.ParentBox)
            {
                if (ReferenceEquals(inline, lineOwner)) return found;
                if (found is null && AlignsItsTextToAnEdge(inline)) found = inline;
            }

            return null;
        }

        /// <summary>
        /// How far <paramref name="box"/>'s own <c>vertical-align</c> raises it above its parent's baseline
        /// (negative lowers it), or 0 for <c>baseline</c>, <c>top</c> and <c>bottom</c> - the last two align
        /// to the line box rather than to a baseline, so they have no offset to give a line its size.
        /// Always the same number <see cref="VerticalAlignDeltaOf"/> moves the box by, so the line is sized
        /// for the box where it ends up.
        /// </summary>
        /// <remarks>
        /// For <c>middle</c>, <c>text-top</c> and <c>text-bottom</c> the offset depends on the box's own
        /// extent, so it is read from the box's half-leading extent here - what the line is sized from -
        /// and not for an atomic box, which those keywords align by its margin box instead.
        /// </remarks>
        private static double OwnRaiseOf(CssBox box, bool isCentral = false)
        {
            if (!HasStyleOfItsOwn(box)) return 0;

            var align = box.VerticalAlign.Value;

            if (align.IsValue)
            {
                return align.Value is { } lengthOrCalc
                    ? CssValueParser.ParseLength(lengthOrCalc, box.ActualLineHeight, box)
                    : 0;
            }

            var keyword = align.Keyword;
            if (keyword is not (VerticalAlignment.Sub or VerticalAlignment.Super or VerticalAlignment.Middle
                    or VerticalAlignment.TextTop or VerticalAlignment.TextBottom))
            {
                return 0;
            }

            var parentFont = (box.ParentBox ?? box).ActualFont;

            if (keyword == VerticalAlignment.Sub) return -SubscriptShiftOf(parentFont);
            if (keyword == VerticalAlignment.Super) return SuperscriptShiftOf(parentFont);
            if (box.IsImage || DomUtils.IsAtomicInline(box)) return 0;

            var own = HalfLeadingExtentOf(box.ActualFont, box.ActualLineHeight);

            return RaiseByItsExtent(keyword, parentFont, isCentral ? FromTheCenter(own, box.ActualFont) : own, isCentral);
        }

        /// <summary>
        /// The raise of <paramref name="box"/> from the line's baseline: its own offset plus every enclosing
        /// inline's, up to but not including <paramref name="blockBox"/>, which owns the line. Inside an inline aligned to an edge of the line it is the raise from that
        /// inline's own baseline (<see cref="AlignsItsTextToAnEdge"/>).
        /// </summary>
        private static double CumulativeRaiseOf(CssBox box, CssBox blockBox, bool isCentral = false)
        {
            var total = 0d;

            for (var inline = box; inline is not null; inline = inline.ParentBox)
            {
                if (ReferenceEquals(inline, blockBox) || AlignsItsTextToAnEdge(inline)) return total;

                total += OwnRaiseOf(inline, isCentral);
            }

            // The line's owner is not above this box, so no inline between them is enclosing it.
            return 0;
        }

        /// <summary>By how much <c>vertical-align</c> puts the text of <paramref name="box"/> below the baseline of a line of <paramref name="lineOwner"/>, or 0.</summary>
        internal static double LoweringOf(CssBox box, CssBox lineOwner) => ReferenceEquals(box, lineOwner) ? 0 : Math.Max(0, -CumulativeRaiseOf(box, lineOwner));

        /// <summary>
        /// The raise <paramref name="box"/> inherits from the inlines enclosing it on a line owned by
        /// <paramref name="lineOwner"/>: nothing for the owner itself or for a box outside it, which the
        /// line's own alignment (a table cell's, say) governs rather than a raise.
        /// </summary>
        private static double EnclosingRaiseOf(CssBox box, CssBox lineOwner, bool isCentral = false) =>
            ReferenceEquals(box, lineOwner) || box.ParentBox is not { } parent
                ? 0
                : CumulativeRaiseOf(parent, lineOwner, isCentral);

        /// <summary><paramref name="extent"/> moved up by <paramref name="raise"/> (down when negative).</summary>
        private static LineBoxExtent RaisedBy(LineBoxExtent extent, double raise) =>
            raise == 0 ? extent : new LineBoxExtent(extent.AboveBaseline + raise, extent.BelowBaseline - raise);

        /// <summary>
        /// How far <c>vertical-align: sub</c> lowers a box: a fifth of the parent's font size plus a pixel,
        /// the offset Chromium and WebKit use (CSS 2.1 §10.8.1 leaves "the proper position for subscripts of
        /// the parent's box" to the UA). Taken from the parent's font, never the box's own.
        /// </summary>
        private static double SubscriptShiftOf(Font parentFont) => parentFont.Size / 5 + Length.PointsPerPx;

        /// <summary>
        /// How far <c>vertical-align: super</c> raises a box: a third of the parent's font size plus a
        /// pixel, as Chromium and WebKit do.
        /// </summary>
        private static double SuperscriptShiftOf(Font parentFont) => parentFont.Size / 3 + Length.PointsPerPx;

        /// <summary>The font's x-height in layout units, the measure <c>vertical-align: middle</c> uses.</summary>
        private static double XHeightOf(Font font) =>
            FontMetricMeasurement.Ratio(font, FontMetric.Ex) * font.Size;

        /// <summary>
        /// <c>line-height-step</c> (CSS Rhythmic Sizing 1 §3.1): rounds the line box's height up to a multiple of the block's step, the
        /// added space split equally above and below the content so the glyphs sit centred in the stepped line.
        /// </summary>
        /// <param name="blockBox">the block container whose <c>line-height-step</c> applies</param>
        /// <param name="extent">the line's extent before stepping</param>
        private static LineBoxExtent StepExtent(CssBox blockBox, LineBoxExtent extent)
        {
            var step = blockBox.DerivedStyle.ActualLineHeightStep;
            if (step <= 0) return extent;

            var height = extent.Height;
            // The epsilon keeps a height that is a multiple of the step, give or take float noise, from jumping a whole step.
            var extra = Math.Ceiling(height / step - 1e-9) * step - height;
            return extra <= 0 ? extent : new LineBoxExtent(extent.AboveBaseline + extra / 2, extent.BelowBaseline + extra / 2);
        }

        /// <summary>
        /// Makes <paramref name="baselineExtent"/> the baseline-aligned extent of the line
        /// <paramref name="coordinates"/> is on, and grows the flow's <c>MaxBottom</c> to hold the line.
        /// </summary>
        /// <param name="coordinates">the flow, on the line being grown</param>
        /// <param name="baselineExtent">the line's whole baseline-aligned extent, not an increment</param>
        private static void CommitLineExtent(CssLineBoxCoordinates coordinates, LineBoxExtent baselineExtent)
        {
            var line = coordinates.Line;
            line.BaselineAlignedExtent = baselineExtent;
            var extent = StepExtent(line.OwnerBox, IncludeEdgeAlignedHeights(baselineExtent, line));
            line.BaselineExtent = extent;

            // The line box's own top, stated while the cursor still names it. Every question about
            // which fragmentainer a line is in is asked of this, not of a word on it - the two part
            // company by the half-leading as soon as a word is placed on its baseline.
            line.FlowTop = line.FlowTop is { } known
                ? Math.Min(known, coordinates.CurrentY)
                : coordinates.CurrentY;

            if (coordinates.MaxBottom - coordinates.CurrentY < extent.Height)
                coordinates.MaxBottom += extent.Height - (coordinates.MaxBottom - coordinates.CurrentY);
        }

        /// <summary>
        /// Grows the line <paramref name="coordinates"/> is on, which already holds content, by the empty
        /// inlines in <paramref name="extent"/>, and takes a break at the line's start if that pushes a word
        /// on it across the fragmentainer. A line holding no content is left alone: CSS 2.1 §9.4.2 keeps it
        /// at zero height, empty inlines or not.
        /// </summary>
        /// <remarks>
        /// The break is the one <see cref="FlowBox"/> takes for a word that straddles, asked of the words
        /// already on the line as the grown line will sit them. They were each asked when they were placed,
        /// but against the line's smaller extent, and nothing else asks again: a taller word placed later is
        /// asked itself, and an empty inline has no word to ask.
        /// </remarks>
        /// <param name="blockBox">the block whose inline content is being flowed</param>
        /// <param name="coordinates">the flow, on the line to grow</param>
        /// <param name="extent">the empty inlines' extent</param>
        private static void GrowLineForEmptyInlines(CssBox blockBox, CssLineBoxCoordinates coordinates, LineBoxExtent extent)
        {
            if (IsAtLineStart(coordinates)) return;

            var line = coordinates.Line;
            var aboveBefore = line.BaselineExtent?.AboveBaseline;
            CommitLineExtent(coordinates, line.BaselineAlignedExtent is { } held ? held.Union(extent) : extent);

            if (blockBox.IsFixed || blockBox.HtmlContainer?.SuppressWordPageBreaks == true
                || coordinates.Fragmentainer is null)
            {
                return;
            }

            var above = line.BaselineExtent!.Value.AboveBaseline;
            var shift = above - (aboveBefore ?? 0);
            if (shift <= 0) return;

            var container = blockBox.HtmlContainer!;
            var lineTop = line.FlowTop!.Value;

            foreach (var word in line.Words)
            {
                if (word.IsLineBreak || GrownLineTopOf(word) is not { } grownTop) continue;

                var originalTop = word.Top;
                word.Top = grownTop;
                var straddles = word.WouldStraddleFragmentainer();
                var fitsNowhere = straddles && word.LineFitsNoFragmentainer(lineTop);
                var resumeSlot = straddles && !fitsNowhere ? word.ResumeSlotForBreakBefore() : 0;
                word.Top = originalTop;

                if (!straddles || fitsNowhere) continue;

                coordinates.Break = new InlineBreakToken(
                    blockBox, resumeSlot, [], coordinates.LineStartOrdinal, CompletedLineCount: 0,
                    FollowsForcedBreak: line.FollowsForcedBreak,
                    ConsecutiveHyphenatedLines: coordinates.ConsecutiveHyphenatedLines);
                return;
            }

            StepOverADeepLine(coordinates, container);

            // Where the grown line puts the word, or null for a word it does not move, asked where
            // ApplyVerticalAlignment will put it. One aligned to the line's top stays put, and one aligned to
            // its bottom or middle goes against the grown line box. Otherwise text moves down with the
            // baseline, and a replaced element, which still sits at the line's top where the flow placed it,
            // rests its bottom margin edge on the baseline.
            double? GrownLineTopOf(CssRect word)
            {
                var height = line.BaselineExtent!.Value.Height;
                var marginBottom = word.IsImage && !ReferenceEquals(word.OwnerBox, line.OwnerBox) ? word.OwnerBox.ActualMarginBottom : 0;

                return EffectiveVerticalAlignOf(word.OwnerBox, line, out _).Value switch
                {
                    { IsValue: false, Keyword: VerticalAlignment.Top } => null,
                    { IsValue: false, Keyword: VerticalAlignment.Bottom } => lineTop + height - marginBottom - word.Height,
                    { IsValue: false, Keyword: VerticalAlignment.Middle } => lineTop + (height - word.Height) / 2,
                    _ when word.IsImage => lineTop + above - marginBottom - word.Height,
                    _ => word.Top + shift
                };
            }
        }

        /// <summary>
        /// Whether the line of <paramref name="blockBox"/> being filled has something above it on its page. A picture or another unbreakable box as high as a page or higher begins one then: at the
        /// top of a page it has all the room there is, and overflows (css-break-3 section 4.4). Only blocks may be around it: a line in a cell, an item or a column begins at a height of its own.
        /// </summary>
        private static bool StandsBelowSomethingOnItsPage(CssBox blockBox, CssLineBoxCoordinates coordinates)
        {
            if (blockBox.HtmlContainer is not { HasRealPageGrid: true } container || coordinates is not { Line.FlowTop: { } lineTop } || container.CurrentFragmentainer is { HasOwnBand: true }) return false;
            if (coordinates.LineStartOrdinal > 0 && coordinates.LineStartOrdinal == coordinates.ResumeOrdinal) return false;

            var pageTop = container.BandStartingAt(lineTop).Top;

            // The margins, borders and padding the boxes that begin here open with are above the line on any page.
            var openings = 0d;
            for (var box = blockBox; box is { IsRoot: false }; box = box.ParentBox!)
            {
                if (!box.IsFloated && (box.IsOutOfFlow || box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.ListItem))) return false;
                if (box.Location.Y >= pageTop - HtmlContainerInt.PageBoundaryEpsilon) openings += Math.Max(0, box.ActualMarginTop) + box.ActualBorderTopWidth + box.ActualPaddingTop;

                // A float that goes to the next page begins it, whatever it is in.
                if (box.IsFloated) break;
            }

            return lineTop > pageTop + openings + HtmlContainerInt.PageBoundaryEpsilon;
        }

        /// <summary>
        /// Whether nothing stands after <paramref name="lineBreak"/> in the inline content of <paramref name="blockBox"/>. The line such a break opens holds nothing, and takes no room.
        /// </summary>
        private static bool EndsItsBlock(CssRect lineBreak, CssBox blockBox)
        {
            var box = lineBreak.OwnerBox;
            if (!ReferenceEquals(box.Words[^1], lineBreak)) return false;

            for (; !ReferenceEquals(box, blockBox) && box.ParentBox is { } parent; box = parent)
            {
                for (var i = parent.Boxes.Count - 1; !ReferenceEquals(parent.Boxes[i], box); i--)
                {
                    if (parent.Boxes[i] is { IsOutOfFlow: false } after && !after.IsSpaceOrEmpty) return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Takes a break before <paramref name="blockBox"/> where its first line is ended by <paramref name="lineBreak"/> before anything stood on it, and has no room in the page or
        /// column being filled. The break belongs to the line it opens, so no word asks for the blank one, which was left at the foot with the heading above it.
        /// </summary>
        private static bool BreakBeforeABlankFirstLine(CssBox blockBox, CssLineBoxCoordinates coordinates, CssRect lineBreak, int ordinal)
        {
            if (coordinates is not { Fragmentainer: not null, Line: { Words.Count: 0, FlowTop: { } lineTop } line } || blockBox.LineBoxes.Count != 1 || LineHoldsOnlyAnAtomicInline(line)
                || blockBox.IsFixed || blockBox.HtmlContainer is not { SuppressWordPageBreaks: false }
                || Fragmentation.CappedScrollContainer.IsPastCap(blockBox, lineTop)) return false;

            lineBreak.Top = lineTop + HalfLeadingOffsetOf(lineBreak, line);
            if (!lineBreak.WouldStraddleFragmentainer() || lineBreak.LineFitsNoFragmentainer(lineTop)) return false;

            coordinates.Break = new InlineBreakToken(blockBox, lineBreak.ResumeSlotForBreakBefore(), [], ordinal, CompletedLineCount: 0, FollowsForcedBreak: line.FollowsForcedBreak,
                ConsecutiveHyphenatedLines: coordinates.ConsecutiveHyphenatedLines);
            return true;
        }

        /// <summary>
        /// Steps the flow's fragmentainer cursor to where the line it is on ends, when an empty inline has made
        /// that line too deep for any fragmentainer, as <see cref="FlowBox"/> does for a word too tall for any
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/435">#435</see>).
        /// </summary>
        /// <remarks>
        /// Such a line overflows the fragmentainer it starts in rather than breaking (css-break-3 §2), so the
        /// content after it flows into a later band without a break recording the crossing. Asked of the line
        /// and not of a word on it: the words on a deep line need not straddle anything, since the text sits at
        /// the line's baseline, possibly wholly inside a later band. Unless the cursor follows, every later
        /// question this pass asks is answered about the band it opened, and the lines after the deep one
        /// were drawn in its fragmentainer.
        /// </remarks>
        /// <param name="coordinates">the flow, on the grown line</param>
        /// <param name="container">the container being laid out</param>
        private static void StepOverADeepLine(CssLineBoxCoordinates coordinates, HtmlContainerInt container)
        {
            var line = coordinates.Line;

            if (coordinates.Fragmentainer is not { } fragmentainer
                || line is not { FlowTop: { } top, BaselineExtent: { } extent }
                || !MonolithicContent.FitsNoFragmentainer(extent.Height, 0, 0, container))
            {
                return;
            }

            fragmentainer.StepOverTo(container.SlotEndingAt(top + extent.Height));
        }

        /// <summary>
        /// Gives the empty inlines held for the next word (<see cref="CssLineBoxCoordinates.PendingEmptyInlineExtent"/>)
        /// to the line an atomic inline (inline-block, inline-flex, inline-table, inline-grid) has just landed
        /// on instead. Such a box places no word, so without this the held inlines passed it and went to the
        /// next word's line, which is a later line when that word wraps.
        /// </summary>
        /// <param name="blockBox">the block whose inline content is being flowed</param>
        /// <param name="coordinates">the flow, just after the atomic inline was placed</param>
        /// <returns>true when growing the line took a break, so the flow has to stop</returns>
        private static bool FoldHeldEmptyInlinesIntoAtomicInlinesLine(CssBox blockBox, CssLineBoxCoordinates coordinates)
        {
            if (coordinates.PendingEmptyInlineExtent is not { } held) return false;

            HandHeldEmptyInlinesToTheLine(coordinates);
            GrowLineForEmptyInlines(blockBox, coordinates, held);

            return coordinates.Break is not null;
        }

        /// <summary>
        /// Records the held empty inlines on the line that has taken their extent
        /// (<see cref="CssLineBox.EmptyInlines"/>), and clears them from the flow.
        /// </summary>
        /// <param name="coordinates">the flow, on the line taking them</param>
        private static void HandHeldEmptyInlinesToTheLine(CssLineBoxCoordinates coordinates)
        {
            if (coordinates.PendingEmptyInlines is { } boxes)
                (coordinates.Line.EmptyInlines ??= []).AddRange(boxes);

            coordinates.PendingEmptyInlines = null;
            coordinates.PendingEmptyInlineExtent = null;
        }

        /// <summary>
        /// Whether <paramref name="box"/> holds in-flow content that places no word of its own: an
        /// inline-block, inline-flex, inline-table or inline-grid, at any depth through its plain inlines.
        /// Such an inline is on its line all the same, so it is not an empty inline.
        /// </summary>
        /// <param name="box">an inline that consumed no word ordinal</param>
        /// <returns>true when it holds atomic inline content</returns>
        private static bool HoldsAtomicInlineContent(CssBox box)
        {
            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsFloated) continue;
                if (child.IsAbsolutelyPositioned && !child.IsInline) continue;

                if (child.DerivedStyle.ActualDisplay != Keywords.Inline || HoldsAtomicInlineContent(child))
                    return true;
            }

            return false;
        }

        /// <summary><paramref name="extent"/>, made as tall as what <paramref name="line"/> holds at its top and bottom edges: grown away from the edge the box is aligned to.</summary>
        private static LineBoxExtent IncludeEdgeAlignedHeights(LineBoxExtent extent, CssLineBox line)
        {
            var topAlignedHeight = line.TopAlignedAtomicHeight;
            var bottomAlignedHeight = line.BottomAlignedAtomicHeight;

            foreach (var (inline, own) in line.EdgeAlignedText)
            {
                if (inline.VerticalAlign.Value.Keyword is VerticalAlignment.Top) topAlignedHeight = Math.Max(topAlignedHeight, own.Height);
                else bottomAlignedHeight = Math.Max(bottomAlignedHeight, own.Height);
            }

            if (topAlignedHeight > extent.Height)
                extent = extent with { BelowBaseline = extent.BelowBaseline + topAlignedHeight - extent.Height };

            if (bottomAlignedHeight > extent.Height)
                extent = extent with { AboveBaseline = extent.AboveBaseline + bottomAlignedHeight - extent.Height };

            return extent;
        }

        /// <summary>
        /// Recursively flows the content of the box using the inline model
        /// </summary>
        /// <param name="g">Device Info</param>
        /// <param name="blockBox">Blockbox that contains the text flow</param>
        /// <param name="box">Current box to flow its content</param>
        /// <param name="lineSpacing">Space to use between rows of text</param>
        /// <param name="lineStartX">x starting coordinate for when breaking lines of text</param>
        /// <param name="coordinates">Current coordinates being used</param>
        /// <param name="clonedResumeStart">
        /// The leading spacing owed to the fragment this pass opens, summed over the ancestors of the
        /// resume point that were suppressed on the way down because they had already opened in an
        /// earlier fragmentainer, and that clone their decorations
        /// (<see href="https://www.w3.org/TR/css-break-3/#break-decoration">css-break-3 §6.2</see>). It
        /// is spent once, where the flow actually resumes. Always zero on a pass that is not resuming.
        /// </param>
        private static async ValueTask FlowBox(Canvas g, CssBox blockBox, CssBox box, double lineSpacing, double lineStartX, CssLineBoxCoordinates coordinates, double clonedResumeStart = 0)
        {
            var startX = coordinates.CurrentX;
            var startY = coordinates.CurrentY;

            // How much of the block axis a line holding this box's text is obliged to occupy, per CSS 2.1
            // §10.8.1: the line box is tall enough for *every* inline box on it, plus the strut - an
            // imaginary inline box carrying the block's own font and line-height, present on every line box
            // that holds content. The inline boxes this box's words sit inside are exactly this box and its
            // inline ancestors up to blockBox (FlowBox only ever recurses through inline boxes), so the
            // whole chain is walked: reading only the two ends would make a `line-height` declared on an
            // intermediate <span> inert whenever that span held no direct text of its own.
            //
            // Grows the line the cursor is currently on to at least that height. Called at two points per
            // word, deliberately: once before the wrap decision, because the float-intersection queries
            // (DomUtils.GetLastLeft/RightIntersectingFloatBox) and the wrap itself read MaxBottom as the
            // bottom of the line being closed; and once after the word has actually been placed, because a
            // word that wrapped landed on a *new* line whose CurrentY the first call knew nothing about.
            // Without the second call a line whose only word arrived by wrapping contributes no height at
            // all - the common "paragraph's last line holds one word" shape, which came out one whole
            // line-height short.
            // A lambda written inline in the word loop captures the loop's own variable, so the compiler allocates its closure on every
            // iteration whether or not the branch that uses it runs; building it here allocates only when it is asked for.
            Action GrowLineAfter(CssRect w) => () => GrowLineToItsExtent(w);

            void GrowLineToItsExtent(CssRect word)
            {
                var line = coordinates.Line;
                var baselineExtent = LineBoxContributionOf(word, blockBox, g.PixelsPerPoint, reserveDoubleOverlineReach: true, line: line);

                // An outside marker is not in this flow (IsOutsideMarker), but it does sit on this
                // line's baseline, so the line has to be tall enough to hold it - otherwise a marker
                // in a font larger than its item's text overlaps whatever precedes the item.
                //
                // Its ASCENT side only: the marker hangs outside the principal box, so its descender has
                // nothing under it to push down, and browsers do not let it. Measured in Chrome on
                // `<li>Item` at 8.5pt with `::marker { font-size: 20pt }`: the line's own extent above the
                // baseline goes from 10px to 24px - the marker's whole ascent - while below it stays at
                // the item's own 2px, rather than growing to the marker's ~5.7px descent. css-lists-3
                // §3.5 leaves this interaction expressly undefined, so browsers are the reference.
                if (blockBox.LineBoxes.Count > 0 && ReferenceEquals(line, blockBox.LineBoxes[0])
                    && coordinates.OutsideMarkerExtent is { } markerExtent)
                {
                    baselineExtent = baselineExtent with
                    {
                        AboveBaseline = Math.Max(baselineExtent.AboveBaseline, markerExtent.AboveBaseline)
                    };
                }

                // Empty inlines passed since the last word go wherever this one lands (PlaceEmptyInline).
                if (coordinates.PendingEmptyInlineExtent is { } emptyInlines)
                    baselineExtent = baselineExtent.Union(emptyInlines);

                baselineExtent = line.BaselineAlignedExtent is { } held
                    ? held.Union(baselineExtent)
                    : baselineExtent;

                if (word.IsImage)
                {
                    // A replaced inline's line-height does not size its line box; its complete margin
                    // box does (CSS 2.1 §10.8.1). A baseline-aligned one reaches wholly above its
                    // bottom-margin-edge baseline. `top`/`bottom` are different: their baseline is not
                    // used for alignment, so first pretending that the whole image sits above it and
                    // only later aligning its edge grows the line by the strut's opposite-side extent.
                    // Acid2 exposes that exact double count: an 18pt bottom-aligned object plus the
                    // strut's 6.175pt descent became a 24.175pt line and shifted the object down.
                    //
                    // Grow the already-accumulated line on the side opposite the aligned edge instead.
                    // This also composes with earlier, taller baseline content: the margin box only asks
                    // that the final total height can contain it, not that it owns either baseline side.
                    // A picture that is laid out for itself (a float) is the box its one line is in, and its margins are outside of that box.
                    var isTheBoxOfItsLine = ReferenceEquals(word.OwnerBox, blockBox);
                    var atomicMarginTop = isTheBoxOfItsLine ? 0 : word.OwnerBox.ActualMarginTop;
                    var atomicHeight = atomicMarginTop + word.Height + (isTheBoxOfItsLine ? 0 : word.OwnerBox.ActualMarginBottom);
                    var align = EffectiveVerticalAlignOf(word.OwnerBox, line, out _).Value.Keyword;
                    switch (align)
                    {
                        case VerticalAlignment.Top:
                            line.TopAlignedAtomicHeight = Math.Max(line.TopAlignedAtomicHeight, atomicHeight);
                            break;
                        case VerticalAlignment.Bottom:
                            line.BottomAlignedAtomicHeight = Math.Max(line.BottomAlignedAtomicHeight, atomicHeight);
                            break;
                        case VerticalAlignment.Middle:
                            // The margin box's midpoint is on the parent's baseline plus half its x-height (CSS 2.1 §10.8.1), which is how
                            // ApplyVerticalAlignment places it: the line has to be sized for it where it ends up. Sized as if it sat on the baseline, an image
                            // (Tailwind's preflight gives every one `vertical-align: middle`) was moved down by half its height after the line was closed and
                            // spilled over what followed, e.g. a 56px logo in a line sized for 72px.
                            var half = atomicHeight / 2;
                            var xHalf = XHeightOf((word.OwnerBox.ParentBox ?? word.OwnerBox).ActualFont) / 2;
                            baselineExtent = baselineExtent.Union(RaisedBy(
                                new LineBoxExtent(half + xHalf, half - xHalf), CumulativeRaiseOf(word.OwnerBox, blockBox)));
                            break;
                        case VerticalAlignment.TextTop or VerticalAlignment.TextBottom:
                            // Against the parent's font box, as RegisterAtomicInline sizes a line for an atomic box and VerticalAlignDeltaOf places it.
                            var parentFont = (word.OwnerBox.ParentBox ?? word.OwnerBox).ActualFont;
                            var aboveTheBaseline = align is VerticalAlignment.TextTop ? parentFont.Ascent : atomicHeight - (parentFont.Height - parentFont.Ascent);
                            baselineExtent = baselineExtent.Union(RaisedBy(
                                new LineBoxExtent(aboveTheBaseline, atomicHeight - aboveTheBaseline), CumulativeRaiseOf(word.OwnerBox, blockBox)));
                            break;
                        default:
                            // A text entry or drop-down sits on its line of text: its margin box reaches above the baseline by the margin, the border,
                            // the padding and the centering above the text, and below it by the rest (AtomicInlineBaselineOf).
                            var aboveBaseline = !isTheBoxOfItsLine && SitsOnItsTextLine(word.OwnerBox, line.OwnerBox) is { } textControl
                                ? word.OwnerBox.ActualMarginTop + textControl.TextLineBaselineOffset(word.Height)
                                : atomicHeight;
                            var ofThePicture = RaisedBy(new LineBoxExtent(aboveBaseline, atomicHeight - aboveBaseline), CumulativeRaiseOf(word.OwnerBox, blockBox));
                            if (EdgeAlignedInlineAround(word.OwnerBox, blockBox) is { } around) line.HoldEdgeAlignedText(around, ofThePicture);
                            else baselineExtent = baselineExtent.Union(ofThePicture);
                            break;
                    }
                }

                CommitLineExtent(coordinates, baselineExtent);
            }

            // An inline box that placed no word still sits on a line, with its own strut: CSS 2.1 §9.4.2
            // generates it for an empty inline element, and §10.8.1 sizes the line from every inline box
            // on it. Nothing else would count it, since a line grows per word (GrowLineToItsExtent). Its
            // inline ancestors are counted too: one whose first word is still to come, on a later line,
            // has begun on this one all the same. Its vertical-align does not move what it contributes to the line, as for any raised content in this engine.
            //
            // Which line it is on depends on the break opportunity nearest it. With none since the line's
            // last word it goes with that word, onto the current line. After a space, or at the start of a
            // line, it comes after the opportunity and goes with the next word, which may wrap, so it is
            // held for that word (GrowLineToItsExtent).
            void PlaceEmptyInline(CssBox emptyInline)
            {
                // The pass that broke here gave it to the line before the break, and kept that line.
                if (coordinates.EmptyInlinesBeforeResume?.Contains(emptyInline) == true) return;

                // An empty inline with no border or padding makes no line taller in quirks mode (Quirks Mode Standard 3.3).
                if (IsQuirkyEmptyInline(emptyInline)) return;

                // On the first line of a block with a ::first-line rule an inline has the font it inherits from that rule.
                var onFirstLine = blockBox.ResolvedFirstLineStyle is not null && ReferenceEquals(coordinates.Line, blockBox.LineBoxes.FirstOrDefault());
                CssBox StyleOn(CssBox inline) => onFirstLine ? inline.FirstLineInlineStyle ?? inline : inline;

                // Raised or lowered by its own vertical-align and every enclosing inline's, like a box with words.
                var raise = CumulativeRaiseOf(emptyInline, blockBox);
                var extent = RaisedBy(HalfLeadingExtentWithDecoration(StyleOn(emptyInline), g.PixelsPerPoint), raise);
                raise -= OwnRaiseOf(emptyInline);

                for (var inline = emptyInline.ParentBox;
                     inline is not null && !ReferenceEquals(inline, blockBox);
                     inline = inline.ParentBox)
                {
                    if (!IsQuirkyEmptyInline(inline))
                        extent = extent.Union(RaisedBy(HalfLeadingExtentWithDecoration(StyleOn(inline), g.PixelsPerPoint), raise));
                    raise -= OwnRaiseOf(inline);
                }

                if (coordinates.PendingWordSeparator || IsAtLineStart(coordinates))
                {
                    coordinates.PendingEmptyInlineExtent = coordinates.PendingEmptyInlineExtent is { } held
                        ? held.Union(extent)
                        : extent;
                    (coordinates.PendingEmptyInlines ??= []).Add(emptyInline);
                    return;
                }

                var line = coordinates.Line;
                GrowLineForEmptyInlines(blockBox, coordinates, extent);

                if (coordinates.Break is null) (line.EmptyInlines ??= []).Add(emptyInline);
            }

            // text-indent's line-start side is physical-right under RTL (CSS Text 3 §3) - reserved here by
            // narrowing the wrap boundary for the currently-active line's own indent, rather than by an
            // added CurrentX offset (which is what LTR uses; see CreateLineBoxes'/this function's own
            // `coordinates.CurrentX += GetLineTextIndent(...)` sites, both skipped for RTL). Recomputed
            // per line rather than cached, since which line is "current" changes as this walk wraps.
            var isRtl = blockBox.Direction.Value == DirectionMode.Rtl;

            // Since #321 a pass fills one fragmentainer, so a resumed pass re-enters this box from the
            // top even when its content began pages ago - the words it already placed are skipped by
            // ordinal below. Read before any of them are visited, this names the ordinal of the box's
            // own first word, so it says whether this pass is the one opening the box.
            var startOrdinal = coordinates.WordOrdinal;
            var opensHere = PrepareFlowBoxEntry(box, blockBox, coordinates, startOrdinal);

            var boxes = box.Boxes;

            if (boxes.Count is 0 && box.Words.Count > 0)
            {
                boxes = [box];
            }

            foreach (var b in boxes)
            {
                // An "outside" ::marker (the CSS default) must not affect the layout of the rest of
                // the list item it belongs to (CSS2.1 12.5.1 / CSS Lists Level 3) - it's positioned
                // and sized entirely on its own (see CssBoxMarker.PerformLayoutImp), not as part of
                // this inline flow. An "inside" marker has no such exclusion - it's simply the first
                // ordinary inline child, flowed exactly like any other word/box below.
                if (CssBox.IsOutsideMarker(b)) continue;

                // A `display: none` child generates no box (CSS Display 3 §2.5): nothing of it - not its
                // words, and not its margin, border or padding - takes part in the line. DomUtils.
                // ContainsInlinesOnly lets such a child sit among the inline content of a box that is
                // still flowed as one inline formatting context (`<style>…</style>text`, `a<script/>b`),
                // so it reaches this loop and must be stepped over here. The box itself is exempt: the
                // self-iteration convention above hands FlowBox a box that is its own only child.
                if (b.DerivedStyle.ActualDisplay == Keywords.None && !ReferenceEquals(b, box)) continue;

                // The same question as `opensHere` above, asked of this child: has the walk reached the
                // resume point yet, or is it still fast-forwarding through content an earlier
                // fragmentainer placed?
                var childStartOrdinal = coordinates.WordOrdinal;
                var childOpensHere = childStartOrdinal >= coordinates.ResumeOrdinal;

                // An absolutely positioned box is out of flow (CSS 2.1 §9.6): nothing of it sits on a line,
                // so it is set aside here and laid out by CreateLineBoxes once the lines are final. It is
                // not flowed further, which would have placed its content inline, nor is any ::first-line
                // style or line spacing applied to it. A box already placed on an earlier fragmentainer
                // (!childOpensHere) keeps that placement. An inline-level one - a replaced element the
                // cascade does not blockify - is still flowed as the word it always was.
                if (b.IsAbsolutelyPositioned && !b.IsInline && !ReferenceEquals(b, box))
                {
                    if (childOpensHere && b.DerivedStyle.ActualDisplay != Keywords.None)
                    {
                        SetAsideAtTheCursor(coordinates, b, childStartOrdinal);
                    }

                    continue;
                }

                // CSS2.1 §8.1 box model: an atomic inline-level box's (display:inline-block) content sits
                // inside its padding box, border-top+padding-top below its own top edge. Applied here,
                // before any of b's content is placed, rather than shifting already-placed words
                // afterward (issue #333) - so the ordinary per-word WouldStraddleFragmentainer check
                // below sees the real final position from the start, for every line b's own content may
                // wrap onto, not just the first (CreateLineBoxes can only discard one in-progress line,
                // so a straddle discovered only on a later internal line would have no way to discard the
                // earlier ones). Guarded with !ReferenceEquals(b, box) for the self-iteration case
                // (boxes = [box], b == box) even though the two conditions that would have to coincide
                // for it to fire never do: self-iteration requires box.Words.Count > 0, but reaching this
                // loop as a nested FlowBox call at all requires the PARENT's own per-child dispatch to
                // have found b.Words.Count == 0 (a box holding words directly takes the loop's other,
                // non-recursive branch instead) - the same b can't satisfy both. Kept explicit rather than
                // assumed, since a display:inline-block box acquiring direct words in the future would
                // silently double the shift here rather than fail loudly. Only on the pass that opens b's
                // own content (childOpensHere): a continuation must not re-push a box's later lines down
                // by a padding it already paid on an earlier fragmentainer - unless it re-opens with its
                // own top border/padding on every fragment by declaration (box-decoration-break: clone,
                // css-break-3 §6.2), in which case a pass continuing b's own straddling content applies
                // it again too (#343). A pass that walks through a b already fully finished earlier takes
                // this same branch but places nothing new (every word ordinal is skipped below), so
                // coordinates.Line never changes and the "undo" after this dispatch cancels the shift
                // with no effect - safe to pre-shift unconditionally for clone rather than having to tell
                // "still straddling" apart from "already done" up front.
                // Excludes an inline-block routed to FlowAtomicBlockContentChild below (see
                // LaysOutAsAnAtomicBox): that path positions and sizes the box (border/padding included)
                // as one atomic unit via its own box-model machinery - applying this pre-shift too would
                // double the top inset for it.
                var laysOutAsAtomicBox = await LaysOutAsAnAtomicBox(g, b, box, coordinates.CurrentY);
                b.IsLaidOutByItself = laysOutAsAtomicBox;
                // Nor does a replaced box (a form control): its border and padding are folded into its one phantom word's height, and its margin is added where
                // AtomicInlineBaselineOf aligns it, so insetting its line again counted all three twice and grew the line past the box.
                var appliesAtomicInset = b.DerivedStyle.ActualDisplay is Keywords.InlineBlock && !ReferenceEquals(b, box)
                    && !laysOutAsAtomicBox && !b.IsImage;
                var clonesAtomicDecorations = appliesAtomicInset && b.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone;
                // The margin box is what an atomic inline occupies on its line (CSS 2.1 §10.8.1): its vertical margins push the content down inside the
                // line and make the line taller, exactly as its border and padding do. A negative margin is left out (it would pull the box above the line,
                // which the line extent here does not model).
                var atomicTopInset = appliesAtomicInset ? b.ActualBorderTopWidth + b.ActualPaddingTop + Math.Max(0, b.ActualMarginTop) : 0;
                var atomicBottomInset = appliesAtomicInset ? b.ActualBorderBottomWidth + b.ActualPaddingBottom + Math.Max(0, b.ActualMarginBottom) : 0;
                var preShiftedForAtomicInset = atomicTopInset > 0 && (childOpensHere || clonesAtomicDecorations);
                var lineBeforeChild = coordinates.Line;

                if (preShiftedForAtomicInset)
                {
                    coordinates.CurrentY += atomicTopInset;
                }

                // A display:block replaced element's (img/svg) synthetic wrapper (IsReplacedBlockWrapper)
                // makes b its own inline "word" - when b has no declared width, ResolveAutoHorizontalMargin's
                // fallback reads b.FirstWord.Width (see its own remarks), but that word is only populated by
                // the ordinary `await b.MeasureWordsSize(g)` call further down this same loop iteration - too
                // late for the ActualMarginLeft/Right read leftSpacing performs right below (issue #1178).
                // Measure it here instead. Scoped to the undeclared-width case specifically (rather than
                // every IsReplacedBlockWrapper child) because a declared width never reaches FirstWord.Width
                // in ResolveAutoHorizontalMargin at all - pre-measuring for that case would just rerun
                // MeasureWordsSize's cheap-but-not-free size computation twice for no benefit. MeasureWordsSize
                // is safe to call twice per iteration (its image-load/SVG-prefetch guard is `_wordsSizeMeasured`,
                // but the actual size computation below that guard always reruns), so the ordinary call later
                // in this same iteration is left in place unchanged.
                if (b.ParentBox is { IsReplacedBlockWrapper: true } && !CssValueParser.IsValidLength(b.Width))
                {
                    await b.MeasureWordsSize(g);
                }

                // A float (like an absolute/fixed-positioned child, already excluded here) never sits ON
                // the line - FlowFloatChild/FloatBox derive its real position from blockBox.ClientLeft/
                // ActualMarginLeft, never from coordinates.CurrentX - so its own margin/border/padding
                // must not be added to the cursor at all. Left in (as it was before #1038, when a float
                // could not yet be reached mid-line), the float's own leftSpacing gets added to CurrentX
                // at line ~3895 below and, whenever no preceding float on the line overrides it again at
                // the lastLeftIntersectingFloatBox check further down, survives into the NEXT sibling's
                // iteration unchanged (this branch continues without ever resetting CurrentX itself) - a
                // float with a non-zero margin-left/border-left-width/padding-left that is first on its
                // line then leaves the cursor short of (or past) its own true right edge instead of
                // untouched, which can make GetIntersectingInlineFloat's point-collision test wrongly
                // conclude the float has already been passed, dropping the space the next sibling should
                // reserve for it (CSS 2.1 §9.5.1 rule 6).
                //
                // Nor is a block that holds its words itself, generated content with `display: block` or a picture that is a flex item: its line begins at its
                // own content edge.
                var excludedFromLineSpacing = b.Position.Value is PositionMode.Absolute or PositionMode.Fixed || b.IsFloated
                                              || (ReferenceEquals(b, box) && (b.IsGeneratedBlockOfText || b.IsLaidOutAsItsOwnWord));
                if (b.IsRubyColumn) await LetRubyOverhang(g, b, vertical: false);
                // A block-level picture with floats beside it has its place already, margins included.
                var besideFloats = box.IsReplacedBlockWrapper && childOpensHere ? box.PictureLeftBesideFloats : null;
                var leftSpacing = excludedFromLineSpacing ? 0 : (besideFloats is null ? b.ActualMarginLeft : 0) + b.ActualBorderLeftWidth + b.ActualPaddingLeft;
                var rightSpacing = excludedFromLineSpacing ? 0 : (besideFloats is null ? b.ActualMarginRight : 0) + b.ActualBorderRightWidth + b.ActualPaddingRight;

                // Room for the border and padding a `box-decoration-break: clone` ancestor re-inserts at each
                // line break (css-break-3 §6.2), which the wrap decision has to leave for the fragment it
                // closes and the flow has to skip past on the fragment it opens. b's own trailing spacing is
                // already reserved on every line by `rightSpacing` below, so only its ancestors are counted
                // here; its own leading spacing is handled at the wrap itself.
                var clonesDecorations = b.HtmlContainer is { HasCloneDecorations: true };
                var clonedTrailing = clonesDecorations ? DomUtils.ClonedInlineEnd(b.ParentBox, blockBox) : 0;

                // A resumed flow is continuing this block, so the per-line rectangles bubbled into
                // inline boxes by the fragmentainers already filled must survive - resetting them here
                // would blank out their backgrounds, borders and text decoration on those pages.
                if (coordinates.ResumeOrdinal == 0)
                {
                    b.RectanglesReset();

                    // The flow never places a plain inline box itself, only its rectangles and words, so its Location is nothing the flow
                    // writes: it holds whatever an ancestor's translation (cell alignment, a flex or grid item's move, a repeated header)
                    // added to it on an earlier pass, and the next pass adds to that again. Starting it from the origin, where the flow
                    // starts its rectangles, keeps a repeated layout from accumulating the translation (#1440).
                    if (b.IsInline && !DomUtils.IsAtomicInline(b) && !excludedFromLineSpacing)
                        b.ResetInlineTranslation();
                }
                await b.MeasureWordsSize(g);

                // Still on blockBox's first formatted line and a ::first-line rule applies to it -
                // measure b's words using the first-line font/spacing instead of its own. If b's
                // content turns out to straddle the line-1/2 boundary, the wrap-handling block below
                // corrects the words that actually end up on line 2+ back to b's own normal style.
                // A float and an atomic inline are not of the line: what they hold has lines of its own (css-pseudo-4 section 2.1), a floated ::first-letter included.
                if (blockBox.ResolvedFirstLineStyle != null && coordinates.Line == blockBox.LineBoxes[0]
                    && (ReferenceEquals(b, box) || !(b.IsFloated || DomUtils.IsAtomicInline(b))))
                {
                    b.ApplyFirstLineStyleOverride(g, b.FirstLineInlineStyle ?? blockBox.ResolvedFirstLineStyle);
                }
                else if (childOpensHere && b.Words.Count > 0 && b.Words[0].FirstLineStyle is not null)
                {
                    // On the first line of a layout before this one, in a wider block, and not on it now.
                    b.RemeasureWordsTail(g, 0);
                }

                // A box whose content began in an earlier fragmentainer is not re-opened here: under
                // `slice` a continuation carries no leading margin, border or padding at all (§6.2), so
                // re-adding it both indents this page's text and, with FirstHostingLineBox guarded
                // above, would leave the rectangle disagreeing with the words inside it. Under `clone`
                // the box genuinely does re-open - that spacing is carried down and applied once, at
                // the point the flow resumes, rather than at every box the walk passes through.
                var childClonedResumeStart = clonedResumeStart;

                if (childOpensHere)
                {
                    coordinates.CurrentX += leftSpacing;
                }
                else if (b.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone)
                {
                    childClonedResumeStart += leftSpacing;
                }

                // What the guard above actually put on the cursor. The float branches below re-establish
                // the line start from scratch rather than adjusting it, so they have to re-apply the same
                // amount - re-applying the raw `leftSpacing` would put back exactly what `slice` suppresses.
                var appliedLeftSpacing = childOpensHere || b.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone ? leftSpacing : 0;

                if (besideFloats is { } place) coordinates.CurrentX = box.ContainingBlock.ClientLeft + place + leftSpacing;
                else StepBesideLeftFloat(g, blockBox, box, coordinates, appliedLeftSpacing, IsAtLineStart(coordinates), isRtl);

                // Where b's own content box starts on this line, after every branch above that can
                // establish it - which is what an atomic inline-level box's declared width has to be
                // measured from, since it occupies that width rather than the width its words happened
                // to measure. Resolved before b's content is placed so that FlowBox's own exit
                // bookkeeping for b (FinalizeFlowBoxExit) can reserve the rest of it and paint the
                // border box at it.
                var childContentStartX = coordinates.CurrentX;
                var childDeclaredContentWidth = ResolveAtomicInlineDeclaredWidth(b, box, coordinates.CurrentY);

                // An inline-block is one unbreakable unit on its line (CSS 2.1 section 9.4.2), and its width is known before its
                // content is flowed: when its margin box does not fit what is left of the line, the line is closed and the box starts the next one. The
                // block-content path below preflights the same way; this is the path whose content fits one line inside the box. Left to its words, the box
                // would be cut between two of them, and the line its first word opens would not have the space the box takes above its text.
                if ((childDeclaredContentWidth is not null || appliesAtomicInset && box.WhiteSpacePermitsWrapping)
                    && childOpensHere && !laysOutAsAtomicBox && !excludedFromLineSpacing && !b.IsFloated)
                {
                    var preflightWidth = childDeclaredContentWidth is { } preflightContentWidth
                        ? preflightContentWidth + b.ActualPaddingLeft + b.ActualBorderLeftWidth + b.ActualPaddingRight + b.ActualBorderRightWidth
                        : await ResolveAtomicInlineBlockWidth(g, b, coordinates.CurrentY);
                    var preflight = await FitAtomicInlineOnLine(g, blockBox, box, b, preflightWidth, coordinates, lineSpacing, lineStartX,
                        leftSpacing, clonedTrailing, clonesDecorations, isRtl);

                    if (preflight == AtomicInlineLineFit.ClampedStop) return;

                    if (preflight == AtomicInlineLineFit.Wrapped)
                    {
                        childContentStartX = coordinates.CurrentX;
                        lineBeforeChild = coordinates.Line;

                        // The line the box opened was given the top inset again, as the box's content now starts on it.
                        if (preShiftedForAtomicInset) coordinates.CurrentY += atomicTopInset;
                    }
                }

                // !ReferenceEquals(b, box): a floated box with no children of its own but real words
                // (a replaced element - <img align="left">'s presentational float is the reachable case,
                // via DomParser.CorrectReplacedElementBoxes' IsReplacedBlockWrapper) hits FlowBox's own
                // self-iteration convention (`boxes = [box]` a few lines up, when box.Boxes is empty but
                // box.Words is not) - so this loop's b IS box on that call. By the time this specific
                // FlowBox call runs at all, b has already been positioned as a float by whichever CALLER
                // reached it (FlowFloatChild itself, laying out b's own content via
                // LayoutContentAtItsAssignedPosition - see that method's own remarks) - this inner call's
                // job is only to flow b's own word to satisfy PlacesItselfAsBlockBox's ContainsInlinesOnly
                // dispatch (vacuously true for a box with no children), not to place b all over again.
                // Without this guard, FlowFloatChild → LayoutContentAtItsAssignedPosition →
                // (ContainsInlinesOnly, vacuous) → CreateLineBoxes → FlowBox → self-iteration → this
                // branch → FlowFloatChild again, forever - a real stack overflow for exactly this shape.
                if (b.IsFloated && !ReferenceEquals(b, box))
                {
                    // A float contributes no word ordinals of its own (CSS 2.1 §9.5: it is taken out of
                    // the normal flow), so childOpensHere - computed from childStartOrdinal, the ordinal
                    // this loop had already reached before visiting b - is exactly "has this box been
                    // structurally reached before the point an earlier fragmentainer pass stopped at",
                    // the same question InlineTable/InlineGrid/an atomic inline-block ask of themselves
                    // below. A float this pass has already placed (on an earlier fragmentainer) still has
                    // to re-enter CssLineBoxCoordinates.InlineFloats here, though, since that list starts
                    // empty on every fresh pass - its real, already-committed geometry from the earlier
                    // pass is what lets a later line on THIS pass keep narrowing around it correctly.
                    // A float after the last word of the line the previous pass kept has the ordinal of the next word, and was placed
                    // there: it is not the resumed line's.
                    if (!childOpensHere
                        || (childStartOrdinal == coordinates.ResumeOrdinal && coordinates.FloatsAlreadyPlacedAtTheResumePoint?.Contains(b) == true))
                    {
                        (coordinates.InlineFloats ??= []).Add(b);
                    }
                    else
                    {
                        await FlowFloatChild(g, blockBox, b, coordinates, lineSpacing, lineStartX, isRtl);
                        (coordinates.FloatsPlacedOnThisLine ??= []).Add(b);
                    }

                    // A float never sits on the line - it contributes no content width to the cursor at
                    // all (subsequent content narrows around it via LeftFloatAt/RightFloatAt instead) - so
                    // every one of the shared per-child steps below this dispatch chain (the atomic-inset
                    // undo, the declared-width reservation, and above all the trailing-spacing add, which
                    // would otherwise nudge the cursor by this box's own margin/border/padding with no
                    // corresponding advance to nudge it from) is meaningless for it and skipped entirely.
                    continue;
                }

                if (b.Words.Count > 0 && !(laysOutAsAtomicBox && b.IsGeneratedBlockOfText))
                {
                    var wrapNoWrapBox = false;

                    // This only makes sense as a *local* exception - moving b's whole run to a fresh line
                    // when it doesn't fit is the correct behaviour for a `nowrap` span nested in otherwise-
                    // wrapping content (b.WhiteSpace.Value == NoWrap while blockBox's own white-space still
                    // permits line breaks elsewhere), but when blockBox itself is `nowrap`/`pre`, no line
                    // break is possible anywhere in its content - not before b, not within it - so creating
                    // one here just to relocate b is never correct: it produces a second line box despite
                    // white-space:nowrap forbidding wrapping altogether (issue #841).
                    var blockBoxPermitsWrap = blockBox.WhiteSpacePermitsWrapping;

                    // A word that cannot wrap (white-space: nowrap or pre on its inline box) still has to be placed where it fits: a line box
                    // too narrow beside the floats for its content moves down below them whatever the white-space value (CSS 2.1 §9.5). Not inside a
                    // column, where moving the line below the float puts it past the column's band and the deferral that follows draws the line
                    // before it twice (see the accepted gap on nowrap lines).
                    var shiftsWordsThatCannotWrap = blockBox.HtmlContainer is not { CurrentFragmentainer: { HasOwnBand: true } };

                    // The run is the outermost nowrap inline box b sits in: a nowrap span whose text is split around an inner span is one run, and
                    // the decision to move it is made where it starts, for all of it, not again for each piece of it.
                    var noWrapRunRoot = NoWrapRunRoot(b, blockBox);
                    var continuesNoWrapRun = coordinates.Line.Words.Count > 0 && IsWithin(coordinates.Line.Words[^1].OwnerBox, noWrapRunRoot);

                    if (blockBoxPermitsWrap && b.IsNoWrapRun && coordinates.CurrentX > lineStartX && !continuesNoWrapRun)
                    {
                        var noWrapLimitRight = isRtl
                            ? coordinates.Line.ContentRight - GetLineTextIndent(blockBox, coordinates.Line.Equals(blockBox.LineBoxes[0]), coordinates.Line.FollowsForcedBreak)
                            : coordinates.Line.ContentRight;

                        var boxRight = coordinates.CurrentX + WidthOfWordsWithin(noWrapRunRoot, b);
                        if (LastWordOf(noWrapRunRoot) is { } lastOfRun)
                            boxRight += await WidthGluedAfterBox(g, blockBox, noWrapRunRoot, lastOfRun, coordinates, noWrapLimitRight - boxRight);

                        if (boxRight > noWrapLimitRight + LineFitTolerance)
                            wrapNoWrapBox = true;
                    }

                    // The space belongs before b's first word. If that word was placed in an earlier
                    // fragmentainer, so was the space.
                    var childHasLeadingWhitespace = childOpensHere && DomUtils.IsBoxHasWhitespace(b);

                    // Same css-text-3 phase II removal as this function's own whitespace-only-box tail
                    // performs, for the other shape the same collapsed space takes -
                    // `<br><span> b</span>`, where the space is inside b rather than in a box of its own.
                    // The flag itself is left alone: it also tells HasOrdinaryWrapOpportunityBefore below
                    // that a wrap opportunity exists before b's first word, which the space offers
                    // whether or not it is rendered.
                    if (childHasLeadingWhitespace && !HoldsNoContentYet(coordinates))
                    {
                        coordinates.CurrentX += box.ActualWordSpacing;
                        coordinates.PendingWordSeparator = true;
                        coordinates.PendingWordSeparatorStyle = box;
                    }

                    for (var wordIndex = 0; wordIndex < b.Words.Count; wordIndex++)
                    {
                        var word = b.Words[wordIndex];

                        // The walk order is fixed, so this ordinal names a position in it. Words below
                        // the resume point were placed in an earlier fragmentainer: their geometry and
                        // their line boxes already exist and this pass must not touch them.
                        var wordOrdinal = coordinates.WordOrdinal++;
                        if (wordOrdinal < coordinates.ResumeOrdinal) continue;

                        // The line the cursor is on before this word is placed - see GrowLineToItsExtent.
                        // Applied per word rather than when a line is created: §9.4.2 makes a line box
                        // holding no content zero-height, so an empty block must not gain a strut's worth
                        // of height out of nothing.
                        var maxBottomBeforeIncomingWord = coordinates.MaxBottom;
                        var lineExtentBeforeIncomingWord = coordinates.Line.BaselineExtent;
                        var baselineAlignedExtentBeforeIncomingWord = coordinates.Line.BaselineAlignedExtent;
                        var topAlignedAtomicHeightBeforeIncomingWord = coordinates.Line.TopAlignedAtomicHeight;
                        var bottomAlignedAtomicHeightBeforeIncomingWord = coordinates.Line.BottomAlignedAtomicHeight;
                        var edgeAlignedTextBeforeIncomingWord = coordinates.Line.EdgeAlignedText;
                        GrowLineToItsExtent(word);

                        // See shiftsWordsThatCannotWrap.
                        if (blockBoxPermitsWrap && !word.IsLineBreak
                            && (b.WhiteSpacePermitsWrapping || shiftsWordsThatCannotWrap)
                            && besideFloats is null
                            && IsAtLineStart(coordinates))
                        {
                            ShiftEmptyLineBelowCrowdingFloats(blockBox, box, coordinates, WidthThatCannotBeBrokenFrom(g, b, wordIndex, word), word.Height,
                                rightSpacing, clonedTrailing, isRtl, GrowLineAfter(word));

                            // The run was to move to a new line because the cursor had been pushed past a float; the line is empty, so a new one
                            // could not help, and the shift has already put it where the run fits.
                            if (wrapNoWrapBox && IsAtLineStart(coordinates)) wrapNoWrapBox = false;
                        }

                        var actualLimitRight = coordinates.Line.ContentRight - coordinates.BalanceInset;
                        var lastRightIntersectingFloatBox = RightFloatAt(coordinates, box);

                        if (lastRightIntersectingFloatBox is not null)
                        {
                            var floatEdge = FloatRightEdge(g, lastRightIntersectingFloatBox, coordinates, box);
                            actualLimitRight = floatEdge - rightSpacing;
                            coordinates.Line.FloatLimitRight = Math.Min(coordinates.Line.FloatLimitRight ?? floatEdge, floatEdge);
                        }

                        // RTL reserves text-indent's line-start space on this (wrap-boundary) side instead
                        // of an added CurrentX offset - see this function's own `isRtl` comment.
                        if (isRtl)
                        {
                            actualLimitRight -= GetLineTextIndent(blockBox,
                                coordinates.Line.Equals(blockBox.LineBoxes[0]), coordinates.Line.FollowsForcedBreak);
                        }

                        // The inline boxes that end with this word end on its line, so their edges have to fit there too.
                        var closingEdges = wordIndex == b.Words.Count - 1 && !word.IsLineBreak ? InlineEndsAfter(b, blockBox) : 0d;
                        var overflows = (b.WhiteSpacePermitsWrapping || LastContentWordOf(coordinates.Line, out _) is { OwnerBox.IsTheTextOfAWordBreak: true })
                                         && coordinates.CurrentX + word.Width - TrailingLetterSpacing(word) + rightSpacing + clonedTrailing + closingEdges > actualLimitRight + LineFitTolerance
                                         && (!b.PreservedSpacesHang || !word.IsSpaces);

                        // hanging-punctuation: allow-end / force-end (CSS Text 3 §8.1): a stop or comma that
                        // ends the word is not measured when it is the last thing on its line, so a word that
                        // overflows only by that character still fits and hangs outside the end edge. A word
                        // that fits whole is left alone here (force-end hangs it at line close, see
                        // ApplyEndHang), so nothing else on the line moves.
                        word.HungEndWidth = 0d;
                        if (overflows && !isRtl && !word.IsSpaces && !word.IsLineBreak
                            && MeasureEndHang(g, blockBox, word, HangingPunctuationFlags.AllowEnd | HangingPunctuationFlags.ForceEnd) is > 0d and var endHang
                            && coordinates.CurrentX + word.Width - endHang + rightSpacing + clonedTrailing + closingEdges <= actualLimitRight + LineFitTolerance)
                        {
                            overflows = false;
                            word.HungEndWidth = endHang;
                        }

                        // An ideographic space that ends the word hangs instead of overflowing the line (css-text-3 section 4.1.3).
                        // So does a word of nothing else that follows one that hung: the run hangs as a whole.
                        if (overflows && !isRtl && !word.IsLineBreak && MeasureTrailingHangingSpace(g, word) is > 0d and var spaceHang
                            && (coordinates.CurrentX + word.Width - spaceHang + rightSpacing + clonedTrailing + closingEdges <= actualLimitRight + LineFitTolerance
                                || (spaceHang >= word.Width - 0.01d && coordinates.Line.Words.Count > 0 && coordinates.Line.Words[^1].HungEndWidth > 0d)))
                        {
                            overflows = false;
                            word.HungEndWidth = spaceHang;
                        }

                        // hyphens:auto/manual: before giving up and wrapping the whole word, see if a
                        // cached candidate break point (from ParseToWords - either an explicit soft
                        // hyphen or an automatic Hyphenator suggestion) lets a hyphenated prefix
                        // fit in the space remaining on the current line instead - gated by
                        // hyphenate-limit-lines (no more than N consecutive hyphenated lines) and
                        // hyphenate-limit-zone (only bother when skipping the hyphen would otherwise
                        // leave more than the zone's worth of unfilled space on this line).
                        var availableWidth = actualLimitRight - coordinates.CurrentX - rightSpacing - clonedTrailing;
                        var previousWord = LastContentWordOf(coordinates.Line, out var spaceBeforeEmptyInlines);
                        // An atomic inline (an inline-block, an inline-table...) is flowed as a block of its own, so the line it sits on holds its rectangle
                        // and none of its words: with no word to look back at there was no wrap opportunity after it, and the word that followed stayed on
                        // the line past its end. Atomic inlines are treated as an object replacement character (CSS Text 3 §5.1), which allows a break
                        // either side of it, as the replaced elements that are words of the line already do.
                        var hasOrdinaryWrapBefore = previousWord is null
                            ? !word.SuppressWrapBefore && !word.IsLineBreak && LineHoldsOnlyAnAtomicInline(coordinates.Line)
                            : HasOrdinaryWrapOpportunityBefore(
                                previousWord, word, spaceBeforeEmptyInlines || childHasLeadingWhitespace && wordIndex == 0,
                                coordinates.TrailingRegionalIndicatorCount,
                                coordinates.TrailingGraphemeContext);
                        var isGraphemeBoundary = IsGraphemeBoundaryBefore(
                            previousWord, word, coordinates.TrailingRegionalIndicatorCount,
                            coordinates.TrailingGraphemeContext);

                        // A word the line may end before takes with it the words after it that the line may not end before (css-text-3 section 5: a
                        // line breaks only at a soft wrap opportunity), so `中⦘`, where the ⦘ cannot start a line, wraps as a pair when the pair does
                        // not fit, rather than the ⦘ overflowing the line it was glued to. They may be in the boxes after it: the comma of `<i>word</i>,`.
                        // At the start of a line there is no other line to take it to, but the word may be hyphenated.
                        var gluedRunOverflows = !overflows && b.WhiteSpacePermitsWrapping && !word.IsLineBreak
                            && !word.IsSpaces && word.HungEndWidth == 0d && !word.SuppressWrapBefore
                            && (IsAtLineStart(coordinates) ? word.HyphenationCandidates is { Count: > 0 } : hasOrdinaryWrapBefore)
                            && await GluedRunWidthAfter(g, blockBox, b, wordIndex, coordinates, availableWidth - word.Width) is > 0d and var gluedRunWidth
                            && coordinates.CurrentX + word.Width + gluedRunWidth + rightSpacing + clonedTrailing
                                > actualLimitRight + LineFitTolerance;

                        if (!word.SuppressWrapBefore && (overflows || gluedRunOverflows) && !word.IsLineBreak && !wrapNoWrapBox &&
                            word.HyphenationCandidates is { Count: > 0 } &&
                            IsWithinHyphenateLimitLines(blockBox, coordinates.ConsecutiveHyphenatedLines) &&
                            IsWithinHyphenateLimitZone(blockBox, availableWidth, actualLimitRight - lineStartX) &&
                            TryHyphenateWord(g, b, word, availableWidth, IsAtLineStart(coordinates), out var prefixWord, out var suffixWord))
                        {
                            b.Words[wordIndex] = prefixWord!;
                            b.Words.Insert(wordIndex + 1, suffixWord!);
                            word = prefixWord!;
                            overflows = gluedRunOverflows = false;
                            coordinates.CurrentLineHyphenated = true;
                        }

                        if (IsAtLineStart(coordinates)) gluedRunOverflows = false;

                        if (overflows && !wrapNoWrapBox &&
                            (coordinates.Line.Words.Count == 0 || !hasOrdinaryWrapBefore) &&
                            TryOverflowWrapWord(g, word, availableWidth, out var overflowPrefix,
                                out var overflowSuffix))
                        {
                            b.Words[wordIndex] = overflowPrefix!;
                            b.Words.Insert(wordIndex + 1, overflowSuffix!);
                            word = overflowPrefix!;
                            overflows = false;
                        }

                        // A resumed flow's opening line is empty, so there is nothing to wrap away from;
                        // honouring the wrap would leave a blank line at the top of the fragmentainer.
                        // Asked through IsAtLineStart rather than Words.Count, so the line a <br> has
                        // just opened counts as empty too - it holds that break's own zero-width marker
                        // word, and wrapping off it blanks the line the break was meant to start.
                        var emergencyBoundaryWrap = overflows && !IsAtLineStart(coordinates)
                            && !hasOrdinaryWrapBefore && isGraphemeBoundary
                            && AllowsOverflowWrapAtBoundary(previousWord, word);
                        var wrapping = (!word.SuppressWrapBefore
                                && (word.IsLineBreak || wrapNoWrapBox || ((overflows || gluedRunOverflows) && hasOrdinaryWrapBefore)))
                            || emergencyBoundaryWrap;

                        if (wrapping && coordinates.SuppressLeadingWrap && IsAtLineStart(coordinates))
                        {
                            wrapping = false;
                            wrapNoWrapBox = false;
                        }

                        coordinates.SuppressLeadingWrap = false;

                        if (wrapping)
                        {
                            // The incoming word belongs to the new line, not the one being closed (or, for
                            // a clamped stop below, to a line that will never open at all) - its line-height
                            // was applied speculatively above so float intersection and wrapping could
                            // inspect the candidate line extent; remove it before advancing the cursor, in
                            // every case a new line doesn't actually start with this word. A forced-break
                            // marker itself terminates the current line and retains its extent.
                            if (!word.IsLineBreak)
                            {
                                coordinates.MaxBottom = maxBottomBeforeIncomingWord;
                                coordinates.Line.BaselineExtent = lineExtentBeforeIncomingWord;
                                coordinates.Line.BaselineAlignedExtent = baselineAlignedExtentBeforeIncomingWord;
                                coordinates.Line.TopAlignedAtomicHeight = topAlignedAtomicHeightBeforeIncomingWord;
                                coordinates.Line.BottomAlignedAtomicHeight = bottomAlignedAtomicHeightBeforeIncomingWord;
                                coordinates.Line.EdgeAlignedText = edgeAlignedTextBeforeIncomingWord;
                            }
                            else
                            {
                                // An empty inline before a forced break stays on the line the break ends,
                                // which has just taken it along with the break's own extent.
                                HandHeldEmptyInlinesToTheLine(coordinates);
                            }

                            // line-clamp (CSS Overflow 4 §block-ellipsis / §max-lines): once the block has
                            // already produced as many lines as its declared limit, this new line must never
                            // open - the content stops here, permanently (not "paused for a later
                            // fragmentainer pass", which is what coordinates.Break means), with a generated
                            // ellipsis word on the last visible line in its place. Checked ahead of every
                            // other consequence of wrapping (hyphenation bookkeeping, the new CssLineBox, RTL
                            // text-indent, etc.) since none of that should happen for a line that will never
                            // exist - but only after the MaxBottom restore just above, which applies whether
                            // or not this stop actually clamps (issue: an unrestored MaxBottom otherwise
                            // inflates the clamped block's own height by however tall the never-rendered
                            // next word would have been).
                            if (TryApplyLineClamp(g, blockBox, coordinates, actualLimitRight, rightSpacing, clonedTrailing))
                            {
                                coordinates.ClampedStop = true;
                                return;
                            }

                            // b's content straddles the line-1/2 boundary: its words were measured
                            // using blockBox's first-line style (above), but word (and everything after
                            // it in b) is wrapping off line 1 right now, so it/they are no longer
                            // first-line content - correct their width back to b's own normal font/
                            // spacing before placing them on the new line. Must be read before
                            // coordinates.Line is reassigned just below.
                            if (coordinates.Line == blockBox.LineBoxes[0] && word.FirstLineStyle != null)
                            {
                                b.RemeasureWordsTail(g, wordIndex);
                                word = b.Words[wordIndex];
                            }

                            if (word.IsLineBreak && BreakBeforeABlankFirstLine(blockBox, coordinates, word, wordOrdinal)) return;

                            wrapNoWrapBox = false;
                            OpenNextLine(blockBox, coordinates, lineSpacing, lineStartX, wordOrdinal,
                                word.IsLineBreak, isRtl);

                            // <br clear>: what follows the break starts below the floats it clears (the HTML Standard maps the attribute to
                            // `clear`; the break's line is extended to them, so a block after it starts there too).
                            if (word.IsLineBreak && ElementOf(word) is { } br
                                && br.EffectiveClear != ClearMode.None)
                            {
                                ClearAfterBreak(blockBox, br, coordinates);
                            }

                            if (StepBesideLeftFloat(g, blockBox, b, coordinates, leftSpacing, atLineStart: true, isRtl) || RightFloatAt(coordinates, box) is not null)
                            {
                                // The line the word wrapped onto may have no room beside that float, as when the float is wider
                                // than the line; the word goes below it, as it would have had it been about to open the line.
                                if (blockBoxPermitsWrap && !word.IsLineBreak && (b.WhiteSpacePermitsWrapping || shiftsWordsThatCannotWrap))
                                {
                                    ShiftEmptyLineBelowCrowdingFloats(blockBox, box, coordinates, WidthThatCannotBeBrokenFrom(g, b, wordIndex, word), word.Height,
                                        rightSpacing, clonedTrailing, isRtl, GrowLineAfter(word));
                                }
                            }

                            if (word.IsImage || word.Equals(b.FirstWord))
                            {
                                // b's own box starts on this new line, so its full leading spacing applies
                                // however its decorations break; only its cloning ancestors re-open here.
                                coordinates.CurrentX += leftSpacing;

                                if (clonesDecorations)
                                    coordinates.CurrentX += DomUtils.ClonedInlineStart(b.ParentBox, blockBox);
                            }

                            if (word.Equals(b.FirstWord) && (ReferenceEquals(b, box) || IsFirstChildOfItsParent(b)))
                            {
                                BeginTheBoxesAroundOnTheLine(b, box, coordinates);
                            }
                            else if (clonesDecorations)
                            {
                                // The break fell inside b: every cloning box it is part of, itself included,
                                // re-opens with its own leading border and padding on this line (§6.2).
                                coordinates.CurrentX += DomUtils.ClonedInlineStart(b, blockBox);
                            }
                        }
                        else if (coordinates.Line.Words.Count == 0 && !LineHoldsOnlyAnAtomicInline(coordinates.Line))
                        {
                            // First word of the flow's opening line, which was created by the caller
                            // rather than by a wrap. A line that begins with a box begins at the box: taken to the next page from the word after it, it left the box behind.
                            coordinates.LineStartOrdinal = wordOrdinal;
                            coordinates.Line.StartOrdinal = wordOrdinal;

                            // ...and on a resumed flow that word is where the fragment this pass opens
                            // begins, so it is where every cloning box the break fell inside re-opens
                            // with its own leading margin, border and padding (§6.2) - the same thing
                            // the wrap branch above does, for the same reason. The amount was
                            // accumulated on the way down, so it names exactly the boxes that
                            // straddle the break rather than every cloning ancestor.
                            if (wordOrdinal == coordinates.ResumeOrdinal)
                                coordinates.CurrentX += childClonedResumeStart;
                        }

                        // A normal break before this word had priority while the previous line still held
                        // content. Now that the word has moved whole to a fresh line, an overlong token may
                        // use overflow-wrap inside itself. Recompute both float edges at the new Y; the
                        // boundary calculated before the wrap belongs to the line we just closed.
                        if (wrapping && (overflows || gluedRunOverflows) && !word.IsLineBreak)
                        {
                            var emergencyLimitRight = coordinates.Line.ContentRight;
                            var emergencyRightFloat = RightFloatAt(coordinates, box);
                            if (emergencyRightFloat is not null)
                            {
                                emergencyLimitRight = emergencyRightFloat.FlowLeftEdgeIn(box)
                                                      - emergencyRightFloat.ActualMarginLeft - rightSpacing;
                            }

                            if (isRtl)
                            {
                                emergencyLimitRight -= GetLineTextIndent(blockBox,
                                    coordinates.Line.Equals(blockBox.LineBoxes[0]),
                                    coordinates.Line.FollowsForcedBreak);
                            }

                            var emergencyAvailable = emergencyLimitRight - coordinates.CurrentX
                                                     - rightSpacing - clonedTrailing;
                            // The rest of a hyphenated word, or a word none of whose parts had room on the line before, may be longer than this whole line, by
                            // itself or with what may not be separated from it.
                            if (!word.SuppressWrapBefore && word.HyphenationCandidates is { Count: > 0 } &&
                                (word.Width > emergencyAvailable + LineFitTolerance ||
                                 word.Width + await GluedRunWidthAfter(g, blockBox, b, wordIndex, coordinates, emergencyAvailable - word.Width) > emergencyAvailable + LineFitTolerance) &&
                                IsWithinHyphenateLimitLines(blockBox, coordinates.ConsecutiveHyphenatedLines) &&
                                IsWithinHyphenateLimitZone(blockBox, emergencyAvailable, emergencyLimitRight - coordinates.Line.ContentLeft) &&
                                TryHyphenateWord(g, b, word, emergencyAvailable, true, out var linePrefix, out var lineSuffix))
                            {
                                b.Words[wordIndex] = linePrefix!;
                                b.Words.Insert(wordIndex + 1, lineSuffix!);
                                word = linePrefix!;
                                coordinates.CurrentLineHyphenated = true;
                            }

                            if (word.Width + (wordIndex == b.Words.Count - 1 ? closingEdges : 0) > emergencyAvailable &&
                                TryOverflowWrapWord(g, word, emergencyAvailable, out overflowPrefix,
                                    out overflowSuffix))
                            {
                                b.Words[wordIndex] = overflowPrefix!;
                                b.Words.Insert(wordIndex + 1, overflowSuffix!);
                                word = overflowPrefix!;
                            }
                        }

                        // Read before the word joins the line, which is the only moment this is
                        // answerable: afterwards the word is itself on the line and the answer is
                        // always "no". Consumed by the PrecededByWordSeparator assignment below.
                        var wordOpensTheLine = IsAtLineStart(coordinates);
                        var lineHeldNoContent = HoldsNoContentYet(coordinates);

                        coordinates.Line.ReportExistanceOf(word);
                        (coordinates.TrailingRegionalIndicatorCount, coordinates.TrailingGraphemeContext) =
                            UpdateTrailingTextState(word, coordinates.TrailingRegionalIndicatorCount,
                                coordinates.TrailingGraphemeContext);

                        StepBesideLeftFloat(g, blockBox, box, coordinates, appliedLeftSpacing, wordOpensTheLine, isRtl);

                        // A preserved tab (CssRect.OriginalText - stable even though CssBox.MeasureWordsSize/
                        // ApplyFirstLineStyleOverride already overwrote Text/FirstLineText with an earlier,
                        // approximated expansion - see CssBox.ExpandTabs' own doc comment) gets its final,
                        // exact expansion right here, using this word's real distance from its real rendered
                        // line's own start (coordinates.CurrentX - coordinates.Line.ContentLeft) - a value
                        // shared across every sibling box already placed on this line, and correctly reset
                        // by the wrap/new-line handling above whether the break was explicit or a soft wrap.
                        // This is the one point in layout where that real position is actually known, which
                        // is exactly what closes the two gaps the per-box approximation couldn't (issue #885).
                        if (word is CssRectWord tabRectWord && tabRectWord.OriginalText is { } rawTabText &&
                            rawTabText.IndexOf('\t') >= 0)
                        {
                            var tabStyleSource = word.FirstLineStyle ?? word.OwnerBox;
                            var tabFont = CssBox.ResolveWordFont(word, tabStyleSource);
                            var trueLineX = coordinates.CurrentX - coordinates.Line.ContentLeft;
                            var expandedTabText = CssBox.ExpandTabs(rawTabText, g, tabFont,
                                tabStyleSource.ActualTextShapingFeatures, tabStyleSource.ResolvedTabSize, ref trueLineX);

                            if (word.FirstLineStyle != null)
                                word.FirstLineText = expandedTabText;
                            else
                                tabRectWord.ReplaceText(expandedTabText);

                            var expandedWidth = g.MeasureString(expandedTabText, tabFont, tabStyleSource.ActualTextShapingFeatures).Width;
                            if (tabStyleSource.ActualLetterSpacing != 0)
                            {
                                expandedWidth += g.CountShapedGlyphs(expandedTabText, tabFont, tabStyleSource.ActualTextShapingFeatures) *
                                                 tabStyleSource.ActualLetterSpacing;
                            }
                            word.Width = expandedWidth;
                        }

                        word.Left = coordinates.CurrentX;
                        word.Top = coordinates.CurrentY;

                        // The word has landed - and if it got here by wrapping, it landed on a line the
                        // call before the wrap decision never saw. Grow that line now, against the cursor's
                        // post-wrap CurrentY.
                        GrowLineToItsExtent(word);

                        if (wordOpensTheLine)
                        {
                            PushLineBelowThePageFoot(blockBox, coordinates, word, GrowLineToItsExtent);
                            word.Top = coordinates.CurrentY;
                        }

                        // Its line now holds the empty inlines passed before it.
                        var tookEmptyInlines = coordinates.PendingEmptyInlineExtent is not null;
                        HandHeldEmptyInlinesToTheLine(coordinates);

                        // ...then sit it on that line's baseline straight away, rather than leaving it at
                        // the line's top for ApplyVerticalAlignment to move later. CSS 2.1 §10.8.1 puts a
                        // word's content area half a leading below its line box's top, and the questions
                        // asked immediately below - does this word straddle the fragmentainer, does it
                        // overflow every one - are asked of the word's own rectangle. Answering them at the
                        // line's top and only then moving the glyphs down by the half-leading let a word
                        // that had just been judged to fit end up across the boundary after all, and the
                        // emitter claimed it in both fragmentainers (MulticolLayoutIntegrationTests'
                        // AtAnAvoidColumnBreak_TheContentMovesAlone_SinceItsHeightIsNotYetKnown states
                        // this: the same word painted twice, in two columns).
                        //
                        // An approximation on purpose, and a self-correcting one: the line's extent is only
                        // as final as the words placed on it so far, so a taller word arriving later moves
                        // this one again. ApplyVerticalAlignment re-derives every offset from the closed
                        // line and is the authority; for a line whose fonts are all one size - which is
                        // nearly all of them - the two agree exactly and it has nothing left to do.
                        word.Top += HalfLeadingOffsetOf(word, coordinates.Line);

                        // Assigned, never accumulated: this box tree can be laid out again (a
                        // shrink-to-fit ancestor's provisional pass, a variable-page-width reflow), and
                        // each pass re-derives the flag from the same three sources rather than
                        // compounding the last pass's answer. See CssRect.PrecededByWordSeparator.
                        //
                        // Never for the word that opens a line: css-text-3 phase II removed the space
                        // in front of it, and a space that is not rendered is not a justification
                        // opportunity either. HasSpaceBefore has to be overruled here rather than
                        // upstream - it is a fact about the source text, true of `alpha` in
                        // `…<br>\nalpha…` no matter which line the word lands on, so suppressing the
                        // flow's own PendingWordSeparator alone still left text-align: justify an
                        // expansion point at the head of the line (issue #1087).
                        word.FollowsASpaceBeforeItsBox = spaceBeforeEmptyInlines && !wrapping && !IsEmptyInline(word);
                        word.PrecededByWordSeparator = !wordOpensTheLine && !lineHeldNoContent
                            && (coordinates.PendingWordSeparator || word.HasSpaceBefore);
                        word.WordSeparatorStyle = !word.PrecededByWordSeparator ? null
                            : coordinates.PendingWordSeparator ? coordinates.PendingWordSeparatorStyle
                            : word.FirstLineStyle ?? word.OwnerBox;
                        coordinates.PendingWordSeparator = word.HasSpaceAfter;
                        coordinates.PendingWordSeparatorStyle = word.FirstLineStyle ?? word.OwnerBox;

                        // A fixed box repeats at the same page-box position on every page (CSS 2.1
                        // §13.3.1), so a boundary means nothing to its words. A *table cell* used to be
                        // exempt here too, and that was a defect rather than a rule: a cell's own text
                        // then had no mechanism to stop a line straddling the boundary, so the emitter
                        // claimed that line in both bands and it painted sliced in half on each. The
                        // giveaway is that wrapping the identical text in a block inside the same cell
                        // was already correct - the nested box is not a cell, so it never took this arm.
                        //
                        // A null Fragmentainer means there is nothing here to ask (issue #400: "a
                        // measurement pass names no fragmentainer at all" - the question is meaningless
                        // there, not merely unanswerable), so this is simply skipped rather than falling
                        // back to a relocation - issue #333 retired the last caller of the pre-#321
                        // per-word CssRect.BreakPage mechanism that used to run here.
                        if (box is { IsFixed: false } && box.HtmlContainer?.SuppressWordPageBreaks != true
                            && coordinates.Fragmentainer is not null
                            // A line past a capped scroll container's cap is clipped away or overflows, and
                            // is laid out without a break (see CappedScrollContainer).
                            && !Fragmentation.CappedScrollContainer.IsPastCap(blockBox, coordinates.Line.FlowTop ?? word.Top))
                        {
                            // css-gcpm-3 §2.8's footnote-policy: line: a footnote's own note area didn't
                            // fit its call's landing page (HtmlContainerInt.ResolveFootnotesForThisAttempt,
                            // on an earlier pass), so this word - part of the CssBoxFootnoteCall's own
                            // number text - is forced off this page even though it would fit here on its
                            // own. Reuses the exact same natural-overflow InlineBreakToken machinery below
                            // (word.WouldStraddleFragmentainer's own branch), which already resumes at
                            // coordinates.LineStartOrdinal - the start of the line this word is on, not
                            // just this word - satisfying css-gcpm-3's "at the start of the line containing
                            // the footnote reference" for free. The one thing that natural branch cannot
                            // reuse is its own resume-slot math: ResumeSlotForBreakBefore re-derives "does
                            // this genuinely not fit" from live geometry, which would answer "the current
                            // slot" for a word that, taken alone, actually does fit - so the forced case
                            // names the next slot directly instead.
                            //
                            // One-shot per LayoutDocument invocation (HtmlContainer.FootnotePolicyLineBreaksTakenThisPass,
                            // cleared at the top of that method, not alongside FootnotePolicyForcedLineCalls
                            // itself) - without it, this same pass's own fragmentainer walk resumes the call
                            // onto the next page and asks the identical question again there, forcing it one
                            // further page every time with nothing to stop it, since the call's membership in
                            // FootnotePolicyForcedLineCalls does not change merely because it moved.
                            var forcedFootnoteLineBreak = word.OwnerBox is CssBoxFootnoteCall footnoteCall
                                && box.HtmlContainer!.FootnotePolicyForcedLineCalls.Contains(footnoteCall)
                                && box.HtmlContainer!.FootnotePolicyLineBreaksTakenThisPass.Add(footnoteCall);

                            // The same question CssRect.BreakPage used to ask after the fact, answered
                            // here instead so this flow can stop before placing the word rather than
                            // relocating it and carrying on. The break is taken at the start of the line,
                            // not at this word: a line box is monolithic (css-break-3 §4.1), so the whole
                            // of it moves to the next fragmentainer rather than leaving its shorter words
                            // behind. A line too deep for any fragmentainer is not moved, since it would
                            // straddle again on every one (LineFitsNoFragmentainer).
                            var straddles = word.WouldStraddleFragmentainer() && !(word.IsLineBreak && wordOpensTheLine && EndsItsBlock(word, blockBox));
                            var lineFitsNowhere = straddles
                                && word.LineFitsNoFragmentainer(coordinates.Line.FlowTop ?? word.Top);

                            if ((straddles && !lineFitsNowhere) || forcedFootnoteLineBreak || (word.IsImage && word.OverflowsEveryFragmentainer() && StandsBelowSomethingOnItsPage(blockBox, coordinates)))
                            {
                                // CompletedLineCount is filled in by CreateLineBoxes once the
                                // in-progress line has been discarded, since that is what fixes how
                                // many lines this fragmentainer actually kept.
                                coordinates.Break = new InlineBreakToken(
                                    blockBox,
                                    // Derived from where the break actually fell (the band this line
                                    // was trying to sit in), never assumed to be "the pass after this
                                    // one" - see ResumeSlotForBreakBefore's own remarks. The forced case
                                    // is the one exception: nothing about this word's own geometry says
                                    // it doesn't fit, so there is no "where it actually fell" to derive -
                                    // the next slot after the one it's actually sitting in is the only
                                    // coherent answer.
                                    forcedFootnoteLineBreak && !(straddles && !lineFitsNowhere)
                                        ? box.HtmlContainer!.SlotStartingAt(word.Top) + 1
                                        : word.ResumeSlotForBreakBefore(),
                                    [], coordinates.LineStartOrdinal, CompletedLineCount: 0,
                                    FollowsForcedBreak: coordinates.Line.FollowsForcedBreak,
                                    // The discarded line-in-progress never closed, so it hasn't been
                                    // folded in either way - this is exactly the run of already-closed
                                    // trailing hyphenated lines the resumed pass must keep counting from.
                                    ConsecutiveHyphenatedLines: coordinates.ConsecutiveHyphenatedLines);
                                return;
                            }

                            // A word too tall for any fragmentainer overflows the one it is in
                            // rather than breaking (css-break-3 §2) - so the words after it, on this
                            // same line or a later one, flow into whatever band follows without a
                            // break ever recording the crossing. Step the cursor there so any further
                            // fragmentation question this pass asks answers about the band flow has
                            // actually reached, not the one this overflowing word started in - #435.
                            // So does a line an empty inline this word took has made too deep for any.
                            if (tookEmptyInlines) StepOverADeepLine(coordinates, box.HtmlContainer!);

                            if (word.OverflowsEveryFragmentainer())
                            {
                                coordinates.Fragmentainer.StepOverTo(box.HtmlContainer!.SlotEndingAt(word.Bottom));
                            }
                        }

                        // A box that holds its words itself (generated content, a list marker) is never entered by a FlowBox call of its own, which is
                        // what records the lines a box opens and closes on. Without them its horizontal border and padding were left out of the box
                        // that is painted, and its margins of a line put in display order.
                        if (!ReferenceEquals(b, box))
                        {
                            if (wordIndex == 0) b.FirstHostingLineBox = coordinates.Line;
                            if (wordIndex == b.Words.Count - 1) b.LastHostingLineBox = coordinates.Line;
                        }

                        coordinates.CurrentX = word.Left + word.FullWidth;

                        coordinates.MaxRight = Math.Max(coordinates.MaxRight, word.Right);

                        // CSS 2.1 §10.8: a non-replaced inline box contributes exactly its own
                        // `line-height` to the line box - its glyph content area (`word.Height`, the
                        // font's own ascent+descent, which is what the box's background/border area is
                        // drawn from) is free to be *taller* and simply overflow, which is what negative
                        // leading means. Letting a text word raise MaxBottom turned the line's height into
                        // max(line-height, font height), so any line-height shorter than the font's own
                        // height was silently ignored. Nor does a replaced element raise it by its own box: GrowLineToItsExtent has made the line as tall as its
                        // margin box needs, which is less than the box itself where a margin is negative.

                        if (b.Position.Value != PositionMode.Absolute) continue;

                        word.Left += box.ActualMarginLeft;
                        word.Top += box.ActualMarginTop;
                    }

                    if (coordinates.Break is not null || coordinates.ClampedStop)
                    {
                        // Under clone this pass's own portion of b closes here with its own bottom
                        // border/padding (css-break-3 §6.2), same as the true-final-pass case below -
                        // the break just means it isn't that pass (#343). A line-clamp stop takes the
                        // same early return (nothing after it should ever be visited), but never applies
                        // clone's re-opened decorations - there is no later pass to open them for.
                        if (clonesAtomicDecorations && coordinates.Break is not null) ApplyAtomicInlineVerticalInsets(b, coordinates, atomicBottomInset, blockBox, g.PixelsPerPoint);
                        return;
                    }

                    // A box holding its words directly (e.g. a ::before/::after pseudo-element,
                    // whose generated text lives on the box itself rather than an anonymous
                    // child) never goes through the FlowBox recursion below, so it gets its
                    // atomic-inline vertical insets (the bottomInset/MaxBottom bookkeeping - the
                    // topInset itself was already applied before this box's words above were placed)
                    // here. Skipped for the self-iteration case (boxes = [box], b == box): there the
                    // insets are applied by the PARENT's own recursion branch after this call returns -
                    // applying both would double the bottom inset.
                    //
                    // ...and neither does a box this pass placed nothing for: a box this pass placed
                    // none for has already had its bookkeeping done by the pass that placed it.
                    if (!ReferenceEquals(b, box) && coordinates.PlacedSince(childStartOrdinal))
                    {
                        ApplyAtomicInlineVerticalInsets(b, coordinates, atomicBottomInset, blockBox, g.PixelsPerPoint);
                    }
                }
                else if (b.DerivedStyle.ActualDisplay == Keywords.InlineTable
                         || b.DerivedStyle.ActualDisplay == Keywords.InlineGrid
                         || laysOutAsAtomicBox)
                {
                    // An inline-table/inline-grid's structural children (rows, grid items) are never
                    // inline-formatting-context content regardless of what's inside them, so those two are
                    // routed here unconditionally. An inline-block is routed here when it has a real
                    // block-level descendant somewhere in its subtree (issue #473), or when its own inline
                    // content cannot fit on one line inside it (see LaysOutAsAnAtomicBox) - the ordinary
                    // case (an inline-block whose text fits on one line) keeps using the recursive FlowBox
                    // call below, unchanged. HasBlockLevelDescendant looks THROUGH nested atomic inline-level
                    // boxes rather than stopping at them (unlike DomUtils.ContainsInlinesOnly/
                    // DomParser.ContainsInlinesOnlyDeep): a <table style="display:inline-block"> whose <tr>
                    // rows were wrapped in an anonymous Display=InlineTable box (DomParser.
                    // CorrectAnonymousTablesGenerateMissingParents, since an inline-block table isn't
                    // IsBlock) has only ONE direct child, and that child is itself IsInline (InlineTable is
                    // in CssBox.IsInline's set) - a shallow "are all direct children inline" check is fooled
                    // by that wrapper into reporting "yes, purely inline content" for a box that in fact
                    // holds a whole table's worth of block-level rows one level further down. Same
                    // resumed-pass guard as the inline-flex branch below: this box is treated as monolithic
                    // within the surrounding inline flow, so a pass only walking through it (already placed
                    // on an earlier fragmentainer) places nothing again.
                    if (!childOpensHere)
                    {
                        coordinates.WordOrdinal++;
                        continue;
                    }

                    // Resolve an inline-block's used outer width before laying out its independent
                    // formatting context. An atomic inline is one unbreakable item in this line; when it
                    // does not fit the remaining measure, CSS 2.1 §9.4.2 closes the current line and puts
                    // the whole box on the next one. Doing this before child layout is significant:
                    // line-clamp can stop here without first emitting content that must then be undone.
                    double? resolvedInlineBlockWidth = null;
                    if (b.DerivedStyle.ActualDisplay == Keywords.InlineBlock)
                    {
                        resolvedInlineBlockWidth = await ResolveAtomicInlineBlockWidth(
                            g, b, coordinates.CurrentY);

                        var fitResult = await FitAtomicInlineOnLine(g, blockBox, box, b,
                            resolvedInlineBlockWidth.Value + await WordWidthGluedAfterRuby(g, b), coordinates, lineSpacing, lineStartX,
                            leftSpacing, clonedTrailing, clonesDecorations, isRtl);

                        if (fitResult == AtomicInlineLineFit.ClampedStop) return;

                        if (fitResult == AtomicInlineLineFit.Wrapped)
                        {
                            childContentStartX = coordinates.CurrentX;

                            // The next line can belong to a fragmentainer with a different inline measure;
                            // percentages and auto shrink-to-fit widths must resolve at that final Y.
                            resolvedInlineBlockWidth = await ResolveAtomicInlineBlockWidth(
                                g, b, coordinates.CurrentY);
                        }
                    }
                    else
                    {
                        // inline-table/inline-grid reach this branch unconditionally (see the comment
                        // above) and, unlike inline-block, never had a fit check at all until issue #1105:
                        // FlowAtomicBlockContentChild positioned them at coordinates.CurrentX no matter how
                        // far that overhung the containing block's right edge. ResolveAtomicInlineBlockWidth
                        // (see its own remarks) is reused here as an ESTIMATE for this check only - their
                        // own column/track layout settles the real used width once
                        // FlowAtomicBlockContentChild's recursive LayoutContents call actually runs.
                        var fitCheckWidth = await ResolveAtomicInlineBlockWidth(g, b, coordinates.CurrentY);

                        var fitResult = await FitAtomicInlineOnLine(g, blockBox, box, b, fitCheckWidth,
                            coordinates, lineSpacing, lineStartX, leftSpacing, clonedTrailing,
                            clonesDecorations, isRtl);

                        if (fitResult == AtomicInlineLineFit.ClampedStop) return;

                        // No re-resolution after a Wrapped result, unlike inline-block below (whose
                        // resolvedInlineBlockWidth IS the value actually applied, so a stale pre-wrap
                        // estimate would mis-size the box itself). Here fitCheckWidth is discarded either
                        // way: FlowAtomicBlockContentChild's PrepareAtomicBlockContentChild sets b.Location
                        // from coordinates.CurrentX/CurrentY - already the post-wrap position by the time
                        // it runs - and CssLayoutEngineTable/Grid.PerformLayout each derive their own
                        // percentage/auto width fresh from that same b.Location/b.ContainingBlock when
                        // THEY run (CssLayoutEngineTable.GetAvailableTableWidth keys off _tableBox.ClientTop;
                        // CssLayoutEngineGrid.PerformLayout calls GetBoxWidth(g, _gridBox) with no blockTop
                        // override, defaulting to _gridBox.Location.Y) - so neither can read a value cached
                        // from before the wrap.

                        // Unlike inline-block, childDeclaredContentWidth is always null for inline-table/
                        // inline-grid (ResolveAtomicInlineDeclaredWidth only ever resolves one for
                        // Keywords.InlineBlock), so childContentStartX has no consumer here - nothing to
                        // update after a wrap.
                    }

                    await FlowAtomicBlockContentChild(g, b, coordinates, resolvedInlineBlockWidth);

                    // The box took its place in the walk's order, as a word would. It had none before, so a run of them with
                    // no word between (`<table style="display:inline-table">` after another) all read as the same position:
                    // a break between two recorded the position of the first, the next page placed every one of them again
                    // from the top, and the document never finished paginating.
                    coordinates.WordOrdinal++;

                    // An atomic inline's content is laid out whole and sliced where it crosses a fragmentainer's foot, which
                    // clips a line there. css-break-3 §4.1 lets it be monolithic, and §4.4 breaks before a monolithic box that
                    // fits a fresh fragmentainer rather than slicing it.
                    if (BreaksBeforeAnAtomicInlineThatStraddles(blockBox, box, b, coordinates)) return;

                    if (FoldHeldEmptyInlinesIntoAtomicInlinesLine(blockBox, coordinates)) return;
                }
                else if (b.DerivedStyle.ActualDisplay == Keywords.InlineFlex)
                {
                    // Nothing at all for a box a resumed pass is only walking through. An inline-flex
                    // contributes no word ordinals of its content's (its one ordinal is its own place in the order), so
                    // nothing else here would notice that it belongs to
                    // an earlier fragmentainer - and this branch positions the box, re-runs the flex
                    // engine over its children and sets the cursor to the box's own right edge, so
                    // re-entering it moves an already-placed box onto this page and indents everything
                    // after it by its width. The dispatch stays here rather than falling through to the
                    // recursion below, which would walk the flex container's children as inline content
                    // and advance word ordinals this box never had on the pass that placed it - and the
                    // ordinals have to mean the same thing on every pass for any of these guards to work.
                    if (!childOpensHere)
                    {
                        coordinates.WordOrdinal++;
                        continue;
                    }

                    // inline-flex had no fit check of any kind before issue #1105 - FlowInlineFlexChild
                    // positioned it unconditionally too. ResolveAtomicInlineBlockWidth (see its own
                    // remarks) is reused here as an ESTIMATE (CSS Flexbox 1 §9.2's shrink-to-fit main
                    // size); the flex algorithm settles the real used width once FlowInlineFlexChild's own
                    // CssLayoutEngineFlex.PerformLayout call runs. Unlike inline-block, childContentStartX
                    // has no consumer for an inline-flex either - see the inline-table/inline-grid branch
                    // above - so nothing to update after a wrap. No re-resolution after a Wrapped result
                    // either, for the same reason given there: FlowInlineFlexChild positions b.Location
                    // from the already-post-wrap coordinates BEFORE CssLayoutEngineFlex.PerformLayout runs,
                    // and that engine's own GetBoxWidth(g, _flexBox) call (no blockTop override) derives
                    // fresh from b.Location.Y at that point, never from this discarded estimate.
                    var flexFitCheckWidth = await ResolveAtomicInlineBlockWidth(g, b, coordinates.CurrentY);

                    var flexFitResult = await FitAtomicInlineOnLine(g, blockBox, box, b, flexFitCheckWidth,
                        coordinates, lineSpacing, lineStartX, leftSpacing, clonedTrailing, clonesDecorations,
                        isRtl);

                    if (flexFitResult == AtomicInlineLineFit.ClampedStop) return;

                    await FlowInlineFlexChild(g, b, coordinates);
                    coordinates.WordOrdinal++;
                    if (FoldHeldEmptyInlinesIntoAtomicInlinesLine(blockBox, coordinates)) return;
                }
                else
                {
                    await FlowBox(g, blockBox, b, lineSpacing, lineStartX, coordinates, childClonedResumeStart);

                    if (coordinates.Break is not null || coordinates.ClampedStop)
                    {
                        // Same as the branch above: under clone this pass's own portion of b closes here
                        // with its own bottom border/padding, same as the true-final-pass case below - the
                        // break just means it isn't that pass (#343). A line-clamp stop takes the same
                        // early return but never applies clone's re-opened decorations - see the branch above.
                        if (clonesAtomicDecorations && coordinates.Break is not null) ApplyAtomicInlineVerticalInsets(b, coordinates, atomicBottomInset, blockBox, g.PixelsPerPoint);
                        return;
                    }

                    // Same as the branch above: an inset applies to the words this pass placed, and a
                    // box it placed none for has already had it.
                    if (coordinates.PlacedSince(childStartOrdinal))
                    {
                        ApplyAtomicInlineVerticalInsets(b, coordinates, atomicBottomInset, blockBox, g.PixelsPerPoint);
                    }

                    // An inline whose subtree took no word ordinal and holds no atomic inline is empty on its
                    // line, and still sizes it.
                    if (childOpensHere && coordinates.WordOrdinal == childStartOrdinal
                        && b.DerivedStyle.ActualDisplay == Keywords.Inline && !HoldsAtomicInlineContent(b))
                    {
                        PlaceEmptyInline(b);

                        if (coordinates.Break is not null) return;
                    }
                }

                // Undoes the pre-shift above for whatever comes after b on the same line: the shift must
                // only affect b's own content, never a sibling's. Left alone when b's own content wrapped
                // onto a new line internally (coordinates.Line changed) - that new CurrentY already comes
                // from the (correctly pre-shifted) MaxBottom the wrap computed it from, not from this
                // pre-shift, so there is nothing here to subtract back.
                if (preShiftedForAtomicInset && ReferenceEquals(lineBeforeChild, coordinates.Line))
                {
                    coordinates.CurrentY -= atomicTopInset;
                }

                // The declared width also has to be reserved for a box that took the block-content
                // path above (FlowAtomicBlockContentChild), whose own cursor advance - `CurrentX =
                // b.ClientRight` - comes out one padding short of the declared content box. Harmless
                // where the box already reserved it: this only ever moves the cursor forward, and
                // FinalizeFlowBoxExit has already put it exactly here for a box that went through the
                // inline-flow path instead.
                // Not for a box an earlier page or column holds: a line that began here after a few of them began past the edge of the sheet, and its first box was not printed.
                if (childDeclaredContentWidth is { } declaredContentWidth && (childOpensHere || coordinates.PlacedSince(childStartOrdinal)))
                {
                    // A box that kept to its line and holds words advances the line by its declared width exactly: its content wider than that
                    // overflows the box (css 2.1 section 10.3.9) and does not push what follows it along.
                    coordinates.CurrentX = b.Words.Count > 0 && ReferenceEquals(lineBeforeChild, coordinates.Line)
                        ? childContentStartX + declaredContentWidth
                        : Math.Max(coordinates.CurrentX, childContentStartX + declaredContentWidth);
                }

                // A box whose content was all placed in an earlier fragmentainer is not re-closed here
                // either: its trailing spacing was spent on the page it ended on, and charging it again
                // shifts everything after it to the right. A box straddling the break does end here,
                // and does get it.
                if (coordinates.PlacedSince(childStartOrdinal))
                {
                    coordinates.CurrentX += rightSpacing;
                }

                // A sized inline-block with nothing in it has no word that would ask whether the line it made higher still fits the page, nor one to say where in the
                // order it is: the line was left lying over the foot, and what it holds with it, and the box was placed again on the next page.
                if (!ReferenceEquals(b, box) && TakesAPlaceWithoutWords(b, childStartOrdinal, coordinates.WordOrdinal))
                {
                    coordinates.WordOrdinal++;

                    if (childOpensHere && BreaksBeforeAnAtomicInlineThatStraddles(blockBox, box, b, coordinates, coordinates.MaxBottom)) return;
                }
            }

            FinalizeFlowBoxExit(box, blockBox, coordinates, opensHere, startOrdinal, startX, startY);
        }

        /// <summary>
        /// Undoes any hyphenation split (<see cref="TryHyphenateWord"/>) whose prefix ended up part of
        /// <paramref name="discardedLine"/> - a line <see cref="CreateLineBoxes"/> is throwing away
        /// because the flow it belongs to is resuming in the next fragmentainer. The split mutated its
        /// owning box's <see cref="CssBox.Words"/> list in place against this line's own (now
        /// irrelevant) remaining width, and a resumed pass re-walks that same list - so left alone, the
        /// split would survive unchanged into the resumed pass's fresh, undivided width, showing up as
        /// two words (with a needless hyphen) where the whole original word would have fit
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/344">#344</see>). Restoring the
        /// original word here instead lets the resumed pass decide afresh whether to hyphenate at all.
        /// </summary>
        /// <remarks>
        /// Only reachable for a prefix: the suffix half of a split that already wrapped onto its own,
        /// separately-kept line is never a member of <paramref name="discardedLine"/>'s own word list,
        /// so an ordinary hyphen straddling the fragmentainer break itself - suffix alone starting the
        /// next fragmentainer, prefix already committed to the one that just closed - is left untouched.
        /// </remarks>
        internal static void UndoAbandonedHyphenationSplits(CssLineBox discardedLine)
        {
            foreach (var word in discardedLine.Words)
            {
                if (word is not CssRectWord { PreSplitWord: { } original, HyphenationSuffix: { } suffix } prefix)
                    continue;

                TryRestoreHyphenationSplit(prefix, original, suffix);
            }
        }

        /// <summary>
        /// Merges a hyphenation split back into <paramref name="original"/>, in
        /// <paramref name="prefix"/>'s owner box's <see cref="CssBox.Words"/> list - the shared "undo"
        /// mechanics both <see cref="UndoAbandonedHyphenationSplits"/> and
        /// <see cref="EnforceHyphenateLimitLastBeforeBreak"/> need, differing only in which line they
        /// found the split's prefix on and why. Returns whether the merge happened -
        /// <paramref name="prefix"/> not being present in its own owner's word list is the one way it
        /// declines (should not happen given <see cref="TryHyphenateWord"/>'s own invariants, but callers
        /// hold a reference to <paramref name="prefix"/> from elsewhere and cannot assume it still does).
        /// </summary>
        private static bool TryRestoreHyphenationSplit(CssRectWord prefix, CssRect original, CssRectWord suffix)
        {
            var ownerWords = prefix.OwnerBox.Words;
            var prefixIndex = ownerWords.IndexOf(prefix);

            if (prefixIndex < 0) return false;

            ownerWords.Remove(suffix);
            ownerWords[prefixIndex] = original;

            // The restored word has never been positioned this pass, so its Top/Left are whatever
            // it last carried (nothing, for a word this split had never let reach placement) - not
            // the "unset" state FragmentEmitter's own AwaitsTheNextFragmentainer check relies on to
            // tell a genuinely-placed word from one whose position means nothing yet. Set explicitly
            // rather than left to default, since the loop that sets it for prefix/suffix's own
            // discarded-line siblings runs against the line's word list, which still names the
            // now-discarded prefix object, not this replacement.
            original.AwaitsTheNextFragmentainer = true;
            return true;
        }

        /// <summary>
        /// <c>hyphenate-limit-last</c> (CSS Text 4 §6.3.5, <c>none | always | column | page | spread</c>):
        /// undoes <paramref name="discardedLine"/>'s preceding line's trailing hyphenation split when the
        /// resolved value forbids hyphenating before this break, so the whole original word moves into
        /// the fragmentainer this break resumes in instead - the same "whole word moves on" outcome an
        /// ordinary overflowing (never-hyphenated) word already gets at a fragmentainer boundary.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Only reachable through the one shape <see cref="TryHyphenateWord"/> ever produces: a split's
        /// suffix always opens a fresh line of its own, so a hyphen a forbidding value would reject shows
        /// up as <paramref name="discardedLine"/>'s own first word carrying a
        /// <see cref="CssRectWord.HyphenationPrefix"/> link back to the prefix that ends the line
        /// <c>CreateLineBoxes</c> just kept - read off <c>blockBox.LineBoxes[^1]</c>, since the caller has
        /// already removed <paramref name="discardedLine"/> from that list.
        /// </para>
        /// <para>
        /// Never reached for the element's own true final line: a split's suffix always claims that
        /// position instead of the hyphenated prefix (it either fits right after the prefix - not a
        /// hyphenated line end at all - or opens a new line, which becomes the element's new final line),
        /// so <c>always</c>'s "last full line of the element" clause needs no separate handling here -
        /// only its "last line before a break" clause does.
        /// </para>
        /// <para>
        /// PeachPDF has no facing-page "spread" concept (css-text-4 borrows the term from paged media this
        /// engine does not model), so <c>spread</c> is treated the same as <c>page</c>.
        /// </para>
        /// </remarks>
        internal static InlineBreakToken EnforceHyphenateLimitLastBeforeBreak(
            CssBox blockBox, CssLineBox discardedLine, FragmentainerContext? context, InlineBreakToken stopped,
            int completedLines)
        {
            var limit = blockBox.HyphenateLimitLast.Value;

            if (discardedLine.Words is not [CssRectWord { HyphenationPrefix: { } prefix } opening, ..])
                return stopped;

            if (prefix is not { PreSplitWord: { } original, HyphenationSuffix: { } suffix })
                return stopped;

            var isColumnBreak = context?.HasOwnBand ?? false;

            // None is handled explicitly here rather than filtered out beforehand, so this switch is the
            // only place that decides what each value forbids. The `_` arm is unreachable for any value
            // the cascade can actually produce (HyphenateLimitLast has exactly these five members) - kept
            // only because the compiler cannot see that guarantee and requires the switch expression to
            // be exhaustive against the underlying byte's full range.
            var forbidden = limit switch
            {
                HyphenateLimitLast.None => false,
                HyphenateLimitLast.Always => true,
                HyphenateLimitLast.Column => isColumnBreak,
                HyphenateLimitLast.Page or HyphenateLimitLast.Spread => !isColumnBreak,
                _ => false
            };

            if (!forbidden) return stopped;

            // keptLine must be a line THIS pass produced. When the current pass's own seed line (the one
            // that resumed a split's suffix) is itself what just got discarded, blockBox.LineBoxes[^1] is
            // a line an EARLIER pass already finalized - possibly already emitted into a frozen fragment.
            // TakeEarlyBreak and TryRewindForWidows both call HtmlContainerInt.InvalidateEmittedFragmentsFor
            // before touching geometry that old; this is a synchronous, same-pass-only fixup with no such
            // machinery, so it declines instead of mutating a line paint may never re-read. blockBox.
            // DiscardLineBoxesFrom(completedLines) at the top of CreateLineBoxes guarantees indices below
            // completedLines all predate this pass, which is also what makes an empty LineBoxes list (no
            // kept line exists at all) fall out of the same check, since -1 < completedLines always.
            var keptLineIndex = blockBox.LineBoxes.Count - 1;
            if (keptLineIndex < completedLines) return stopped;

            var keptLine = blockBox.LineBoxes[keptLineIndex];

            // If the prefix is its line's only word, that line was already a fresh, full-width one - the
            // same width the next fragmentainer's opening line will offer. Undoing the split would only
            // recreate an identical too-narrow-for-the-whole-word line there, which hyphenates again,
            // whose prefix is again its line's only word, forever - a livelock this measurably produced
            // (100,000+ empty pages before the fragmentainer-pass cap forced a monolithic fallback) before
            // this guard existed. Declining leaves the hyphen in place, which is the CSS-conformant
            // fallback anyway: a value this engine cannot honor at all is better given up than looped on
            // (the same reasoning `orphans`/`widows` already applies when nothing above a box in its
            // fragmentainer means moving it cannot help either).
            if (keptLine.Words.Count <= 1) return stopped;

            if (!keptLine.Words.Remove(prefix)) return stopped;

            // The rest of the word was split again on the line that is discarded: that split goes first.
            if (opening is { PreSplitWord: { } rest, HyphenationSuffix: { } secondSuffix })
                TryRestoreHyphenationSplit(opening, rest, secondSuffix);

            if (!TryRestoreHyphenationSplit(prefix, original, suffix))
            {
                // Should not happen (the prefix that just came off keptLine has to still be in its own
                // owner box's word list), but restoring what was removed leaves nothing worse off than
                // declining the whole rewrite would have.
                keptLine.Words.Add(prefix);
                return stopped;
            }

            // One lower than the suffix's own ordinal (what stopped.ResumeWordIndex already names) -
            // the resumed pass re-walks the owner list from scratch, now one entry shorter, so the
            // restored whole word lands exactly where the prefix - not the suffix - was counted.
            //
            // keptLine is exactly the line stopped.ConsecutiveHyphenatedLines counted as the run's most
            // recent member when it closed (hyphenate-limit-lines folds a line's hyphenation state into
            // the running count the moment it closes, before this pass ever reaches the break that lands
            // it here). Un-hyphenating it now breaks that run wherever it stood - a trailing run whose
            // last member no longer ends in a hyphen isn't a shorter run, it's no run at all - so the
            // resumed pass must start back at 0 rather than inherit a count this undo has just made stale.
            return stopped with { ResumeWordIndex = stopped.ResumeWordIndex - 1, ConsecutiveHyphenatedLines = 0 };
        }

        /// <summary>
        /// Restores every emergency <c>overflow-wrap</c> split and every hyphenation split before a fresh, non-resumed layout. A split
        /// is chosen against one line's available measure; carrying it into a later full reflow would turn
        /// that emergency point into an unconditional ordinary wrap opportunity, and a hyphen would stand in the middle of a line.
        /// </summary>
        private static void RestoreWordSplits(CssBox box)
        {
            // A suffix may itself have been split later. Restore from right to left so the deepest
            // prefix/suffix pair is merged before its parent pair; the insertion adjacency checked by
            // TryRestoreOverflowWrapSplit is consequently re-established at every level.
            for (var i = box.Words.Count - 1; i >= 0; i--)
            {
                if (box.Words[i] is CssRectWord { PreSplitWord: { } whole, HyphenationSuffix: { } rest } hyphenated
                    && i + 1 < box.Words.Count && ReferenceEquals(box.Words[i + 1], rest))
                {
                    TryRestoreHyphenationSplit(hyphenated, whole, rest);
                    whole.AwaitsTheNextFragmentainer = false;
                    continue;
                }

                if (box.Words[i] is not CssRectWord
                    {
                        PreOverflowWrapWord: { } original,
                        OverflowWrapSuffix: { } suffix
                    } prefix)
                    continue;

                TryRestoreOverflowWrapSplit(prefix, original, suffix, awaitsNextFragmentainer: false);
            }

            foreach (var child in box.Boxes)
                RestoreWordSplits(child);
        }

        /// <summary>
        /// Undoes a split made for a line that fragmentation discarded, so the resumed fragmentainer can
        /// choose a new point against its own full line measure.
        /// </summary>
        internal static void UndoAbandonedOverflowWrapSplits(CssLineBox discardedLine)
        {
            foreach (var word in discardedLine.Words)
            {
                if (word is CssRectWord
                    {
                        PreOverflowWrapWord: { } original,
                        OverflowWrapSuffix: { } suffix
                    } prefix)
                {
                    TryRestoreOverflowWrapSplit(prefix, original, suffix, awaitsNextFragmentainer: true);
                }
            }
        }

        private static bool TryRestoreOverflowWrapSplit(CssRectWord prefix, CssRectWord original,
            CssRectWord suffix, bool awaitsNextFragmentainer)
        {
            var ownerWords = prefix.OwnerBox.Words;
            var prefixIndex = ownerWords.IndexOf(prefix);
            if (prefixIndex < 0 || prefixIndex + 1 >= ownerWords.Count
                                || !ReferenceEquals(ownerWords[prefixIndex + 1], suffix))
                return false;

            // Split fragments are inserted as one adjacent pair. Removing by index preserves the
            // prefix index used below and refuses to merge unrelated/non-adjacent list entries.
            ownerWords.RemoveAt(prefixIndex + 1);
            ownerWords[prefixIndex] = original;
            if (awaitsNextFragmentainer)
                original.AwaitsTheNextFragmentainer = true;
            return true;
        }

        /// <summary>
        /// Whether the cursor still sits at the beginning of the line it is on - nothing occupying
        /// inline space has been placed on that line yet. This is what
        /// <see href="https://www.w3.org/TR/css-text-3/#white-space-phase-2">css-text-3 phase II</see>
        /// asks before removing a collapsible space sequence.
        /// </summary>
        /// <remarks>
        /// A forced-break word is placed on the line it <i>opens</i> rather than on the one it closes
        /// (see <see cref="FlowBox"/>'s own wrap branch, which stamps the new line's
        /// <see cref="CssLineBox.FollowsForcedBreak"/> from that same word), and it occupies no width,
        /// so a line whose only word so far is one is still at its start - which is the whole point of
        /// this check for the space that follows a <c>&lt;br&gt;</c>.
        /// <see cref="CssLineBox.Rectangles"/> covers what occupies the line without contributing a
        /// word of its own. The case it is here for is the atomic inline-level box (an inline-block
        /// holding block-level content, an inline-table, inline-grid or inline-flex) placed by
        /// <see cref="FlowAtomicBlockContentChild"/>/<see cref="FlowInlineFlexChild"/>: Chromium
        /// renders the space after one, and without this clause it would be dropped as line-leading.
        /// Two other writers reach the dictionary during the flow and are worth knowing about before
        /// changing either: <c>FlowBox</c>'s own "hack for actual width handling" tail (an inline box
        /// whose content came out narrower than its declared <c>Size.Width</c> - which for a plain
        /// inline is 0, so in practice only an inline-level box with a declared width, see #1093) is
        /// the only other one, and <see cref="CssLineBox"/>'s own bookkeeping
        /// (<see cref="CssLineBox.UpdateRectangle"/>/<see cref="CssLineBox.AssignRectanglesToBoxes"/>)
        /// runs only after the flow, so it is never seen here. A float is deliberately not counted:
        /// it is out of flow, and a line that begins beside one begins at the float's edge with its
        /// leading white space removed - measured against Chromium, which agrees to 0.005px.
        /// </remarks>
        /// <summary>
        /// Whether the line holds an atomic inline but no word of its own: the content an atomic inline flows is the atomic inline's, not the line's.
        /// </summary>
        private static bool LineHoldsOnlyAnAtomicInline(CssLineBox line)
        {
            if (!line.Words.TrueForAll(IsEmptyInline)) return false;

            foreach (var box in line.Rectangles.Keys)
            {
                if (DomUtils.IsAtomicInline(box)) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether the line has nothing on it yet that a space could stand after: only empty inlines, if anything. A collapsible space there is at the start of the line and is removed
        /// (css-text-3 §4.1.2), which <see cref="IsAtLineStart"/> cannot say, since an empty inline with edges does take its place on the line.
        /// </summary>
        private static bool HoldsNoContentYet(CssLineBoxCoordinates coordinates)
        {
            if (coordinates.Line.Rectangles.Count > 0) return false;

            var words = coordinates.Line.Words;
            for (var i = words.Count - 1; i >= 0; i--)
            {
                if (!words[i].IsLineBreak && !IsEmptyInline(words[i])) return false;
            }

            return true;
        }

        /// <summary>Whether <paramref name="word"/> only holds the place of an inline box with nothing in it (<see cref="CssRectWord.StandsForAnEmptyInline"/>).</summary>
        private static bool IsEmptyInline(CssRect word) => word is CssRectWord { StandsForAnEmptyInline: true };

        /// <summary>
        /// The last word of <paramref name="line"/> that is not an empty inline: what decides whether the line may end before the next word, since the edges of an inline box add or remove no
        /// place to break (css-text-3 §5.1). <paramref name="space"/> says whether a space stands between the two words although neither has it.
        /// </summary>
        private static CssRect? LastContentWordOf(CssLineBox line, out bool space)
        {
            space = false;
            for (var i = line.Words.Count - 1; i >= 0; i--)
            {
                if (!IsEmptyInline(line.Words[i])) return line.Words[i];

                space |= line.Words[i].PrecededByWordSeparator;
            }

            return null;
        }

        /// <summary>
        /// Takes back the spaces that only empty inlines follow on a line: they end the line, so they are removed (css-text-3 §4.1.2), and the empty inlines stand right after the text.
        /// </summary>
        private static void RemoveSpacesBeforeEmptyInlinesAtTheEnd(CssLineBox line)
        {
            if (line.Words.Count < 2 || !IsEmptyInline(line.Words[^1])) return;

            // A box that stands on the line as a whole after them is content, so the line does not end in them.
            var content = line.Words.FindLastIndex(static word => !IsEmptyInline(word));
            foreach (var (box, rectangle) in line.Rectangles)
            {
                if (IsAtomicLineUnit(line, box) && (content < 0 || rectangle.Left >= line.Words[content].Left)) return;
            }

            if (content < 0) return;

            var back = 0d;
            for (var i = content + 1; i < line.Words.Count; i++)
            {
                var word = line.Words[i];
                if (word.PrecededByWordSeparator)
                {
                    back += word.WordSeparatorStyle?.ActualWordSpacing ?? 0;
                    word.PrecededByWordSeparator = false;
                    word.WordSeparatorStyle = null;
                }

                word.Left -= back;
            }
        }

        private static bool IsAtLineStart(CssLineBoxCoordinates coordinates)
        {
            if (coordinates.Line.Rectangles.Count > 0) return false;

            // Walked back-to-front so the common answer costs one comparison: a line that already
            // holds content ends in it, and this runs once per collapsed space on the line.
            var words = coordinates.Line.Words;
            for (var i = words.Count - 1; i >= 0; i--)
            {
                if (!words[i].IsLineBreak) return false;
            }

            return true;
        }

        private static bool AllowsOverflowWrap(CssRect word) =>
            word is CssRectWord { IsLineBreak: false }
            && word.OwnerBox.OverflowWrap.Value != OverflowWrap.Normal
            && word.OwnerBox.WhiteSpacePermitsWrapping;

        private static bool AllowsOverflowWrapAtBoundary(CssRect? previous, CssRect word) =>
            AllowsOverflowWrap(word) || previous is not null && AllowsOverflowWrap(previous);

        /// <summary>
        /// Whether the boundary before <paramref name="word"/> is an ordinary soft-wrap opportunity.
        /// Inline element boundaries are ignored: adjacent text split only by markup remains one
        /// unbreakable token, while the parser's real whitespace, hyphen, CJK, and break-all boundaries
        /// retain their existing behavior.
        /// </summary>
        /// <remarks>
        /// A forced break is never an opportunity to break <i>again</i>. The marker word's text is a
        /// newline, so it satisfies the <see cref="CssRect.IsSpaces"/> arm below - but it is placed on
        /// the line it <i>opens</i> (see <see cref="IsAtLineStart"/>), so treating it as a boundary put
        /// a soft wrap opportunity at the very start of a line, which
        /// <see href="https://www.w3.org/TR/css-text-3/#line-breaking">css-text-3 §5</see> does not
        /// allow ("a line must not begin ... with a soft wrap opportunity"). Taking it wrapped an
        /// overlong word straight off the line the <c>&lt;br&gt;</c> had just opened, rendering that
        /// line blank - see <c>.claude/invariants/inline-a-forced-break-word-sits-on-the-line-it-opens.md</c>.
        /// </remarks>
        internal static bool HasOrdinaryWrapOpportunityBefore(
            CssRect? previous, CssRect word, bool hasWhitespaceBefore = false,
            int precedingRegionalIndicatorCount = 0, string? precedingGraphemeContext = null)
        {
            if (word.SuppressWrapBefore || previous is null || previous.IsLineBreak || IsEmptyInline(previous))
                return false;

            // A ruby column of vertical text is a word of the line: its base says what may stand apart from it.
            if (previous is CssRectAtomicInline before) previous = EdgeWordOfRubyBase(before.OwnerBox, last: true) ?? previous;
            if (word is CssRectAtomicInline after) word = EdgeWordOfRubyBase(after.OwnerBox, last: false) ?? word;

            if (previous is not CssRectWord previousWord || word is not CssRectWord currentWord)
                return true;

            // Two words cut from the same box's text: the Unicode line breaking algorithm has already said, over the whole text
            // and with word-break applied, whether a line may end between them (a space, a hyphen, an ideograph, a slash ...).
            if (currentWord.UnicodeBreakBefore is { } unicodeBreak && ReferenceEquals(previousWord.OwnerBox, currentWord.OwnerBox))
            {
                return unicodeBreak && IsGraphemeBoundaryBefore(previousWord, currentWord, precedingRegionalIndicatorCount,
                    precedingGraphemeContext);
            }

            if (!IsGraphemeBoundaryBefore(previousWord, currentWord, precedingRegionalIndicatorCount,
                    precedingGraphemeContext))
                return false;

            // Two words of different inline boxes: the Unicode line breaking algorithm decides over the two words together, with the
            // white space the markup collapsed between them put back, so an element boundary neither moves a wrap point nor lets a
            // break through where the algorithm forbids one (`foo<b>bar</b>` stays whole, `<i>abc</i> <b>def</b>` breaks at the space).
            var space = hasWhitespaceBefore || HasInterElementWhitespaceBefore(currentWord) || previousWord.IsSpaces
                || previousWord.HasSpaceAfter || currentWord.HasSpaceBefore;
            return AllowsBreakAcrossBoxes(previousWord, currentWord, space);
        }

        /// <summary>
        /// Whether UAX #14 lets a line end between two words of different inline boxes. The words are analysed as one text, joined by a
        /// space when the markup collapsed white space between them, and the box tailorings (<c>word-break</c>, <c>line-break</c>) of
        /// either box apply: <c>break-all</c>, <c>keep-all</c> and <c>anywhere</c> win over the ordinary rules.
        /// </summary>
        private static bool AllowsBreakAcrossBoxes(CssRectWord previous, CssRectWord current, bool space)
        {
            var previousBox = previous.OwnerBox;
            var currentBox = current.OwnerBox;
            var wordBreak = previousBox.WordBreak.Value == WordBreak.BreakAll || currentBox.WordBreak.Value == WordBreak.BreakAll
                ? WordBreak.BreakAll
                : previousBox.WordBreak.Value == WordBreak.KeepAll || currentBox.WordBreak.Value == WordBreak.KeepAll
                    ? WordBreak.KeepAll
                    : WordBreak.Normal;
            var lineBreak = previousBox.LineBreak.Value == LineBreak.Anywhere ? LineBreak.Anywhere : currentBox.LineBreak.Value;

            var joiner = space && !previous.IsSpaces ? " " : string.Empty;
            var context = string.Concat(previous.Text, joiner, current.Text);
            var seam = previous.Text.Length + joiner.Length;

            // One language for the two words: the one after the seam, which the break before it belongs to.
            var language = currentBox.Language ?? previousBox.Language;
            return seam < context.Length && UnicodeLineBreaks.Find(context, wordBreak, 0, lineBreak, language)[seam] != LineBreakOpportunity.Prohibited;
        }

        internal static bool IsGraphemeBoundaryBefore(
            CssRect? previous, CssRect word, int precedingRegionalIndicatorCount = 0,
            string? precedingGraphemeContext = null)
        {
            if (previous is not CssRectWord previousWord || word is not CssRectWord currentWord)
                return true;

            Rune.DecodeFromUtf16(currentWord.Text.AsSpan(), out var currentRune, out _);
            if (IsRegionalIndicator(currentRune) && precedingRegionalIndicatorCount % 2 != 0)
                return false;

            if (ReferenceEquals(previousWord.OwnerBox, currentWord.OwnerBox)
                && !currentWord.SuppressWrapBefore
                && currentWord.OwnerBox.WordBreak.Value != WordBreak.BreakAll)
                return true;

            var context = string.IsNullOrEmpty(precedingGraphemeContext)
                ? previousWord.Text
                : precedingGraphemeContext;
            // Whether the seam between the two texts is where a grapheme cluster of the two joined starts: the clusters are walked from the start of the joined text
            // until the walk reaches or passes the seam, which needs no list of where they all start.
            var boundary = context.Length;
            var currentText = currentWord.Text;
            if (currentText.Length == 0)
                return false;

            var total = boundary + currentText.Length;
            Span<char> combined = total <= 256 ? stackalloc char[total] : new char[total];
            context.CopyTo(combined);
            currentText.CopyTo(combined[boundary..]);

            var position = 0;
            while (position < boundary)
                position += StringInfo.GetNextTextElementLength(combined[position..]);

            return position == boundary;
        }

        private static bool ProhibitsLineBreakAfter(Rune rune) =>
            Rune.GetUnicodeCategory(rune) is UnicodeCategory.OpenPunctuation
                or UnicodeCategory.InitialQuotePunctuation
            || IsPrefixNumericLineBreakCharacter(rune);

        private static bool ProhibitsLineBreakBefore(Rune rune) =>
            Rune.GetUnicodeCategory(rune) is UnicodeCategory.ClosePunctuation
                or UnicodeCategory.FinalQuotePunctuation
            || rune.Value is '!' or ',' or '.' or '/' or ':' or ';' or '?'
            || IsPostfixNumericLineBreakCharacter(rune);

        private static bool IsPrefixNumericLineBreakCharacter(Rune rune) => rune.Value switch
        {
            0x0024 or 0x002B or 0x005C or >= 0x00A3 and <= 0x00A5 or 0x00B1 or 0x058F
                or >= 0x07FE and <= 0x07FF or 0x09FB or 0x0AF1 or 0x0BF9 or 0x0E3F or 0x17DB
                or >= 0x20A0 and <= 0x20A6 or >= 0x20A8 and <= 0x20B5
                or >= 0x20B7 and <= 0x20BA or >= 0x20BC and <= 0x20BD or 0x20BF
                or >= 0x20C1 and <= 0x20CF or 0x2116 or >= 0x2212 and <= 0x2213
                or 0xFE69 or 0xFF04 or 0xFFE1 or >= 0xFFE5 and <= 0xFFE6 or 0x1E2FF => true,
            _ => false
        };

        private static bool IsPostfixNumericLineBreakCharacter(Rune rune) => rune.Value switch
        {
            0x0025 or 0x00A2 or 0x00B0 or >= 0x0609 and <= 0x060B or 0x066A
                or >= 0x09F2 and <= 0x09F3 or 0x09F9 or 0x0D79 or >= 0x2030 and <= 0x2037
                or 0x2057 or 0x20A7 or 0x20B6 or 0x20BB or 0x20BE or 0x20C0 or 0x2103
                or 0x2109 or 0xA838 or 0xFDFC or 0xFE6A or 0xFF05 or 0xFFE0
                or >= 0x11FDD and <= 0x11FE0 or 0x1ECAC or 0x1ECB0 => true,
            _ => false
        };

        internal static bool IsRegionalIndicator(Rune rune) => rune.Value is >= 0x1F1E6 and <= 0x1F1FF;

        internal static int UpdateTrailingRegionalIndicatorCount(int precedingCount, ReadOnlySpan<char> text)
        {
            var count = 0;
            while (!text.IsEmpty
                && Rune.DecodeLastFromUtf16(text, out var rune, out var charsConsumed) == OperationStatus.Done
                && IsRegionalIndicator(rune))
            {
                count++;
                text = text[..^charsConsumed];
            }

            return text.IsEmpty ? precedingCount + count : count;
        }

        private static readonly string[] AsciiStrings = [.. Enumerable.Range(0, 128).Select(c => ((char)c).ToString())];

        internal static string UpdateTrailingGraphemeContext(string precedingContext, string text)
        {
            // Run for every word: plain ASCII after an ASCII (or no) context is the overwhelming case, and there every character is its
            // own grapheme cluster (CR LF, the one pair that is not, is left to the general path), so the last cluster is the last
            // character. Spares the concatenation, the boundary array and the substring.
            if (text.Length > 0 && precedingContext.Length <= 1 && IsAsciiWithoutLineBreak(text) && IsAsciiWithoutLineBreak(precedingContext))
                return AsciiStrings[text[^1]];

            var combined = string.Concat(precedingContext, text);
            if (combined.Length == 0)
                return string.Empty;

            var boundaries = StringInfo.ParseCombiningCharacters(combined);
            return combined[boundaries[^1]..];
        }

        private static bool IsAsciiWithoutLineBreak(string text)
        {
            foreach (var c in text)
            {
                if (c >= 0x80 || c is '\r' or '\n') return false;
            }

            return true;
        }

        private static (int RegionalIndicatorCount, string GraphemeContext) UpdateTrailingTextState(
            CssRect word, int regionalIndicatorCount, string graphemeContext)
        {
            if (IsEmptyInline(word)) return (regionalIndicatorCount, graphemeContext);

            if (word is not CssRectWord textWord || string.IsNullOrEmpty(textWord.Text))
                return (0, string.Empty);

            regionalIndicatorCount = UpdateTrailingRegionalIndicatorCount(
                regionalIndicatorCount, textWord.Text.AsSpan());
            graphemeContext = UpdateTrailingGraphemeContext(graphemeContext, textWord.Text);
            return (regionalIndicatorCount, graphemeContext);
        }

        /// <summary>
        /// Whether the text before <paramref name="word"/> ends in collapsible inter-element whitespace. An inline box that contributes nothing
        /// (an empty <c>&lt;span&gt;</c>) neither holds that whitespace nor removes it - inline box boundaries add or remove no wrap opportunity
        /// (CSS Text 3 section 5.5) - so the search steps back over it to the box before.
        /// </summary>
        private static bool HasInterElementWhitespaceBefore(CssRectWord word)
        {
            for (var predecessor = DomUtils.PrecedingBoxAcrossFirstChildChain(word.OwnerBox);
                 predecessor is not null;
                 predecessor = DomUtils.PrecedingBoxAcrossFirstChildChain(predecessor))
            {
                if (EndsWithCollapsibleWhitespace(predecessor)) return true;
                if (!ContributesNothing(predecessor)) return false;
            }

            return false;
        }

        /// <summary>Whether <paramref name="box"/> is a plain inline box with no text, words or atomic content anywhere inside it.</summary>
        private static bool ContributesNothing(CssBox box)
        {
            if (box.DerivedStyle.ActualDisplay != Keywords.Inline || !string.IsNullOrEmpty(box.Text) || box.Words.Count > 0)
                return false;

            foreach (var child in box.Boxes)
            {
                if (!ContributesNothing(child)) return false;
            }

            return true;
        }

        /// <summary>
        /// Whether <paramref name="box"/> ends in collapsible inter-element whitespace, descending to the
        /// last text-bearing leaf rather than reading <see cref="CssBox.Text"/> off <paramref name="box"/>
        /// itself - a structural container's own Text is always null, since its content lives in its
        /// children. Reading only the immediate predecessor's Text hides whitespace nested inside a
        /// non-leaf inline sibling (<c>&lt;span&gt;A&lt;/span&gt;&lt;b&gt;&lt;i&gt; &lt;/i&gt;&lt;/b&gt;&lt;span&gt;B&lt;/span&gt;</c>),
        /// welding the text on either side into one unbreakable token. Mirrors the same descent the
        /// regional-indicator parity walk in <see cref="CssBox"/> makes for the same reason.
        /// </summary>
        private static bool EndsWithCollapsibleWhitespace(CssBox box)
        {
            for (var i = box.Boxes.Count - 1; i >= 0; i--)
            {
                var child = box.Boxes[i];
                if (EndsWithCollapsibleWhitespace(child))
                    return true;

                // Real content between that whitespace and this boundary ends the search; a child that
                // contributed nothing at all (an empty inline) is skipped over to the one before it.
                if (child.Text is not null || child.Words.Count > 0)
                    return false;
            }

            return box.Boxes.Count == 0
                && box.Text is { } text
                && HtmlUtils.IsNullOrCollapsibleWhitespace(text);
        }

        /// <summary>
        /// Splits an overflowing word at the last extended-grapheme-cluster boundary whose prefix fits.
        /// No hyphen is inserted. The search is logarithmic so a pathological URL does not turn line
        /// layout into a quadratic sequence of successively shorter shaping calls.
        /// </summary>
        private static bool TryOverflowWrapWord(Canvas g, CssRect word, double availableWidth,
            out CssRectWord? prefix, out CssRectWord? suffix)
        {
            prefix = null;
            suffix = null;

            if (!AllowsOverflowWrap(word) || word is not CssRectWord rectWord || availableWidth <= 0)
                return false;

            var boundaries = StringInfo.ParseCombiningCharacters(rectWord.PreMirrorText);
            if (boundaries.Length < 2) return false;

            var low = 1;
            var high = boundaries.Length - 1;
            var bestBreak = -1;

            while (low <= high)
            {
                var middle = low + ((high - low) / 2);
                var breakAt = boundaries[middle];
                var trial = rectWord.SliceForOverflowWrapMeasurement(0, breakAt);
                var trialWidth = MeasureOverflowWrapWord(g, trial);

                if (trialWidth <= availableWidth)
                {
                    bestBreak = breakAt;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            if (bestBreak <= 0) return false;

            (prefix, suffix) = rectWord.SplitForOverflowWrap(bestBreak);
            MeasureOverflowWrapWord(g, prefix);
            MeasureOverflowWrapWord(g, suffix);
            return true;
        }

        private static double MeasureOverflowWrapWord(Canvas g, CssRectWord word)
        {
            var styleSource = word.FirstLineStyle ?? word.OwnerBox;
            var font = CssBox.ResolveWordFont(word, styleSource);
            var text = word.FirstLineText ?? word.Text;
            var features = styleSource.ResolveWordShapingFeatures(word);
            var width = g.MeasureString(text, font, features).Width;

            if (styleSource.ActualLetterSpacing != 0)
                width += g.CountShapedGlyphs(text, font, features) * styleSource.ActualLetterSpacing;

            word.Width = width;
            word.Height = styleSource.ActualFont.Height;
            return width;
        }

        /// <summary>
        /// The width of the first and of the widest part <paramref name="word"/> can be hyphenated into, each with its hyphen: both the word's own width where it cannot be.
        /// Every hyphenation point is a place a line may end (css-text-3 section 5.3), so the narrowest a box can be is the widest part.
        /// </summary>
        internal static (double First, double Widest) MeasureHyphenatedParts(Canvas g, CssRectWord word)
        {
            var text = word.Text;
            if (string.IsNullOrEmpty(text) || word.HyphenationCandidates is not { Count: > 0 } candidates || word.SuppressWrapBefore || !word.OwnerBox.WhiteSpacePermitsWrapping)
                return (word.Width, word.Width);

            HyphenateLimitCharsGrammar.TryParse(word.OwnerBox.HyphenateLimitChars, out var wordMin, out var beforeMin, out var afterMin);
            if (word.HyphenationPrefix is not null) wordMin = beforeMin = null;
            if (text.Length < (wordMin ?? 0)) return (word.Width, word.Width);

            var hyphen = ResolveHyphenateCharacter(word.OwnerBox);
            double first = 0, widest = 0;
            var start = 0;

            foreach (var candidate in candidates)
            {
                if (candidate <= start || candidate >= text.Length || candidate < (beforeMin ?? 0) || text.Length - candidate < (afterMin ?? 0)) continue;

                var part = MeasurePart(text[start..candidate] + hyphen);
                if (start == 0) first = part;
                widest = Math.Max(widest, part);
                start = candidate;
            }

            if (start == 0) return (word.Width, word.Width);

            return (first, Math.Max(widest, MeasurePart(text[start..])));

            double MeasurePart(string part) => MeasureOverflowWrapWord(g, new CssRectWord(word.OwnerBox, part, false, false)
            {
                BidiLevel = word.BidiLevel,
                FirstLineStyle = word.FirstLineStyle,
                FontSizeScale = word.FontSizeScale,
                ScaledFontKind = word.ScaledFontKind
            });
        }

        /// <summary>Measures <c>overflow-wrap:anywhere</c>'s min-content contribution for one word.</summary>
        internal static double MeasureOverflowWrapMinWidth(Canvas g, CssRectWord word)
        {
            var text = word.PreMirrorText;
            var boundaries = StringInfo.ParseCombiningCharacters(text);
            var widest = 0d;

            for (var i = 0; i < boundaries.Length; i++)
            {
                var start = boundaries[i];
                var end = i + 1 < boundaries.Length ? boundaries[i + 1] : text.Length;
                var cluster = word.SliceForOverflowWrapMeasurement(start, end - start);
                widest = Math.Max(widest, MeasureOverflowWrapWord(g, cluster));
            }

            return widest;
        }

        /// <summary>
        /// <c>hyphenate-limit-lines</c> (CSS Text 4 §6.3.5): whether the line about to be built is still
        /// allowed to end in a hyphen, given how many immediately preceding lines already did.
        /// </summary>
        private static bool IsWithinHyphenateLimitLines(CssBox blockBox, int consecutiveHyphenatedLines)
        {
            var limit = blockBox.HyphenateLimitLines.Value;
            return !limit.IsValue || consecutiveHyphenatedLines < limit.Value!.Value;
        }

        /// <summary>
        /// <c>hyphenate-limit-zone</c> (CSS Text 4 §6.3.3): whether the space this line would otherwise
        /// leave unfilled - <paramref name="availableWidth"/>, the same remaining width the hyphenation
        /// attempt itself measures a candidate prefix against - is worth spending a hyphen to reclaim.
        /// The initial value 0 makes this always true, preserving the engine's pre-existing behavior of
        /// attempting a hyphenated break whenever there is a candidate and any overflow at all.
        /// </summary>
        private static bool IsWithinHyphenateLimitZone(CssBox blockBox, double availableWidth, double lineBoxLength)
        {
            var declared = blockBox.HyphenateLimitZone;
            if (string.IsNullOrEmpty(declared) || declared == "0") return true;

            var zone = CssValueParser.ParseLength(declared, lineBoxLength, blockBox);
            return availableWidth > zone;
        }

        /// <summary>
        /// Tries to split <paramref name="word"/> at the widest of its precomputed
        /// <see cref="CssRect.HyphenationCandidates"/> (set by <see cref="CssBox.ParseToWords"/> — either
        /// an explicit soft hyphen position or an automatic <c>Hyphenator</c> suggestion) whose
        /// hyphenated prefix (with a trailing <c>hyphenate-character</c> glyph, actually measured) still
        /// fits in <paramref name="availableWidth"/> and satisfies <c>hyphenate-limit-chars</c>'s word/
        /// before/after minimums. Candidates are tried from the last (rightmost, keeping the most text on
        /// the current line) to the first, so the result is the longest prefix that fits — not just the
        /// first candidate found. Returns false (leaving <paramref name="prefix"/>/<paramref name="suffix"/>
        /// null) if no candidate fits, in which case the caller falls back to wrapping the whole word as
        /// before.
        /// </summary>
        /// <param name="g">Measures the parts.</param>
        /// <param name="b">The box the word is in.</param>
        /// <param name="word">The word that does not fit.</param>
        /// <param name="availableWidth">The room on the line.</param>
        /// <param name="opensLine">Nothing is on the line before the word, so there is no better place for it: where no part fits, the word ends at its first hyphenation point.</param>
        /// <param name="prefix">The part that stays, with its hyphen.</param>
        /// <param name="suffix">The part for the next line.</param>
        private static bool TryHyphenateWord(Canvas g, CssBox b, CssRect word, double availableWidth, bool opensLine, out CssRectWord? prefix, out CssRectWord? suffix)
        {
            prefix = null;
            suffix = null;

            var text = word.Text;
            var candidates = word.HyphenationCandidates;
            if (string.IsNullOrEmpty(text) || candidates is not { Count: > 0 })
                return false;

            // The bool result is intentionally unchecked: on a genuinely malformed stored value (never
            // produced by the validated cascade) TryParse already resets all three out params to null -
            // "no constraint", the same safe default as an explicit "auto" - so there is no distinct
            // failure behavior to branch on.
            HyphenateLimitCharsGrammar.TryParse(b.HyphenateLimitChars, out var wordMin, out var beforeMin, out var afterMin);

            // The rest of a word that has a hyphen already is not a word of its own: the whole one was long enough, and what is on the line before counts as before.
            if ((word as CssRectWord)?.HyphenationPrefix is not null) wordMin = beforeMin = null;

            if (wordMin.HasValue && text.Length < wordMin.Value)
                return false;

            var hyphenCharacter = ResolveHyphenateCharacter(b);
            var first = 0;
            while (first < candidates.Count && !MayBreakAt(candidates[first])) first++;

            bool MayBreakAt(int breakAt) =>
                breakAt > 0 && breakAt < text.Length
                && (!beforeMin.HasValue || breakAt >= beforeMin.Value)
                && (!afterMin.HasValue || text.Length - breakAt >= afterMin.Value);

            for (var i = candidates.Count - 1; i >= first; i--)
            {
                var breakAt = candidates[i];
                if (!MayBreakAt(breakAt)) continue;

                // Both parts are drawn as the word was: on the first line in the style of a ::first-line rule, at the size of its small capitals. The
                // second part goes to the next line, where the words of the first line that did not stay on it are given back their own style.
                prefix = new CssRectWord(b, text[..breakAt] + hyphenCharacter, word.HasSpaceBefore, false)
                {
                    BidiLevel = word.BidiLevel,
                    SeparatorLevel = word.SeparatorLevel,
                    UnicodeBreakBefore = word.UnicodeBreakBefore,
                    FirstLineStyle = word.FirstLineStyle,
                    FirstLineText = word.FirstLineText is { } drawn && drawn.Length == text.Length ? drawn[..breakAt] + hyphenCharacter : null,
                    FontSizeScale = word.FontSizeScale,
                    ScaledFontKind = word.ScaledFontKind
                };
                if (MeasureOverflowWrapWord(g, prefix) > availableWidth && !(opensLine && i == first)) continue;

                suffix = new CssRectWord(b, text[breakAt..], false, word.HasSpaceAfter)
                {
                    BidiLevel = word.BidiLevel,
                    FirstLineStyle = word.FirstLineStyle,
                    FontSizeScale = word.FontSizeScale,
                    ScaledFontKind = word.ScaledFontKind,
                    // The split itself is the break opportunity: re-running UAX #14 over prefix+suffix only allows
                    // it when the hyphenate-character happens to be a break class (HY), not for "→" or "".
                    UnicodeBreakBefore = true,
                    // The rest may be longer than the next line too.
                    HyphenationCandidates = i + 1 < candidates.Count ? [.. candidates.Skip(i + 1).Select(candidate => candidate - breakAt)] : null
                };
                if (word is CssRectWord { BeforeFirstLineCaps: not null })
                {
                    prefix.BeforeFirstLineCaps = prefix;
                    suffix.BeforeFirstLineCaps = suffix;
                }
                MeasureOverflowWrapWord(g, suffix);

                // Recorded so a discarded fragmentainer line can undo this split rather than carry it
                // into the resumed pass unchanged - see CssRectWord.HyphenationSuffix.
                prefix.PreSplitWord = word;
                prefix.HyphenationSuffix = suffix;
                prefix.HyphenationPrefix = (word as CssRectWord)?.HyphenationPrefix;
                suffix.HyphenationPrefix = prefix;

                return true;
            }

            prefix = null;
            return false;
        }

        /// <summary>
        /// CSS Overflow 4 §block-ellipsis/§max-lines (the module <c>line-clamp</c> itself now lives in -
        /// CSS Overflow 3 explicitly defers it): once <paramref name="blockBox"/> has already produced as
        /// many lines as its declared limit, this appends a generated ellipsis word to the line currently
        /// being built (the last one that will ever be visible) and reports that the whole block's
        /// content is done - permanently, not merely paused for a later fragmentainer pass. The ellipsis
        /// text itself is <see cref="StyleCarrier.BlockEllipsis"/> (default <c>"…"</c> when unset/<c>auto</c>);
        /// when it is <c>none</c> (stored as <c>""</c>), the block still stops here but no ellipsis word is
        /// generated at all - see the short-circuit below. Returns false (leaving
        /// <paramref name="coordinates"/> untouched) when <c>line-clamp</c> is <c>none</c>, the limit
        /// hasn't been reached yet, or the line has no content of its own to attach the ellipsis to (an
        /// emergency case - see the empty-line guard below - deliberately left to wrap normally rather
        /// than emit a blank clamped line).
        /// </summary>
        /// <remarks>
        /// Word-granularity, not character-granularity: this pops whole trailing words until the
        /// ellipsis fits rather than splitting the last one character-by-character the way
        /// <c>text-overflow</c>'s paint-time truncation does (<c>FragmentPainter.TextOverflow.cs</c>) -
        /// and, per spec, this is the *specified* behavior (§block-ellipsis places the ellipsis "after
        /// the last soft wrap opportunity that would still allow the entire block overflow ellipsis to
        /// fit"), not a simplification of it. The floor below - never popping the line's last remaining
        /// word - is what §block-ellipsis's own fallback covers: when no soft wrap opportunity leaves
        /// room, the ellipsis overflows the line rather than the line losing real content it would
        /// otherwise have kept.
        ///
        /// The ellipsis is measured and painted using whichever real word survives as the line's own
        /// last word once popping is done, resolved fresh here rather than reused from before popping
        /// started (a popped word's own owner is no longer part of the line at all). Spec (§block-ellipsis)
        /// wants it "wrapped in an anonymous inline box... as a direct child of the block container"
        /// instead - a real, separate anonymous inline this engine does not synthesize - so an ellipsis
        /// following a specially-styled trailing span (a colored/bordered run of text, say) can still
        /// visually pick up that span's own decorations; see the accepted-gap note.
        /// </remarks>
        private static bool TryApplyLineClamp(Canvas g, CssBox blockBox, CssLineBoxCoordinates coordinates,
            double actualLimitRight, double rightSpacing, double clonedTrailing)
        {
            if (blockBox.LineClamp.Value is not { IsValue: true, Value: { } limit }) return false;
            if (blockBox.LineBoxes.Count < limit) return false;
            if (coordinates.Line.Words.Count == 0) return false;

            // block-ellipsis: none (CSS Overflow 4) - the block still stops at its line limit, but with
            // no ellipsis marker at all, so there is nothing to pop room for or append; the already-placed
            // words on the last visible line are left exactly as they are.
            if (string.Equals(blockBox.BlockEllipsis, Keywords.None, StringComparison.OrdinalIgnoreCase)) return true;

            var fitLimit = actualLimitRight - rightSpacing - clonedTrailing;

            // Pop trailing words - whole words, not characters, see this method's own remarks - until
            // the ellipsis (sized against whichever word is currently last) fits in the line's own
            // available width, or only one word (which must stay, so the line keeps real content instead
            // of losing all of it - see this method's own remarks) remains. A popped word has to come out
            // of its OWNER box's own Words list too, not just this line's - FragmentEmitter walks
            // CssBox.Words directly (see the ellipsis word's own comment below), so a word only removed
            // from the line's bookkeeping would still carry its original, already-assigned position there
            // and would still paint, landing underneath/beside the ellipsis instead of actually being
            // replaced by it. Each removal is recorded on blockBox so a fresh layout pass over the same
            // tree can put it back first - see LineClampPoppedWords.
            // block-ellipsis's raw declared text is stored as-is (still carrying its quotes, same
            // convention as hyphenate-character - see the property's own css-properties.json comment);
            // re-parsed here into the actual ellipsis text. "auto" (the default) and any other bare
            // keyword fail TryParseSingleString (it only accepts a genuine quoted <string> token), which
            // is exactly the fallback to the spec's own UA-default ellipsis this needs.
            var ellipsisText = CssValueParser.TryParseSingleString(blockBox.BlockEllipsis, out var customEllipsisText)
                ? customEllipsisText
                : "…";
            CssRect last;
            CssBox styleSource;
            double ellipsisWidth;
            while (true)
            {
                last = coordinates.Line.Words[^1];
                styleSource = last.OwnerBox;
                ellipsisWidth = g.MeasureString(ellipsisText, styleSource.ActualFont, styleSource.ActualTextShapingFeatures).Width;

                if (coordinates.Line.Words.Count <= 1 || last.Right + ellipsisWidth <= fitLimit)
                    break;

                coordinates.Line.Words.RemoveAt(coordinates.Line.Words.Count - 1);

                var ownerIndex = styleSource.Words.IndexOf(last);
                styleSource.Words.RemoveAt(ownerIndex);

                (blockBox.LineClampPoppedWords ??= []).Add((styleSource, ownerIndex, last));
            }

            var x = last.Right;
            var ellipsisWord = new CssRectWord(styleSource, ellipsisText, hasSpaceBefore: false, hasSpaceAfter: false)
            {
                Width = ellipsisWidth,
                Height = styleSource.ActualFont.Height,
                Left = x,
                Top = coordinates.CurrentY
            };

            // Fragment emission (FragmentEmitter.BuildDraft) walks a box's own CssBox.Words - not the
            // per-line CssLineBox.Words ReportExistanceOf below adds to - to decide what actually reaches
            // the fragment tree paint reads from, so the generated word needs a real home in both lists:
            // owner.Words is what makes it exist as far as painting is concerned, and the line's own list
            // is what makes WordsOf/BubbleRectangles fold it into the owner's line-local rectangle.
            // styleSource must be a box that can legitimately hold words at all - never blockBox itself
            // when it has child boxes of its own (CssLayoutEngine.FlowBox silently skips a box's own
            // Words whenever it also has Boxes - see the dom-a-box-must-never-hold-both-its-own-words-and-
            // child-boxes invariant) - which is exactly why this is the surviving real word's own owner,
            // not blockBox.
            styleSource.Words.Add(ellipsisWord);
            blockBox.LineClampEllipsisWord = (styleSource, ellipsisWord);
            coordinates.Line.ReportExistanceOf(ellipsisWord);

            // An auto-width block sizes itself from MaxRight (see CreateLineBoxes below); the ordinary
            // per-word placement loop is what normally advances it; the ellipsis is generated after that
            // loop already ran for this line; without this, an auto-width clamped block would come out
            // exactly the popped content's width narrower than what it actually paints.
            coordinates.MaxRight = Math.Max(coordinates.MaxRight, x + ellipsisWidth);

            return true;
        }

        /// <summary>
        /// Undoes every mutation <see cref="TryApplyLineClamp"/> made to <paramref name="box"/>'s (and its
        /// popped words' owners') <see cref="CssBox.Words"/> lists, before a fresh (non-resumed) layout
        /// pass lays <paramref name="box"/> out again. Mirrors <see cref="RestoreWordSplits"/> for
        /// the same reason: <see cref="CssBox.Words"/> is mutated in place and never rebuilt from scratch
        /// between passes, so a clamp decision made on an earlier pass would otherwise compound (a second
        /// pass sees an already-shortened word list and appends a second ellipsis, a third sees that
        /// result and appends a third, ...) instead of being re-derived fresh each time.
        /// </summary>
        private static void RestoreLineClampMutations(CssBox box)
        {
            if (box.LineClampEllipsisWord is { } ellipsis)
            {
                ellipsis.Owner.Words.Remove(ellipsis.Word);
                box.LineClampEllipsisWord = null;
            }

            // Reinserted in reverse removal order (last popped, first restored) - TryApplyLineClamp always
            // pops from the tail of a growing gap, so undoing in that same LIFO order is what lands every
            // word back at the index it actually occupied before any of them were removed.
            if (box.LineClampPoppedWords is { } popped)
            {
                for (var i = popped.Count - 1; i >= 0; i--)
                {
                    var (owner, index, word) = popped[i];
                    owner.Words.Insert(Math.Min(index, owner.Words.Count), word);
                }

                box.LineClampPoppedWords = null;
            }
        }

        /// <summary>
        /// Resolves <c>hyphenate-character</c> (CSS Text 4 §6.3.1) to the literal glyph(s)
        /// <see cref="TryHyphenateWord"/> appends to a hyphenated prefix. <c>b.HyphenateCharacter</c>
        /// stores the raw CSS-OM serialization of the declared value (the <c>list-style-type</c> <c>&lt;string&gt;</c>
        /// convention — a string value still carries its quotes), so <c>auto</c> is the literal text
        /// "auto" here, not a resolved character. There is no per-script "typographic convention" table
        /// behind <c>auto</c> — it always resolves to the U+002D HYPHEN-MINUS this engine has always
        /// hardcoded (see the accepted-gaps note); an explicit empty string is honored as specified
        /// (CSS Text 4 §6.3.1's note), breaking the line with no visible hyphen glyph at all.
        /// </summary>
        private static string ResolveHyphenateCharacter(CssBox b)
        {
            var declared = b.HyphenateCharacter;
            if (string.IsNullOrEmpty(declared) || declared.Equals(Keywords.Auto, StringComparison.OrdinalIgnoreCase))
                return "-";

            // GetFontFaceFamilyName is the existing "unwrap a stored CSS-OM <string> literal" helper
            // (the same list-style-type/font-family convention this property's own storage follows) -
            // its only possible no-match fallback here is Auto, already handled above, since Layer A
            // validation guarantees HyphenateCharacter is always either "auto" or a real string token.
            return CssValueParser.GetFontFaceFamilyName(declared);
        }

        /// <summary>
        /// CSS2.1 §8.1 box model: an atomic inline-level box's content is laid out inside its
        /// padding box, so its flowed words must sit border+padding-top BELOW the box's top
        /// edge. <see cref="FlowBox"/>'s per-child loop now applies that inset by pre-shifting
        /// <c>coordinates.CurrentY</c> before b's content is flowed (issue #333), so by the time
        /// this runs every word b has flowed already sits at its correct final <see cref="CssRect.Top"/> -
        /// what remains is purely bookkeeping. Without growing <see cref="CssLineBoxCoordinates.MaxBottom"/>
        /// by the bottom inset, <see cref="CssLineBox.UpdateRectangle"/>'s padding expansion would close
        /// the box's background/border rect at the last word's own bottom rather than below it (a
        /// button's label would hug its bottom border). Plain <c>display: inline</c> boxes are excluded
        /// per §10.8.1 by the caller (their vertical padding paints without taking vertical space, which
        /// the existing rect expansion alone already models correctly) - <paramref name="bottomInset"/>
        /// is precomputed as 0 for them. An absolutely/fixed-positioned box still gets its own insets
        /// (its content sits inside its own padding box regardless) but never grows the in-flow
        /// <see cref="CssLineBoxCoordinates.MaxBottom"/> - out-of-flow boxes must not affect ancestor flow
        /// height (CSS2.1 §9.6).
        /// </summary>
        /// <param name="b">the just-flowed inline-level box</param>
        /// <param name="coordinates">the current line coordinates</param>
        /// <param name="bottomInset">b's own border-bottom+padding-bottom, precomputed by the caller (0
        /// when b is not an atomic inline-level box)</param>
        /// <param name="blockBox">the block container whose line b was flowed in</param>
        /// <param name="pixelsPerPoint">the layout scale, for the inset's conversion</param>
        private static void ApplyAtomicInlineVerticalInsets(CssBox b, CssLineBoxCoordinates coordinates, double bottomInset, CssBox blockBox, double pixelsPerPoint)
        {
            if (bottomInset <= 0 || b.Position.Value is PositionMode.Absolute or PositionMode.Fixed)
                return;

            var maxWordBottom = MaxFlowedWordBottom(b);

            if (maxWordBottom > double.MinValue)
            {
                coordinates.MaxBottom = Math.Max(coordinates.MaxBottom, maxWordBottom + bottomInset);
            }

            GrowLineBelowBaselineForAtomicInset(b, coordinates, bottomInset, blockBox, pixelsPerPoint);
        }

        /// <summary>
        /// An atomic inline whose content is one line sits on the baseline of that line, so everything under the baseline in its margin box -
        /// the descent of its last line and its bottom padding, border and margin - belongs to the line box's extent below the baseline
        /// (CSS 2.1 section 10.8.1). <see cref="CssLayoutEngine.CommitLineExtent"/> sized the line from the words' own strut alone, which left a deep
        /// bottom padding hanging out of the line.
        /// </summary>
        private static void GrowLineBelowBaselineForAtomicInset(CssBox b, CssLineBoxCoordinates coordinates, double bottomInset, CssBox blockBox, double pixelsPerPoint)
        {
            var line = coordinates.Line;
            if (line.BaselineAlignedExtent is not { } held || !TryLastWordOnOneLine(b, out var lastWord)) return;

            var below = LineBoxContributionOf(lastWord, blockBox, pixelsPerPoint, reserveDoubleOverlineReach: false).BelowBaseline + bottomInset;
            if (below > held.BelowBaseline) CommitLineExtent(coordinates, held with { BelowBaseline = below });
        }

        /// <summary>The last word flowed inside <paramref name="box"/>, when all of its words share one top (it is a single line).</summary>
        private static bool TryLastWordOnOneLine(CssBox box, out CssRect lastWord)
        {
            CssRect? last = null;
            double? top = null;
            var single = true;

            void Visit(CssBox x)
            {
                foreach (var w in x.Words)
                {
                    if (top is { } t && Math.Abs(t - w.Top) > 0.01) single = false;
                    top ??= w.Top;
                    last = w;
                }

                foreach (var c in x.Boxes) Visit(c);
            }

            Visit(box);
            lastWord = last!;
            return single && last is not null;
        }

        /// <summary>
        /// The deepest bottom edge among every word already flowed inside <paramref name="box"/>'s
        /// subtree, or <see cref="double.MinValue"/> when it holds none. A read-only walk - unlike the
        /// shifting/relocating walk it replaced (issue #333), every word already sits at its correct
        /// <see cref="CssRect.Top"/> by the time <see cref="ApplyAtomicInlineVerticalInsets"/> runs.
        /// </summary>
        private static double MaxFlowedWordBottom(CssBox box)
        {
            var maxBottom = double.MinValue;

            foreach (var word in box.Words)
            {
                maxBottom = Math.Max(maxBottom, word.Bottom);
            }

            foreach (var child in box.Boxes)
            {
                maxBottom = Math.Max(maxBottom, MaxFlowedWordBottom(child));
            }

            return maxBottom;
        }

        /// <summary>
        /// Whether <paramref name="box"/> is the first of <see cref="CssBox.Boxes"/> on its own parent -
        /// i.e. its parent's content genuinely begins with it. Shared by the wrap branch in
        /// <see cref="FlowBox"/> (which corrects an inline ancestor chain's stale
        /// <see cref="CssBox.FirstHostingLineBox"/> when this box's own first word wraps to a new line)
        /// and, historically, <see cref="BubbleRectangles"/>'s own compensation for the same case.
        /// </summary>
        private static bool IsFirstChildOfItsParent(CssBox box)
        {
            if (box.ParentBox is not { } parent) return false;

            // A tag-less inline box holding no words and nothing else (what the collapsed white space of the markup around an element can leave) is in front of
            // the box without being content, so it does not stop the parent's content from beginning with it.
            foreach (var sibling in parent.Boxes)
            {
                if (ReferenceEquals(sibling, box)) return true;
                if (sibling.HtmlTag is not null || sibling.Words.Count > 0 || sibling.Boxes.Count > 0) return false;
            }

            return false;
        }

        /// <summary>
        /// Widens each atomic inline-level box on <paramref name="line"/> from the rectangle its own
        /// content just bubbled up to the used width
        /// <see href="https://www.w3.org/TR/CSS22/visudet.html#inlineblock-width">CSS 2.1 §10.3.9</see>
        /// gives it — the declared <c>width</c> <see cref="ResolveAtomicInlineDeclaredWidth"/> assigned,
        /// which is wider than the content whenever the content does not fill it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Runs here, after <see cref="BubbleRectangles"/>, rather than where the width is reserved on the
        /// line (<see cref="FinalizeFlowBoxExit"/>), for two reasons. The rectangle does not exist yet at
        /// that point — the words state it here — so stating one there would mean <i>merging</i> a
        /// separately-derived block-axis extent into it, and the flow knows nothing about where the box's
        /// content finally settles vertically; and the rectangle's own left edge is already correct here,
        /// having been through <c>text-align</c>'s per-line shift and
        /// <see cref="CssLineBox.UpdateRectangle"/>'s leading-spacing step-back. Anchoring on it keeps this
        /// a purely inline-axis correction.
        /// </para>
        /// <para>
        /// Only for a box that both opened and closed on this line: <see cref="CssLineBox.UpdateRectangle"/>
        /// folds a box's leading and trailing border and padding into its rectangle only on those lines, so
        /// on any other line the rectangle is a slice whose width the box's own used width does not
        /// describe. An atomic inline is not supposed to have more than one in the first place, but on this
        /// path its inline content is flowed into the surrounding block's own line boxes and so can wrap.
        /// </para>
        /// </remarks>
        private static void WidenAtomicInlineRectangles(CssLineBox line)
        {
            // Gathered before anything is written, and gathered into a list allocated only once there is
            // something to put in it: this runs for every line of every document, and the overwhelming
            // majority hold no atomic inline at all.
            List<CssBox>? widening = null;

            foreach (var (box, rect) in line.Rectangles)
            {
                if (!IsWhollyHostedOnLine(box, line)) continue;

                // Only ever forward: content wider than the declared width overflows rather than being
                // pulled back to it, which is what `overflow: visible` means.
                if (box.ActualBoxSizingWidth <= rect.Width) continue;

                (widening ??= []).Add(box);
            }

            if (widening is null) return;

            foreach (var box in widening)
            {
                var rect = line.Rectangles[box];
                line.Rectangles[box] = new Rect(rect.X, rect.Y, box.ActualBoxSizingWidth, rect.Height);
            }
        }

        /// <summary>
        /// Whether <paramref name="box"/> is an atomic inline-level box wholly hosted on
        /// <paramref name="line"/> — the one line it both opened and closed on, per
        /// <see cref="CssBox.FirstHostingLineBox"/>/<see cref="CssBox.LastHostingLineBox"/> — which is the
        /// eligibility <see cref="WidenAtomicInlineRectangles"/> and <see cref="HeightenAtomicInlineRectangles"/>
        /// both need before correcting <paramref name="line"/>'s rectangle for it: a box spanning more than
        /// one of the parent's own lines has only a slice of its extent on any single one.
        /// </summary>
        private static bool IsWhollyHostedOnLine(CssBox box, CssLineBox line) =>
            box.DerivedStyle.ActualDisplay is Keywords.InlineBlock
            && ReferenceEquals(box.FirstHostingLineBox, line)
            && ReferenceEquals(box.LastHostingLineBox, line);

        /// <summary>
        /// Which edge of an atomic inline-level box's post-alignment rectangle
        /// <see cref="HeightenAtomicInlineRectangles"/> must keep fixed while growing it to a declared
        /// height — the edge <see cref="ApplyVerticalAlignment"/>'s per-<c>vertical-align</c>-case
        /// arithmetic already anchored at a position independent of the box's own (natural, pre-growth)
        /// height, per CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visudet.html#propdef-vertical-align">
        /// §10.8.1</see>.
        /// </summary>
        private enum RectangleGrowthAnchor
        {
            /// <summary>The box's own top stays fixed; extra height is added below it.</summary>
            Top,

            /// <summary>The box's own bottom stays fixed; extra height is added above it.</summary>
            Bottom,

            /// <summary>The box's own vertical center stays fixed; extra height splits evenly around it.</summary>
            Middle
        }

        /// <summary>
        /// Classifies <paramref name="box"/>'s <see cref="RectangleGrowthAnchor"/> for
        /// <see cref="HeightenAtomicInlineRectangles"/>, from the same <c>vertical-align</c> this box was
        /// just positioned by in <see cref="ApplyVerticalAlignment"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Derived by checking, for each case <see cref="ApplyVerticalAlignment"/>'s own per-box switch
        /// distinguishes, whether that case's <c>OffsetBoxWithinLine</c> delta is a function of the box's
        /// own (natural, pre-growth) <c>rect.Height</c> — if it is not, the edge that delta places the box
        /// at is height-independent and therefore safe to hold fixed while growing:
        /// <see cref="VerticalAlignment.Top"/> and <see cref="VerticalAlignment.TextTop"/> place
        /// <c>rect.Top</c> directly (independent of height) → <see cref="RectangleGrowthAnchor.Top"/>.
        /// <see cref="VerticalAlignment.Bottom"/> and <see cref="VerticalAlignment.TextBottom"/> place
        /// <c>rect.Bottom</c> directly (the height term cancels out of the delta arithmetic) →
        /// <see cref="RectangleGrowthAnchor.Bottom"/>. <see cref="VerticalAlignment.Middle"/> centers the
        /// box in the line using its natural height, so growing symmetrically around the box's own
        /// already-centered midpoint keeps that midpoint exactly on the line's own middle regardless of the
        /// natural height that produced it → <see cref="RectangleGrowthAnchor.Middle"/>.
        /// </para>
        /// <para>
        /// The default <c>baseline</c> case splits in two: with real, non-replaced content
        /// (<see cref="AtomicInlineBaselineOf"/>'s word-ascent branch), the box's <c>rect.Top</c> is placed
        /// from the word's own top minus a height-independent offset (the word sits a fixed distance below
        /// the box's own top border/padding, regardless of the box's height) →
        /// <see cref="RectangleGrowthAnchor.Top"/>, matching content's natural top-anchoring inside the
        /// box's own content area. <see cref="VerticalAlignment.Sub"/>/<see cref="VerticalAlignment.Super"/>/
        /// a length or percentage offset only ever reach this method already excluded from the empty/
        /// <c>overflow</c>-hidden case below (an empty or non-<c>visible</c> box's baseline offset does not
        /// depend on sub/super/an author-declared offset at all — CSS 2.1 §10.8.1 defines those as relative
        /// to the box's <i>own</i> baseline, which for a content-bearing box is itself top-anchored), so
        /// they are folded into <see cref="RectangleGrowthAnchor.Top"/> too.
        /// </para>
        /// <para>
        /// A box with no baseline of its own (an empty one, or one whose <c>overflow</c> isn't
        /// <c>visible</c>) never needs an anchor under a baseline-relative alignment: its bottom margin edge
        /// IS its baseline, so <see cref="GrowBaselessAtomicInlineRectangles"/> has already grown it to its
        /// declared height before <see cref="ApplyVerticalAlignment"/> placed it, and this method sees a
        /// rectangle that needs no further growth. It classifies as <see cref="RectangleGrowthAnchor.Top"/>
        /// only to have an answer for the remaining shapes.
        /// </para>
        /// </remarks>
        private static RectangleGrowthAnchor AnchorOf(CssBox box, CssLineBox line)
        {
            var effectiveVerticalAlign = EffectiveVerticalAlignOf(box, line, out _);

            if (effectiveVerticalAlign.Value.IsValue)
            {
                // A length/percentage offset - reaches this method only when the box has real content
                // (see remarks), so it is top-anchored the same as default baseline-with-content.
                return RectangleGrowthAnchor.Top;
            }

            switch (effectiveVerticalAlign.Value.Keyword)
            {
                case VerticalAlignment.Bottom:
                case VerticalAlignment.TextBottom:
                    return RectangleGrowthAnchor.Bottom;
                case VerticalAlignment.Middle:
                    return RectangleGrowthAnchor.Middle;
                case VerticalAlignment.Top:
                case VerticalAlignment.TextTop:
                case VerticalAlignment.Sub:
                case VerticalAlignment.Super:
                    return RectangleGrowthAnchor.Top;
                default:
                    // Default baseline (and the deprecated PeachBaselineMiddle sentinel, which has no
                    // distinct inline-layout effect - see its own Keywords doc comment).
                    return RectangleGrowthAnchor.Top;
            }
        }

        /// <summary>
        /// Grows <paramref name="rect"/> to <paramref name="declaredHeight"/> from
        /// <paramref name="anchor"/>, holding that edge (or, for <see cref="RectangleGrowthAnchor.Middle"/>,
        /// the midpoint) fixed.
        /// </summary>
        private static Rect GrowAtomicInlineRectangle(Rect rect, double declaredHeight, RectangleGrowthAnchor anchor)
        {
            var newTop = anchor switch
            {
                RectangleGrowthAnchor.Bottom => rect.Bottom - declaredHeight,
                RectangleGrowthAnchor.Middle => rect.Top - (declaredHeight - rect.Height) / 2,
                _ => rect.Y
            };

            return new Rect(rect.X, newTop, rect.Width, declaredHeight);
        }

        /// <summary>
        /// Sizes the open line around a baseline-aligned atomic inline whose baseline is its bottom margin
        /// edge (see <see cref="BaselineIsBottomMarginEdge"/>): its whole margin box reaches above the
        /// baseline and its bottom margin below it, raised or lowered by its own <c>vertical-align</c>
        /// (CSS 2.1 §10.8.1). Unioned into the line's extent so the strut's descent below the baseline
        /// stays - taking only <c>start + height</c> for <c>MaxBottom</c>, as an atomic box with a baseline of
        /// its own can, ended the line at the box's bottom edge and lost it.
        /// </summary>
        /// <returns>false when <paramref name="box"/> is not such a box, so the caller sizes it as before</returns>
        private static bool TryGrowLineForBaselessAtomic(
            CssLineBoxCoordinates coordinates, CssBox box, CssBox blockBox, double declaredHeight)
        {
            var line = coordinates.Line;
            if (!BaselineIsBottomMarginEdge(box, line)) return false;

            var align = box.VerticalAlign.Value;
            if (!align.IsValue && align.Keyword is not (VerticalAlignment.Baseline or VerticalAlignment.Sub
                    or VerticalAlignment.Super))
            {
                return false;
            }

            var extent = RaisedBy(
                new LineBoxExtent(declaredHeight + box.ActualMarginTop, box.ActualMarginBottom),
                CumulativeRaiseOf(box, blockBox));
            var held = line.BaselineAlignedExtent ?? line.BaselineExtent;

            // A line holding nothing but this box still has its strut (CSS 2.1 section 10.8.1: every line box starts with a zero-width inline box with the
            // block's own font and line-height), whose descent hangs below the baseline the box sits on: an inline-block of 30px with nothing else on its line
            // is a 33px line at 13px Arial, as in a browser. Words on the line bring their own strut, so it is only added where there is none.
            if (held is null && !blockBox.IsReplacedBlockWrapper && !blockBox.IsLaidOutAsItsOwnWord && blockBox is not CssBoxMath && !SizesLinesTheQuirkyWay(blockBox))
                held = HalfLeadingExtentOf(blockBox.ActualFont, blockBox.ActualLineHeight);

            CommitLineExtent(coordinates, held is { } known ? known.Union(extent) : extent);
            return true;
        }

        /// <summary>
        /// Whether <paramref name="box"/>'s baseline is its bottom margin edge rather than a line box of its
        /// own (CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visudet.html#propdef-vertical-align">§10.8.1</see>):
        /// an <c>inline-block</c> with no in-flow line boxes, or whose <c>overflow</c> is not
        /// <c>visible</c>. The two conditions <see cref="AtomicInlineBaselineOf"/> falls back on.
        /// </summary>
        private static bool BaselineIsBottomMarginEdge(CssBox box, CssLineBox line) =>
            box.DerivedStyle.ActualDisplay is Keywords.InlineBlock && !box.IsImage
            && !ReferenceEquals(box, line.OwnerBox)
            && (box.Overflow.Value != Overflow.Visible
                // An orthogonal flow's lines run across this line's axis, so none of them is a baseline of it (css-writing-modes-4 section 4.1).
                || box.WritingMode.Value.IsVertical() != line.OwnerBox.WritingMode.Value.IsVertical()
                || (LastOwnLineBaselineOf(box) is null && !HasWordOnLine(box, line)));

        /// <summary>
        /// Grows a baseline-aligned atomic inline whose baseline is its bottom margin edge to its declared
        /// height (CSS 2.1 <see href="https://www.w3.org/TR/CSS22/visudet.html#normal-block">§10.6.3</see>)
        /// <i>before</i> <see cref="ApplyVerticalAlignment"/> reads it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Such a box rests its bottom margin edge on the line's baseline, so its height decides how far it
        /// reaches above the baseline: <see cref="ApplyVerticalAlignment"/> folds the whole margin box into
        /// the line's extent and derives the box's baseline from <c>rect.Bottom</c>, and both need the used
        /// height, not the empty content's zero. Growing it afterwards
        /// (<see cref="HeightenAtomicInlineRectangles"/>) can only choose an edge to hold fixed, and every
        /// choice is wrong for this shape: the top (what it did) hangs the box below the baseline; the
        /// bottom is itself computed from the height. This is the same ordering
        /// <see cref="WidenAtomicInlineRectangles"/> already has for width.
        /// </para>
        /// <para>
        /// The edge-anchored alignments (<c>top</c>, <c>bottom</c>, <c>text-top</c>, <c>text-bottom</c>,
        /// <c>middle</c>) do not use the box's baseline, so they stay with
        /// <see cref="HeightenAtomicInlineRectangles"/>, whose anchor is correct for them. The
        /// baseline-relative ones (<c>baseline</c>, <c>sub</c>, <c>super</c>, a length or percentage) offset
        /// from the baseline this method has just made the grown box's bottom.
        /// </para>
        /// </remarks>
        private static void GrowBaselessAtomicInlineRectangles(CssLineBox line)
        {
            List<(CssBox Box, double Height)>? growing = null;

            foreach (var (box, rect) in line.Rectangles)
            {
                if (!IsWhollyHostedOnLine(box, line) || !BaselineIsBottomMarginEdge(box, line)) continue;

                var align = EffectiveVerticalAlignOf(box, line, out _).Value;
                if (!align.IsValue && align.Keyword is not (VerticalAlignment.Baseline or VerticalAlignment.Sub
                        or VerticalAlignment.Super))
                {
                    continue;
                }

                if (ResolveAtomicInlineDeclaredHeight(box) is not { } declaredHeight || declaredHeight <= rect.Height) continue;

                (growing ??= []).Add((box, declaredHeight));
            }

            if (growing is null) return;

            foreach (var (box, declaredHeight) in growing)
            {
                line.Rectangles[box] = GrowAtomicInlineRectangle(line.Rectangles[box], declaredHeight, RectangleGrowthAnchor.Top);
            }
        }

        /// <summary>
        /// The block-axis counterpart of <see cref="WidenAtomicInlineRectangles"/>: grows each atomic
        /// inline-level box on <paramref name="line"/> from the rectangle its own content just bubbled up
        /// to its declared/used height
        /// (<see href="https://www.w3.org/TR/CSS22/visudet.html#normal-block">CSS 2.1 §10.6.3</see>), when
        /// that is taller than what the content produced
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1101">#1101</see>), from whichever
        /// edge <see cref="AnchorOf"/> says <see cref="ApplyVerticalAlignment"/> already anchored
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1169">#1169</see>).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Unlike <see cref="WidenAtomicInlineRectangles"/>, this runs <i>after</i>
        /// <see cref="ApplyVerticalAlignment"/> rather than between it and <see cref="BubbleRectangles"/>.
        /// <see cref="ApplyVerticalAlignment"/> folds every baseline-aligned atomic inline's <i>whole
        /// margin box</i> — not just its own baseline point — into the line's shared baseline extent (CSS
        /// 2.1 §10.8.1), which is exactly how a declared height is supposed to size the <i>line</i> too;
        /// that is handled separately, by <see cref="FinalizeFlowBoxExit"/>'s own <c>MaxBottom</c>
        /// extension (<see href="https://github.com/jhaygood86/PeachPDF/issues/1166">#1166</see>), which
        /// runs earlier, during the flow itself, rather than by feeding a grown rectangle back into this
        /// fold. Growing the rectangle before the fold would feed it a height the rest of the line was
        /// never sized for, moving every other box on the line along with it. Running after alignment
        /// instead means the box's own final, already-decided position is what gets grown — invisible to
        /// <see cref="ApplyVerticalAlignment"/> itself. A table cell's own auto-height is a different,
        /// later mechanism (<c>CssBox.GetMaximumBottom</c>) that reads a box's <c>Rectangles</c> directly,
        /// so a declared-height box inside a cell does grow that cell (and its row) — consistent with CSS
        /// 2.1 §17.5.3 sizing a cell to its content, not a special case this method adds.
        /// </para>
        /// <para>
        /// Never shrinks a rectangle already taller than the declared height — the "declared height
        /// smaller than content" case this deliberately leaves alone, matching
        /// <see cref="WidenAtomicInlineRectangles"/>'s own equivalent choice not to pull an overflowing
        /// rectangle back to a narrower declared width.
        /// </para>
        /// </remarks>
        private static void HeightenAtomicInlineRectangles(CssLineBox line)
        {
            List<(CssBox Box, double Height, RectangleGrowthAnchor Anchor)>? heightening = null;

            foreach (var (box, rect) in line.Rectangles)
            {
                if (!IsWhollyHostedOnLine(box, line)) continue;

                if (ResolveAtomicInlineDeclaredHeight(box) is not { } declaredHeight) continue;
                if (declaredHeight <= rect.Height) continue;

                (heightening ??= []).Add((box, declaredHeight, AnchorOf(box, line)));
            }

            if (heightening is null) return;

            foreach (var (box, declaredHeight, anchor) in heightening)
            {
                var natural = line.Rectangles[box];
                var grown = GrowAtomicInlineRectangle(natural, declaredHeight, anchor);

                // The box grew upward from its anchor, and its content stays at the box's top: it moves up with the top edge.
                var lift = grown.Top - natural.Top;
                if (lift != 0)
                {
                    foreach (var inner in line.Rectangles.Keys.ToList())
                    {
                        if (!ReferenceEquals(inner, box) && IsInsideOf(inner, box)) OffsetBoxWithinLine(line, inner, lift);
                    }

                    foreach (var word in line.Words)
                    {
                        if (word.OwnerBox.Equals(box)) word.Top += lift;
                    }
                }

                line.Rectangles[box] = grown;
            }
        }

        private static bool IsInsideOf(CssBox box, CssBox ancestor)
        {
            for (var parent = box.ParentBox; parent is not null; parent = parent.ParentBox)
            {
                if (ReferenceEquals(parent, ancestor)) return true;
            }

            return false;
        }

        /// <summary>
        /// Extends each flowed <c>inline-block</c> on <paramref name="line"/> from the glyphs' content area its
        /// words bubbled up to the height of the line box it generates: an <c>inline-block</c> is a block
        /// container, so its content is laid out in line boxes of at least its own <c>line-height</c>
        /// (<see href="https://www.w3.org/TR/CSS21/visudet.html#line-height">CSS 2.1 §10.8.1</see>'s strut) and
        /// its height is that of its lines
        /// (<see href="https://www.w3.org/TR/CSS21/visudet.html#inlineblock-height">§10.6.6</see>). The leading
        /// (<c>line-height</c> minus the font's content area) is split in half above and below the glyphs, the
        /// same split <see cref="HalfLeadingExtentOf"/> gives the line, so the glyphs do not move - only the
        /// box's background, border and transform pivot grow to cover the whole line
        /// (<see href="https://github.com/jhaygood86/PeachPDF/issues/1694">#1694</see>).
        /// </summary>
        /// <remarks>
        /// Deliberately limited to the case where the box's content is exactly one run in its own font (the
        /// rectangle's inner height is the font's content area): a box holding children in other fonts has a
        /// strut and line contributions this does not model, and is left as the words produced it. A declared
        /// <c>height</c>/<c>min-height</c> wins and is handled by <see cref="HeightenAtomicInlineRectangles"/>.
        /// A plain <c>inline</c> never reaches here - its box is the content area by §10.8.1.
        /// </remarks>
        private static void ExtendInlineBlockRectanglesToLineHeight(CssLineBox line)
        {
            List<(CssBox Box, Rect Rect)>? extending = null;

            foreach (var (box, rect) in line.Rectangles)
            {
                if (box.DerivedStyle.ActualDisplay is not Keywords.InlineBlock) continue;
                if (!IsWhollyHostedOnLine(box, line) || !HasWordOnLine(box, line)) continue;
                if (ResolveAtomicInlineDeclaredHeight(box) is not null) continue;

                // `normal` is the font's own line spacing, which the words' content area already tracks to
                // within the font's line gap; only a declared line-height opens a leading worth covering.
                if (!box.DerivedStyle.HasDeclaredLineHeight) continue;

                var decoration = box.ActualBorderTopWidth + box.ActualPaddingTop
                                 + box.ActualPaddingBottom + box.ActualBorderBottomWidth;
                var contentArea = box.ActualFont.Height;
                if (Math.Abs(rect.Height - decoration - contentArea) > 0.5) continue;

                var leading = box.ActualLineHeight - contentArea;
                if (Math.Abs(leading) < 0.01) continue;

                (extending ??= []).Add((box, new Rect(rect.X, rect.Y - leading / 2, rect.Width, rect.Height + leading)));
            }

            if (extending is null) return;

            foreach (var (box, rect) in extending)
            {
                line.Rectangles[box] = rect;
            }
        }

        /// <summary>
        /// Makes the rectangles of the inline boxes on <paramref name="line"/> from its words: each box that holds words gets one around them, and
        /// <see cref="CssLineBox.UpdateRectangle"/> takes that to the boxes around it. It starts from the words of the line and not from the
        /// boxes of the block, as a long paragraph has thousands of those and a line only a few.
        /// </summary>
        private static void BubbleRectangles(CssBox blockBox, CssLineBox line)
        {
            List<(CssBox Box, double Left, double Top, double Right, double Bottom)> extents = [];

            foreach (var word in line.Words)
            {
                // An atomic inline's item stands for a box with a rectangle of its own (RegisterAtomicInlineRectangles).
                if (word is CssRectAtomicInline) continue;

                var owner = word.OwnerBox;
                var at = extents.Count - 1;
                while (at >= 0 && !ReferenceEquals(extents[at].Box, owner)) at--;

                if (at >= 0)
                {
                    var known = extents[at];
                    extents[at] = (owner, Math.Min(known.Left, word.Left), Math.Min(known.Top, word.Top), Math.Max(known.Right, word.Right), Math.Max(known.Bottom, word.Bottom));
                    continue;
                }

                if (!HoldsWordsOf(blockBox, owner)) continue;

                // In document order, whatever order the words of right-to-left text stand in.
                var place = extents.Count;
                while (place > 0 && DomUtils.ComesBefore(owner, extents[place - 1].Box)) place--;

                extents.Insert(place, (owner, word.Left, word.Top, word.Right, word.Bottom));
            }

            foreach (var (box, left, top, right, bottom) in extents) line.UpdateRectangle(box, left, top, right, bottom);
        }

        /// <summary>Whether the words of <paramref name="owner"/> are content of <paramref name="blockBox"/>: no box between the two has words itself, which would be its whole content.</summary>
        private static bool HoldsWordsOf(CssBox blockBox, CssBox owner)
        {
            for (CssBox? box = owner; box is not null; box = box.ParentBox)
            {
                if (ReferenceEquals(box, blockBox)) return ReferenceEquals(owner, blockBox) || blockBox.Words.Count == 0;
                if (!ReferenceEquals(box, owner) && box.Words.Count > 0) return false;
            }

            return false;
        }

        /// <summary>
        /// Applies vertical and horizontal alignment to words in line-boxes
        /// </summary>
        /// <param name="lineBox">the line to align</param>
        /// <param name="blockFinished">
        /// whether the flow reached the end of the owning block's content, which is what
        /// <see cref="EndsAParagraph"/> needs — see <see cref="FinalizeLineBoxes"/>, whose parameter this is.
        /// </param>
        private static void ApplyHorizontalAlignment(CssLineBox lineBox, bool blockFinished)
        {
            // A display:block image/SVG's synthetic single-word wrapper (IsReplacedBlockWrapper) is not
            // a real inline formatting context an author can see or target - it exists solely so this
            // engine can size the replaced element as an atomic inline "word" (see the flag's own
            // remarks). css-text-3 §6.1 scopes text-align (and, by the same reasoning, text-align-last)
            // to a block's inline-level content only, which this wrapper's one "word" semantically is
            // not - exactly the reasoning LineBoxContributionOf already relies on to exempt it from the
            // CSS 2.1 §10.8 strut. The wrapped element's own horizontal position is already fully settled
            // by GetActualMarginLeft/GetActualMarginRight's CSS 2.1 §10.3.3/§10.3.4 auto-margin
            // resolution at flow time, so returning here - rather than resolving ActualTextAlignAll, whose
            // case HorizontalAlignment.Left below is already a no-op - leaves that position untouched
            // instead of re-centering/re-flushing it a second, spec-unsupported way (issue #1176).
            if (lineBox.OwnerBox.IsReplacedBlockWrapper) return;

            if (lineBox.OwnerBox.ParentBox is { IsRubyColumn: true })
            {
                ApplyRubyAlignment(lineBox);
                return;
            }

            // text-align-all's initial/logical values, start/end (css-text-3 §6.1), resolve against the
            // owning box's own direction - the CSS-OM-visible value (box.TextAlignAll) stays exactly as
            // authored/defaulted; only this *used*-value resolution is direction-aware. ActualTextAlignAll
            // (DerivedStyle) has already fully resolved match-parent by this point - it can never appear
            // here, so ResolveLogicalAlignment only ever sees Start/End/Left/Right/Center/Justify.
            var isRtl = lineBox.OwnerBox.Direction.Value == DirectionMode.Rtl;
            var towardStart = isRtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var towardEnd = isRtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;

            var declared = ResolveLogicalAlignment(lineBox.OwnerBox.ActualTextAlignAll, towardStart, towardEnd);

            var (textAlign, opportunities) = ResolveUsedAlignment(lineBox,
                EndsAParagraph(lineBox, blockFinished), declared, towardStart, towardEnd);

            switch (textAlign)
            {
                case HorizontalAlignment.Left:
                    // A right-to-left line too long for its box starts at the right all the same.
                    if (lineBox.OwnerBox.Direction.Value == DirectionMode.Rtl) ApplyRightAlignment(lineBox, onlyWhatDoesNotFit: true);
                    break;
                case HorizontalAlignment.Right:
                    ApplyRightAlignment(lineBox);
                    break;
                case HorizontalAlignment.Center:
                    ApplyCenterAlignment(lineBox);
                    break;
                case HorizontalAlignment.Justify:
                    ApplyJustifyAlignment(lineBox, opportunities);
                    break;
            }
        }

        /// <summary>
        /// Resolves <c>text-align</c>'s logical <c>start</c>/<c>end</c> keywords (css-text-3 §6.1) to the
        /// physical pair the caller supplies - which is the box's own <c>direction</c> for horizontal flow
        /// and the column's inline-start edge for vertical flow, hence the parameters rather than a bool.
        /// Every other value is already physical and passes through.
        /// </summary>
        private static HorizontalAlignment ResolveLogicalAlignment(HorizontalAlignment value,
            HorizontalAlignment towardStart, HorizontalAlignment towardEnd) => value switch
            {
                HorizontalAlignment.Start => towardStart,
                HorizontalAlignment.End => towardEnd,
                var other => other
            };

        /// <summary>
        /// Whether <paramref name="lineBox"/> is a line that ends a paragraph, which
        /// <see href="https://www.w3.org/TR/css-text-3/#text-align-property">css-text-3 §6.1</see> aligns
        /// per <c>text-align-last</c> instead of per <c>text-align</c>: the block's own last line, and the
        /// last line before a forced line break.
        /// </summary>
        /// <remarks>
        /// The block only <i>has</i> a last line once its flow actually finished - a pass that stopped at a
        /// fragmentation break leaves the line it stopped on at the end of the list without it being the end
        /// of the block, which is what <paramref name="blockFinished"/> distinguishes. The forced-break half
        /// needs no such care: <see cref="CssLineBox.PrecedesForcedBreak"/> is stated by the flow when the
        /// break closes the line, so it is already correct on a line finalized by an earlier pass.
        /// </remarks>
        private static bool EndsAParagraph(CssLineBox lineBox, bool blockFinished) =>
            lineBox.PrecedesForcedBreak
            || (blockFinished && lineBox.Equals(lineBox.OwnerBox.LineBoxes[^1]));

        /// <summary>
        /// The alignment <paramref name="lineBox"/> is actually laid out with, and - when that is
        /// <see cref="HorizontalAlignment.Justify"/> - how many
        /// <see cref="IsJustificationOpportunity">justification opportunities</see> it has to spread the
        /// leftover over. Shared by the horizontal and vertical dispatchers, which differ only in the
        /// physical pair <paramref name="towardStart"/>/<paramref name="towardEnd"/> and in how
        /// <paramref name="endsAParagraph"/> is decided.
        /// </summary>
        /// <remarks>
        /// Two css-text-3 rules meet here. §6.1/§6.3: a line that ends a paragraph is aligned by
        /// <c>text-align-last</c>, not by <c>text-align</c>.
        /// <see href="https://www.w3.org/TR/css-text-3/#justify-algos">§6.4.3</see>: a line whose contents
        /// "cannot be stretched to the full width of the line box" - here, a justified line with no
        /// justification opportunity at all - "must be aligned as specified by the
        /// <c>text-align-last</c> property", so it too is handed to <c>text-align-last</c>.
        /// <para>
        /// §6.4.3 continues "(If <c>text-align-last</c> is <c>justify</c>, then they must be aligned as
        /// for <c>center</c>.)" This centres that case, per the parenthetical, even though Chromium,
        /// Gecko and WebKit all start-align it instead - none of the three implements the parenthetical.
        /// This is a deliberate spec-literal divergence from every browser engine.
        /// </para>
        /// </remarks>
        private static (HorizontalAlignment Alignment, int Opportunities) ResolveUsedAlignment(
            CssLineBox lineBox, bool endsAParagraph, HorizontalAlignment textAlign,
            HorizontalAlignment towardStart, HorizontalAlignment towardEnd)
        {
            var used = endsAParagraph
                ? ResolveLastLineAlignment(lineBox.OwnerBox, textAlign, towardStart, towardEnd)
                : textAlign;

            // The opportunity walk is O(words), so it runs once and only for a line being justified.
            if (used != HorizontalAlignment.Justify) return (used, 0);

            var opportunities = CountJustificationOpportunities(lineBox);
            if (opportunities > 0) return (used, opportunities);

            // Center, not towardStart: §6.4.3's parenthetical says a text-align-last: justify line with
            // no justification opportunity is centred, not start-aligned - see the remarks above.
            var fallback = ResolveLastLineAlignment(lineBox.OwnerBox, textAlign, towardStart, towardEnd);
            return (fallback == HorizontalAlignment.Justify ? HorizontalAlignment.Center : fallback, 0);
        }

        /// <summary>
        /// The used alignment of a line <see cref="EndsAParagraph">ending a paragraph</see>, per
        /// <see href="https://www.w3.org/TR/css-text-3/#text-align-last-property">css-text-3 §6.3</see>'s
        /// <c>text-align-last</c>. Its initial <c>auto</c> defers to <paramref name="textAlign"/> - the
        /// already-logical-resolved <c>text-align</c> - except under <c>justify</c>, where §6.3 makes it
        /// start instead, which is why an ordinary justified paragraph's last line is ragged.
        /// </summary>
        /// <remarks>
        /// Reads <see cref="CssBox.ActualTextAlignLast"/> (<see cref="DerivedStyle.ActualTextAlignLast"/>),
        /// not the raw <c>TextAlignLast</c> longhand value - <c>match-parent</c> (set via the <c>text-align</c>
        /// shorthand or directly) is already fully resolved by that point, so it can never reach this
        /// switch; a parent that never declared its own <c>text-align-last</c> naturally falls through to
        /// the <c>Auto</c> arm below via the same recursive resolution.
        /// </remarks>
        private static HorizontalAlignment ResolveLastLineAlignment(CssBox blockBox, HorizontalAlignment textAlign,
            HorizontalAlignment towardStart, HorizontalAlignment towardEnd) =>
            blockBox.ActualTextAlignLast switch
            {
                TextAlignLast.Start => towardStart,
                TextAlignLast.End => towardEnd,
                TextAlignLast.Left => HorizontalAlignment.Left,
                TextAlignLast.Right => HorizontalAlignment.Right,
                TextAlignLast.Center => HorizontalAlignment.Center,
                TextAlignLast.Justify => HorizontalAlignment.Justify,
                // auto
                _ => textAlign == HorizontalAlignment.Justify ? towardStart : textAlign
            };

        /// <summary>
        /// UAX#9 L2 (visual reordering) + L4 (mirroring), applied at word granularity - each word is one
        /// homogeneous-level unit by construction (<see cref="CssBox.ParseToWords"/> splits at a bidi
        /// level boundary the same way it already splits at whitespace/hyphen/CJK boundaries, see
        /// <see cref="CssBox.BidiLevels"/>). Replaces the old whole-word-only mirroring
        /// (<c>ApplyRightToLeft</c>/<c>ApplyRightToLeftOnLine</c>/<c>ApplyRightToLeftOnSingleBox</c>),
        /// which only ever repositioned whole words and never reordered or mirrored their own characters.
        /// </summary>
        /// <remarks>
        /// The flow and <see cref="ApplyHorizontalAlignment"/> have placed the words in reading order from the left. Every word, every space between two of them and the
        /// room of every box edge keeps the width it was given there, and the line is laid out once more from the same left end in the order it is seen in
        /// (<see cref="LineReordering"/>), so whatever is between two words (plain inter-word spacing, justify's extra per-word budget) comes with them. A line with
        /// nothing to reorder is left as it is by the early returns below.
        /// </remarks>
        /// <param name="lineBox">the line to reorder</param>
        private static void ApplyBidiReordering(CssLineBox lineBox)
        {
            // A line of left-to-right text in a left-to-right block (nearly every line) has nothing to reorder: one level-0 run.
            if (lineBox.OwnerBox.Direction.Value != DirectionMode.Rtl && lineBox.Words.TrueForAll(static word => word.BidiLevel == 0)) return;

            var items = LineItemsOf(lineBox);
            if (items.Count == 0) return;

            var levels = LevelsOf(items, lineBox.OwnerBox);
            var runs = LineReordering.Order(levels, items.ConvertAll(static item => item.SeparatorLevel).ToArray());

            if (runs.Count == 1 && !runs[0].IsRtl) return;

            var slots = items.ConvertAll(static item => item.Left).ToArray();
            var lengths = items.ConvertAll(static item => item.Width).ToArray();

            // The flow reserves a box's margin, border and padding on the left where the box opens and those on the right where it closes, on the line that opens or
            // closes it (or on every line under box-decoration-break: clone), as CssLineBox.UpdateRectangle counts them.
            var edges = MeasureInlineBoxEdges(lineBox, items, slots, lengths, opensOnTheLeft: true,
                box => box.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone || ReferenceEquals(box.FirstHostingLineBox, lineBox)
                    ? box.ActualMarginLeft + box.ActualBorderLeftWidth + box.ActualPaddingLeft
                    : 0,
                box => box.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone || ReferenceEquals(box.LastHostingLineBox, lineBox)
                    ? box.ActualMarginRight + box.ActualBorderRightWidth + box.ActualPaddingRight
                    : 0);

            LineReordering.Place(runs, lengths, edges.Gaps, edges.Boxes, (index, offset) =>
            {
                var left = edges.Start + offset;
                if (items[index].Word is not { } word)
                {
                    MoveAtomicLineUnit(lineBox, items[index].Unit!, left - slots[index]);
                    return;
                }

                // Within an RTL run both the word order and each word's own text reverse (mirroring characters where they have a mirror image).
                MirrorWordTextIfNeeded(word, levels[index], mirror: (levels[index] & 1) == 1);
                word.Left = left;
            });
        }

        /// <summary>One thing a line holds and moves as a whole: a word, or an atomic inline-level box with lines of its own (<see cref="IsAtomicLineUnit"/>).</summary>
        private readonly record struct LineItem(CssRect? Word, CssBox? Unit)
        {
            public byte Level => Word?.BidiLevel ?? Unit!.PlaceholderLevel ?? 0;

            public byte? SeparatorLevel => Word is null ? Unit!.PlaceholderSeparatorLevel : Word.SeparatorLevel;

            public double Left => Word?.Left ?? Unit!.Location.X - Unit.ActualMarginLeft;

            public double Width => Word?.Width ?? Unit!.ActualRight + Unit.ActualMarginRight - Left;

            /// <summary>The innermost box around the item that a line can hold a part of.</summary>
            public CssBox? Parent => Word is null ? Unit!.ParentBox : Word.OwnerBox;
        }

        /// <summary>The items of a line in reading order, the way the flow placed them from its left.</summary>
        private static List<LineItem> LineItemsOf(CssLineBox line)
        {
            List<CssBox>? units = null;
            foreach (var box in line.Rectangles.Keys)
            {
                if (IsAtomicLineUnit(line, box) && !IsWithinAnotherUnit(box)) (units ??= []).Add(box);
            }

            var items = new List<LineItem>(line.Words.Count + (units?.Count ?? 0));
            foreach (var word in line.Words)
            {
                // The words of a unit that this line lists belong to the unit and move with it.
                if (units is null || !IsWithinAny(word.OwnerBox, units)) items.Add(new LineItem(word, null));
            }

            if (units is null) return items;

            foreach (var unit in units)
            {
                var item = new LineItem(null, unit);
                var before = items.FindIndex(other => other.Left >= item.Left);
                items.Insert(before < 0 ? items.Count : before, item);
            }

            return items;

            bool IsWithinAnotherUnit(CssBox box)
            {
                for (var ancestor = box.ParentBox; ancestor is not null && !ReferenceEquals(ancestor, line.OwnerBox); ancestor = ancestor.ParentBox)
                {
                    if (IsAtomicLineUnit(line, ancestor)) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// The levels a line is reordered by. Clause 4 of UAX#9 L1: the white space that ends the line has the paragraph's level, so it never stands apart from the side the
        /// line ends on. <see cref="CssBidiParagraphResolver"/> has applied clauses 1-3, which do not depend on where a line ends.
        /// </summary>
        private static byte[] LevelsOf(List<LineItem> items, CssBox paragraph)
        {
            var paragraphLevel = paragraph.Direction.Value == DirectionMode.Rtl ? (byte)1 : (byte)0;
            var levels = items.ConvertAll(static item => item.Level).ToArray();
            for (var i = items.Count - 1; i >= 0 && items[i].Word is { IsSpaces: true }; i--)
                levels[i] = paragraphLevel;

            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].Word is not CssRectWord { StandsForAnEmptyInline: true } empty) continue;

                // An empty inline has no character of its own, so it stands where the text on both sides of it runs the same way, in that text, and else on the side its own direction gives
                // (UAX#9 N1 and N2).
                var after = i + 1;
                while (after < items.Count && items[after].Word is CssRectWord { StandsForAnEmptyInline: true }) after++;

                var before = i > 0 ? levels[i - 1] : paragraphLevel;
                var following = after < items.Count ? levels[after] : paragraphLevel;
                var embedding = (byte)(paragraphLevel + ((empty.OwnerBox.Direction.Value == DirectionMode.Rtl ? 1 : 0) == paragraphLevel ? 0 : 1));
                levels[i] = before % 2 == following % 2 ? Math.Min(before, following) : embedding;
            }

            return levels;
        }

        /// <summary>
        /// Records, for each inline box of a bidi-reordered line whose own words are not visually contiguous, the pieces it is drawn as
        /// (<see cref="CssLineBox.SplitPieces"/>): reordering can put another box's words between two of its words, and a box is drawn
        /// around its own content only, not around what sits between (CSS 2.1 section 9.4.3, bidi: the box is split around the other text).
        /// A piece reaches out to the border and padding of the boxes whose leftmost word on the line is its first and whose rightmost word is its last, and carries
        /// the box's own left or right edge only when the box itself has it there.
        /// </summary>
        private static void ComputeInlineSplitPieces(CssLineBox line)
        {
            line.SplitPieces = null;

            var words = line.Words;
            if (words.Count < 3 || line.Rectangles.Count == 0) return;

            var reordered = line.OwnerBox.Direction.Value == DirectionMode.Rtl;
            foreach (var word in words)
            {
                if (word.BidiLevel != 0) { reordered = true; break; }
            }

            if (!reordered) return;

            foreach (var (box, union) in line.Rectangles)
            {
                if (!box.IsInline || DomUtils.IsAtomicInline(box)) continue;

                List<int>? own = null;
                for (var i = 0; i < words.Count; i++)
                {
                    if (words[i] is not CssRectAtomicInline && IsWithin(words[i].OwnerBox, box))
                        (own ??= []).Add(i);
                }

                if (own is null || own.Count < 2) continue;

                var visual = new List<int>(own);
                visual.Sort((a, b) => words[a].Left.CompareTo(words[b].Left));

                // A new piece starts where a word that is not this box's own lies, visually, between two of its words.
                var pieces = new List<(int First, int Last)>();
                var first = visual[0];
                for (var k = 1; k < visual.Count; k++)
                {
                    var gapLeft = words[visual[k - 1]].Right;
                    var gapRight = words[visual[k]].Left;
                    var intervened = false;

                    foreach (var other in words)
                    {
                        if (other.Width <= 0 || (other is not CssRectAtomicInline && IsWithin(other.OwnerBox, box))) continue;
                        if (other.Left >= gapLeft - 0.01 && other.Right <= gapRight + 0.01) { intervened = true; break; }
                    }

                    if (intervened)
                    {
                        pieces.Add((first, visual[k - 1]));
                        first = visual[k];
                    }
                }

                pieces.Add((first, visual[^1]));
                if (pieces.Count < 2) continue;

                var result = new List<InlineSplitPiece>(pieces.Count);
                foreach (var (firstWord, lastWord) in pieces)
                {
                    var left = words[firstWord].Left;
                    var right = words[lastWord].Right;
                    var hasLeft = false;
                    var hasRight = false;

                    foreach (var inner in InlineChainOf(line, words[firstWord].OwnerBox))
                    {
                        if (!(inner.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone || ReferenceEquals(inner.FirstHostingLineBox, line))) continue;
                        if (!IsWithin(inner, box) || OutermostWordOf(line, inner, leftmost: true) != firstWord) continue;
                        left -= inner.ActualBorderLeftWidth + inner.ActualPaddingLeft;
                        if (ReferenceEquals(inner, box)) hasLeft = true;
                    }

                    foreach (var inner in InlineChainOf(line, words[lastWord].OwnerBox))
                    {
                        if (!(inner.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone || ReferenceEquals(inner.LastHostingLineBox, line))) continue;
                        if (!IsWithin(inner, box) || OutermostWordOf(line, inner, leftmost: false) != lastWord) continue;
                        right += inner.ActualBorderRightWidth + inner.ActualPaddingRight;
                        if (ReferenceEquals(inner, box)) hasRight = true;
                    }

                    result.Add(new InlineSplitPiece(left - union.X, right - union.X, hasLeft, hasRight));
                }

                (line.SplitPieces ??= [])[box] = result;
            }
        }

        /// <summary>The index of the word of <paramref name="box"/> that stands furthest left, or right, on a line that is in its visual order.</summary>
        private static int OutermostWordOf(CssLineBox line, CssBox box, bool leftmost)
        {
            var outermost = -1;
            for (var i = 0; i < line.Words.Count; i++)
            {
                if (line.Words[i] is CssRectAtomicInline || !IsWithin(line.Words[i].OwnerBox, box)) continue;
                if (outermost < 0 || (leftmost ? line.Words[i].Left < line.Words[outermost].Left : line.Words[i].Left > line.Words[outermost].Left)) outermost = i;
            }

            return outermost;
        }

        private static bool IsWithin(CssBox box, CssBox ancestor)
        {
            for (var b = box; b is not null; b = b.ParentBox)
            {
                if (ReferenceEquals(b, ancestor)) return true;
            }

            return false;
        }

        /// <summary>The inline boxes between a line's word and the block that owns the line (the ones that can carry spacing there); empty for an index outside the line.</summary>
        private static HashSet<CssBox> InlineChainOf(CssLineBox line, CssBox? innermost)
        {
            var chain = new HashSet<CssBox>();
            for (var b = innermost; b is not null && !ReferenceEquals(b, line.OwnerBox); b = b.ParentBox)
            {
                if (b.IsInline && !DomUtils.IsAtomicInline(b) && b.Position.Value is not (PositionMode.Absolute or PositionMode.Fixed) && !b.IsFloated)
                    chain.Add(b);
            }

            return chain;
        }

        /// <summary>What the flow put between and around the items of a line, in the order of its own placement.</summary>
        /// <param name="Boxes">the inline boxes that take room beside what they hold</param>
        /// <param name="Gaps">what is left before each item when the room of the box edges there is taken off; 0 for the first</param>
        /// <param name="Start">where the first item's own room begins</param>
        /// <param name="End">where that of the last one ends</param>
        private readonly record struct InlineBoxEdges(List<LineReordering.BoxEdges> Boxes, double[] Gaps, double Start, double End);

        /// <summary>
        /// Takes the room of the inline boxes' edges out of the distances between the items of a line. Each is limited to the gap the items actually have between them,
        /// so a figure the flow did not reserve in this shape can never overlap a neighbor.
        /// </summary>
        /// <param name="line">the line</param>
        /// <param name="items">what it holds, where the flow placed it</param>
        /// <param name="slots">where each item begins, counted in the direction of the flow</param>
        /// <param name="lengths">how long each item is in that direction</param>
        /// <param name="opensOnTheLeft">whether the flow comes from the line's left, so that the side a box opens on is its left</param>
        /// <param name="opening">the room the flow reserved on this line before the first word of a box</param>
        /// <param name="closing">the room it reserved after the last one</param>
        private static InlineBoxEdges MeasureInlineBoxEdges(CssLineBox line, List<LineItem> items, double[] slots, double[] lengths, bool opensOnTheLeft,
            Func<CssBox, double> opening, Func<CssBox, double> closing)
        {
            var boxes = new List<LineReordering.BoxEdges>();
            var gaps = new double[items.Count];
            var open = new Dictionary<CssBox, (int First, double Room)>();
            double start = slots[0], end = slots[^1] + lengths[^1];

            var current = InlineChainOf(line, items[0].Parent);
            foreach (var box in current)
            {
                var room = opening(box);
                open[box] = (0, room);
                start -= room;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var isLast = i + 1 == items.Count;
                var next = InlineChainOf(line, isLast ? null : items[i + 1].Parent);
                var gap = isLast ? double.MaxValue : slots[i + 1] - (slots[i] + lengths[i]);

                double Reserve(double room)
                {
                    var reserved = Math.Min(room, Math.Max(0, gap));
                    gap -= reserved;
                    return reserved;
                }

                foreach (var box in current)
                {
                    if (next.Contains(box) || !open.Remove(box, out var opened)) continue;

                    var closed = isLast ? closing(box) : Reserve(closing(box));
                    if (isLast) end += closed;
                    if (opened.Room != 0 || closed != 0)
                        boxes.Add(new LineReordering.BoxEdges(opened.First, i, opensOnTheLeft ? opened.Room : closed, opensOnTheLeft ? closed : opened.Room));
                }

                if (isLast) break;

                foreach (var box in next)
                {
                    if (!current.Contains(box)) open[box] = (i + 1, Reserve(opening(box)));
                }

                gaps[i + 1] = gap;
                current = next;
            }

            return new InlineBoxEdges(boxes, gaps, start, end);
        }

        /// <summary>
        /// Turns the words that run right to left into the order their characters are displayed in, and says in which order the words stand from the left (UAX #9 L2), for text that is on
        /// no line of a flow.
        /// </summary>
        internal static IReadOnlyList<BidiRun> OrderWordsOfALine(List<CssRect> words)
        {
            foreach (var word in words) MirrorWordTextIfNeeded(word, word.BidiLevel, mirror: int.IsOddInteger(word.BidiLevel));

            return Bidi.ReorderLine([.. words.Select(word => word.BidiLevel)], 0, words.Count);
        }

        /// <summary>
        /// UAX#9 L4 mirroring's pure-text half, shared between <see cref="ApplyBidiReordering"/>, <see cref="ApplyVerticalBidiReordering"/> and <see cref="OrderWordsOfALine"/>.
        /// </summary>
        private static void MirrorWordTextIfNeeded(CssRect word, byte level, bool mirror)
        {
            if (!mirror || word is not CssRectWord { IsSpaces: false, IsLineBreak: false } rectWord)
                return;

            if (rectWord.IsShapedInReadingOrder)
            {
                // The text of a word in a right-to-left script is never changed: the rules of a font name its
                // letters in reading order. Only record that it displays right-to-left; the remarks on
                // CssRectWord.DisplayOrderReversed cover how that reaches shaping instead.
                rectWord.MarkDisplayOrderReversed();
                return;
            }

            // Mirrors from the word's own stable pre-mirror text, not its current (possibly already
            // mirrored) Text - mirroring is an involution, so a box tree laid out more than once
            // against the same word objects (HtmlContainerInt's variable-page-width reflow re-runs
            // LayoutDocument, re-deriving line boxes and re-applying this on every pass) would
            // otherwise toggle back to unmirrored on every second application.
            rectWord.ReplaceText(Bidi.Mirror(rectWord.PreMirrorText, level));
        }

        /// <summary>
        /// The vertical counterpart of <see cref="ApplyHorizontalAlignment"/>: resolves the used value of
        /// <c>text-align</c> and repositions <paramref name="lineBox"/>'s words along the inline axis
        /// (physical Y for a vertical box) accordingly.
        /// </summary>
        /// <remarks>
        /// Unlike horizontal flow - where natural (pre-alignment) placement is always flush to the same
        /// physical edge regardless of <c>direction</c> - a vertical box's own natural placement already
        /// flushes to physical-bottom under <c>direction: rtl</c> (baked into
        /// <see cref="WritingModeFrame.ToPhysical(Rect)"/>'s own <see cref="WritingModeFrame.InlineStartIsBottom"/>
        /// branch). So <c>left</c> (CSS Writing Modes' line-left/line-right: direction-independent, always
        /// physical-top here) needs an active case - it is only a no-op under LTR, unlike horizontal's
        /// <c>Left</c>, which is always a no-op.
        /// </remarks>
        private static void ApplyVerticalTextAlignment(CssLineBox lineBox, WritingModeFrame finalFrame,
            bool isLastColumn, double clientTop, double clientBottom)
        {
            // A vertical column's inline-start edge is physical bottom under direction:rtl, so that is the
            // pair start/end - and text-align-last's own start/end - resolve against here.
            // Left is the top, except in sideways-lr, whose lines run upwards (css-writing-modes-4 section 6.4).
            var leftIsAtBottom = lineBox.OwnerBox.WritingMode.Value == WritingMode.SidewaysLr;
            var startsAtLeft = finalFrame.InlineStartIsBottom == leftIsAtBottom;
            var towardStart = startsAtLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            var towardEnd = startsAtLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;

            // See ApplyHorizontalAlignment's own IsReplacedBlockWrapper remarks - the same css-text-3
            // §6.1 reasoning exempts this synthetic wrapper's column from text-align/text-align-last
            // here too. Unlike horizontal, this axis's natural (pre-alignment) placement is not always
            // already flush to the column's own inline-start edge (see this method's own remarks above),
            // so the exemption still has to actively flush to towardStart - it just must never read
            // ActualTextAlignAll/ActualTextAlignLast to decide which edge that is (issue #1176).
            if (lineBox.OwnerBox.IsReplacedBlockWrapper)
            {
                // towardStart == Right exactly when InlineStartIsBottom (see its own derivation just
                // above) - read that directly rather than through the just-derived HorizontalAlignment,
                // so this stays correct by construction if a future writing-mode case changes how
                // towardStart itself is derived.
                ApplyVerticalFlushAlignment(lineBox, finalFrame, toBottom: finalFrame.InlineStartIsBottom,
                    clientTop, clientBottom);
                return;
            }

            if (lineBox.OwnerBox.ParentBox is { IsRubyColumn: true })
            {
                ApplyVerticalRubyAlignment(lineBox, finalFrame, clientTop, clientBottom);
                return;
            }

            var declared = ResolveLogicalAlignment(lineBox.OwnerBox.ActualTextAlignAll, towardStart, towardEnd);

            // isLastColumn rather than EndsAParagraph's blockFinished-gated check: CreateVerticalLineBoxes is
            // always a single monolithic pass with no fragmentation break to leave an ambiguous "last" column
            // behind, so the last entry in the list genuinely is the block's last column.
            var (textAlign, opportunities) = ResolveUsedAlignment(lineBox,
                isLastColumn || lineBox.PrecedesForcedBreak, declared, towardStart, towardEnd);

            switch (textAlign)
            {
                case HorizontalAlignment.Left:
                    ApplyVerticalFlushAlignment(lineBox, finalFrame, toBottom: leftIsAtBottom, clientTop, clientBottom);
                    break;
                case HorizontalAlignment.Right:
                    ApplyVerticalFlushAlignment(lineBox, finalFrame, toBottom: !leftIsAtBottom, clientTop, clientBottom);
                    break;
                case HorizontalAlignment.Center:
                    ApplyVerticalCenterAlignment(lineBox, finalFrame, clientTop, clientBottom);
                    break;
                case HorizontalAlignment.Justify:
                    ApplyVerticalJustifyAlignment(lineBox, finalFrame, opportunities, clientTop, clientBottom);
                    break;
            }
        }

        /// <summary>
        /// <c>text-align: left</c>/<c>right</c> (and the direction-resolved <c>start</c>/<c>end</c>) for a
        /// vertical box: flushes every word in the column to the box's own physical top
        /// (<paramref name="toBottom"/> false) or physical bottom (true) edge. Scans <see cref="CssLineBox.Words"/>
        /// directly for the column's own content extent rather than reusing horizontal's "read the last
        /// word" shortcut - document order is not physical order for a vertical+RTL column (see
        /// <see cref="ApplyVerticalBidiReordering"/>'s own remarks). Takes the box's own inline-axis edges
        /// as parameters rather than reading <c>lineBox.OwnerBox.ClientTop</c>/<c>ClientBottom</c> live: for
        /// a box with a definite (non-auto) height, <c>ActualBottom</c> - and so <c>ClientBottom</c> - is
        /// not actually settled until <c>ApplyHeight</c> runs in the layout epilogue, well after this
        /// method's caller (<see cref="CreateVerticalLineBoxes"/>) returns.
        /// </summary>
        private static void ApplyVerticalFlushAlignment(CssLineBox lineBox, WritingModeFrame finalFrame, bool toBottom, double clientTop, double clientBottom)
        {
            if (lineBox.Words.Count == 0) return;

            var (contentTop, contentBottom) = GetColumnContentExtent(lineBox, finalFrame);

            // What does not fit runs over the end of the line, never over its start (css-text-3 section 6.1).
            if (contentBottom - contentTop > clientBottom - clientTop) toBottom = finalFrame.InlineStartIsBottom;
            var targetTop = toBottom ? clientBottom - (contentBottom - contentTop) : clientTop;
            var diff = targetTop - contentTop;

            // targetTop - contentTop is, by construction, exactly the shift needed to flush the column's
            // content to the requested edge - there is no direction in which a nonzero diff should be
            // discarded. The previous one-directional guard (diff > 0 for toBottom, diff < 0 otherwise)
            // assumed natural (pre-alignment) placement is never further from the target edge than "the
            // wrong way", which holds for a definite-height box or LTR vertical content (whose natural
            // placement never depends on clientBottom), but not for an auto-height RTL vertical box: its
            // natural placement is anchored during word layout against a placeholder bottom edge far below
            // the real one (see CreateVerticalLineBoxes's own heightIsAuto wrapLimit fallback), so both
            // toBottom:true and toBottom:false need a same-direction (very negative) correction once the
            // real, much closer final bottom is known - toBottom:false's guard happened to allow this by
            // coincidence of sign; toBottom:true's did not, leaving every word positioned far outside the
            // box's own real bottom edge (issue #797). Only a genuinely near-zero diff (content already
            // flush) is worth skipping, matching ApplyVerticalCenterAlignment's own guard shape.
            if (!(Math.Abs(diff) > 0)) return;

            foreach (var word in lineBox.Words)
            {
                word.Top += diff;
            }
        }

        /// <summary>
        /// <c>text-align: center</c> for a vertical box: centers the column's own content between the
        /// box's physical top and bottom edges. See <see cref="ApplyVerticalFlushAlignment"/>'s own remarks
        /// for why the edges are passed in rather than read live off <c>lineBox.OwnerBox</c>.
        /// </summary>
        private static void ApplyVerticalCenterAlignment(CssLineBox lineBox, WritingModeFrame finalFrame, double clientTop, double clientBottom)
        {
            if (lineBox.Words.Count == 0) return;

            var (contentTop, contentBottom) = GetColumnContentExtent(lineBox, finalFrame);
            var availableExtent = clientBottom - clientTop;
            var contentExtent = contentBottom - contentTop;
            if (contentExtent > availableExtent)
            {
                ApplyVerticalFlushAlignment(lineBox, finalFrame, toBottom: finalFrame.InlineStartIsBottom, clientTop, clientBottom);
                return;
            }

            var diff = clientTop + (availableExtent - contentExtent) / 2 - contentTop;

            if (!(Math.Abs(diff) > 0)) return;

            foreach (var word in lineBox.Words)
            {
                word.Top += diff;
            }
        }

        /// <summary>
        /// A column's own content extent along the inline axis (physical top/bottom) - shared by
        /// <see cref="ApplyVerticalFlushAlignment"/> and <see cref="ApplyVerticalCenterAlignment"/>. Scans
        /// <see cref="CssLineBox.Words"/> directly rather than reading the first/last word by document
        /// order - document order is not physical order for a vertical+RTL column (see
        /// <see cref="ApplyVerticalBidiReordering"/>'s own remarks). The room that inline boxes take at the
        /// two ends of the line is part of it (<see cref="CssLineBox.VerticalStartRoom"/>).
        /// </summary>
        private static (double Top, double Bottom) GetColumnContentExtent(CssLineBox lineBox, WritingModeFrame finalFrame)
        {
            double contentTop = double.MaxValue, contentBottom = double.MinValue;
            foreach (var word in lineBox.Words)
            {
                contentTop = Math.Min(contentTop, word.Top);
                contentBottom = Math.Max(contentBottom, word.Bottom);
            }

            return finalFrame.InlineStartIsBottom
                ? (contentTop - lineBox.VerticalEndRoom, contentBottom + lineBox.VerticalStartRoom)
                : (contentTop - lineBox.VerticalStartRoom, contentBottom + lineBox.VerticalEndRoom);
        }

        /// <summary>
        /// <c>text-align: justify</c> for a vertical box: the inline-axis counterpart of
        /// <see cref="ApplyJustifyAlignment"/>, distributing the column's leftover extent over its
        /// <see cref="IsJustificationOpportunity">justification opportunities</see> only. Which columns
        /// reach here is <see cref="ApplyVerticalTextAlignment"/>'s decision - a column ending a paragraph
        /// (the block's last, or one a forced break closed) and one with nothing to expand at have both
        /// already been routed to <c>text-align-last</c> instead, exactly as in
        /// <see cref="ApplyHorizontalAlignment"/>.
        /// The edges are those of the column's span, which leaves the indent of the line out, so none is added
        /// here (compare <see cref="ApplyJustifyAlignment"/>'s own <c>GetLineTextIndent</c> call). See
        /// <see cref="ApplyVerticalFlushAlignment"/>'s own remarks for why the edges are parameters.
        /// </summary>
        /// <remarks>
        /// Anchors the column at its own inline-start edge before distributing, which horizontal has no
        /// counterpart to: an auto-height vertical box lays its words out against a placeholder far
        /// edge and only learns the real one afterwards (see <see cref="ApplyVerticalFlushAlignment"/>'s
        /// own remarks, issue #797), so - unlike a horizontal line, which the flow always leaves flush
        /// against the edge it started from - a pure progressive shift would justify the column in the
        /// wrong place entirely.
        /// </remarks>
        private static void ApplyVerticalJustifyAlignment(CssLineBox lineBox, WritingModeFrame finalFrame,
            int opportunities, double clientTop, double clientBottom)
        {
            var (contentTop, contentBottom) = GetColumnContentExtent(lineBox, finalFrame);
            var leftover = clientBottom - clientTop - (contentBottom - contentTop);

            // §6.1: an overflowing column is start-aligned and spills past the end edge.
            if (leftover <= 0) return;

            // Inline-start is physical bottom under direction: rtl, and the walk runs toward physical
            // top from there - so both the anchor and the distributed share change sign together.
            var inlineStartIsBottom = finalFrame.InlineStartIsBottom;
            var anchor = inlineStartIsBottom ? clientBottom - contentBottom : clientTop - contentTop;
            var towardInlineEnd = inlineStartIsBottom ? -1d : 1d;

            var seen = 0;

            for (var i = 0; i < lineBox.Words.Count; i++)
            {
                if (i > 0 && IsJustificationOpportunity(lineBox.Words[i - 1], lineBox.Words[i]))
                    seen++;

                lineBox.Words[i].Top += anchor + towardInlineEnd * leftover * seen / opportunities;
            }
        }

        /// <summary>
        /// The vertical counterpart of <see cref="ApplyBidiReordering"/>: UAX#9 L2 (visual reordering) + L4
        /// (mirroring) for a vertical box's column, reordering along the inline axis (physical Y) instead
        /// of physical X.
        /// </summary>
        /// <remarks>
        /// Not a simple <c>Left</c>&#8594;<c>Top</c> port: raw physical <see cref="CssRect.Top"/> is not
        /// monotonic in document order for vertical+<c>direction: rtl</c> content (natural placement there
        /// already flushes to physical-bottom - see <see cref="ApplyVerticalTextAlignment"/>'s own remarks),
        /// so every word's physical <c>Top</c> is normalized to a logical distance from the column's own
        /// inline-start edge before the distances between the words are taken, and converted back to physical
        /// <c>Top</c> once each word's new position is known - exactly the quantity the original
        /// placement loop's own <c>inlineOffset</c> held before <see cref="WritingModeFrame.ToPhysical(Rect)"/>
        /// converted it, so it is guaranteed monotonically non-decreasing in document order regardless of
        /// direction, both here and after <see cref="ApplyVerticalTextAlignment"/> has already run (flush/
        /// center only add one uniform shift to every word; justify rebuilds positions via a walk that is
        /// itself monotonic in document order by construction).
        /// </remarks>
        private static void ApplyVerticalBidiReordering(CssLineBox lineBox, WritingModeFrame finalFrame,
            double clientTop, double clientBottom)
        {
            if (lineBox.Words.Count == 0) return;

            double ToLogicalOffset(CssRect w) => finalFrame.InlineStartIsBottom
                ? clientBottom - w.Bottom
                : w.Top - clientTop;

            double ToTop(double logicalOffset, CssRect w) => finalFrame.InlineStartIsBottom
                ? clientBottom - logicalOffset - w.Height
                : clientTop + logicalOffset;

            // An atomic inline-level box is a word of the column (CssRectAtomicInline).
            var items = lineBox.Words.ConvertAll(static word => new LineItem(word, null));
            var levels = LevelsOf(items, lineBox.OwnerBox);
            var slots = lineBox.Words.ConvertAll(ToLogicalOffset).ToArray();
            var lengths = lineBox.Words.ConvertAll(static word => word.Height).ToArray();

            var runs = LineReordering.Order(levels, items.ConvertAll(static item => item.SeparatorLevel).ToArray());

            // The natural placement follows the paragraph's own direction along the column from its inline start, whichever end that is.
            var paragraphIsRtl = lineBox.OwnerBox.Direction.Value == DirectionMode.Rtl;
            if (runs.Count == 1 && !runs[0].IsRtl && !paragraphIsRtl) return;

            // The side a box opens on is the line's left in a left-to-right paragraph and its right in a right-to-left one: the top of the column or its bottom, or under
            // sideways-lr, whose lines are turned the other way, its bottom or its top.
            var edges = MeasureInlineBoxEdges(lineBox, items, slots, lengths, opensOnTheLeft: !paragraphIsRtl,
                box => ReferenceEquals(box.FirstHostingLineBox, lineBox) ? InlineAxisSpacing(box, top: !finalFrame.InlineStartIsBottom) : 0,
                box => ReferenceEquals(box.LastHostingLineBox, lineBox) ? InlineAxisSpacing(box, top: finalFrame.InlineStartIsBottom) : 0);

            LineReordering.Place(runs, lengths, edges.Gaps, edges.Boxes, (index, offset) =>
            {
                var word = lineBox.Words[index];
                MirrorWordTextIfNeeded(word, levels[index], mirror: (levels[index] & 1) == 1);

                // Counted from the left, a right-to-left paragraph begins where its words end in the flow.
                word.Top = ToTop(paragraphIsRtl ? edges.End - offset - word.Height : edges.Start + offset, word);
            });
        }

        /// <summary>
        /// The initial <c>vertical-align</c>, used where a box's own declared value must not be read as an
        /// inline alignment — see <see cref="ApplyVerticalAlignment"/>'s table-cell case.
        /// </summary>
        private static readonly CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>> BaselineVerticalAlign =
            CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>>.FromValue(
                Keywords.Baseline, new CssKeywordOrValue<VerticalAlignment, LengthOrCalc>(VerticalAlignment.Baseline, null));

        private static CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>> EffectiveVerticalAlignOf(
            CssBox box, CssLineBox lineBox, out CssBox styledBox)
        {
            var ownerBox = lineBox.OwnerBox;

            // The walk stops at the box that owns the line: what it declares says how IT sits in its own
            // parent's line, and the box above it is not on this line at all. A generated ::before/::after
            // (no HtmlTag) holding its own text, absolutely positioned inside an inline-flex, used to walk
            // past itself to that container and take the container's `vertical-align`, which moved the
            // pseudo-element's text off its box by the container's alignment.
            styledBox = box;
            while (!HasStyleOfItsOwn(styledBox) && styledBox.ParentBox is not null
                   && !ReferenceEquals(styledBox, ownerBox))
                styledBox = styledBox.ParentBox;

            if (ReferenceEquals(lineBox, ownerBox.LineBoxes.FirstOrDefault())
                && ownerBox.ResolvedFirstLineStyle is { } firstLineStyle
                && firstLineStyle.VerticalAlign != ownerBox.VerticalAlign)
            {
                return firstLineStyle.VerticalAlign;
            }

            // The owner's own value says how the owner sits in its parent's line, not how its content sits in
            // its own lines (CSS 2.1 §10.8.1): the property does not apply to a block, and a table cell's and an inline-block's inner lines are baseline.
            return styledBox.DerivedStyle.ActualDisplay == Keywords.TableCell || ReferenceEquals(styledBox, ownerBox)
                ? BaselineVerticalAlign
                : styledBox.VerticalAlign;
        }

        /// <summary>
        /// Applies vertical alignment to the linebox
        /// </summary>
        /// <param name="lineBox"></param>
        private static void ApplyVerticalAlignment(CssLineBox lineBox)
        {
            // Where the flow left this line's content: every word on it was placed at the line's own
            // top, so this is the line box's top edge (less any border/padding UpdateRectangle folded
            // into a rectangle). Every case below is expressed as an offset from it, which is what lets
            // a line the flow gave no baseline to - an empty one, or one from the vertical-writing-mode
            // engine - fall through unchanged.
            var flowTop = double.MinValue;

            foreach (var box in lineBox.Rectangles.Keys)
            {
                flowTop = Math.Max(flowTop, lineBox.Rectangles[box].Top);
            }

            // An atomic inline contributes its whole margin box around its baseline (CSS 2.1
            // §10.8.1), not just the font metrics its phantom word inherited. A replaced element's
            // baseline is its bottom margin edge. A text-bearing inline-block instead uses the
            // baseline of its last in-flow line box while overflow is visible. FlowBox lays
            // the inline-block's words down inside its top border and padding, but those words also feed
            // the surrounding line's ordinary font extent. If a plain text sibling follows, its earlier
            // FlowTop wins and the baseline below used to ignore the atomic box's top inset; alignment
            // then pulled the inline-block upward by exactly border-top + padding-top, into the preceding
            // block. Fold the atomic margin-box distances into the shared extent before resolving that
            // baseline, so surrounding text moves down to the inline-block's internal baseline instead.
            var baselineExtent = lineBox.BaselineAlignedExtent ?? lineBox.BaselineExtent;
            var baselineOrigin = lineBox.FlowTop ?? flowTop;

            foreach (var (box, rect) in lineBox.Rectangles)
            {
                // Baseline-relative alignments (baseline itself, sub, super, a length or percentage) place the
                // box by its baseline and so size the line around it; top, bottom, middle and the text-*
                // keywords align to something else and are handled with the line's edges below.
                var atomicAlign = EffectiveVerticalAlignOf(box, lineBox, out _).Value;
                if (!atomicAlign.IsValue && atomicAlign.Keyword is not (VerticalAlignment.Baseline or VerticalAlignment.Sub
                        or VerticalAlignment.Super))
                {
                    continue;
                }

                if (AtomicInlineBaselineOf(box, lineBox, rect) is not { } atomicBaseline) continue;

                var marginTop = rect.Top - box.ActualMarginTop;
                var marginBottom = rect.Bottom + box.ActualMarginBottom;

                var atomicExtent = RaisedBy(
                    new LineBoxExtent(atomicBaseline - marginTop, marginBottom - atomicBaseline),
                    CumulativeRaiseOf(box, lineBox.OwnerBox));

                if (EdgeAlignedInlineAround(box, lineBox.OwnerBox) is { } around) lineBox.HoldEdgeAlignedText(around, atomicExtent);
                else baselineExtent = baselineExtent is { } held ? held.Union(atomicExtent) : atomicExtent;

                // Replaced words are initially placed at FlowTop without their vertical margins. Their
                // top margin therefore belongs below that origin and alignment moves the border box down
                // by it. Inline-block rectangles already include their flow-relative vertical position,
                // so retain the older margin-edge origin for those.
                if (!box.IsImage)
                    baselineOrigin = Math.Min(baselineOrigin, marginTop);
            }

            if (baselineExtent is { } alignedExtent)
            {
                lineBox.BaselineAlignedExtent = alignedExtent;
                baselineExtent = StepExtent(lineBox.OwnerBox, IncludeEdgeAlignedHeights(alignedExtent, lineBox));
            }

            lineBox.BaselineExtent = baselineExtent;

            // CSS 2.1 §10.8.1: the line box's baseline sits AboveBaseline below its top, and every
            // inline box on it hangs its own content area from that one baseline - so a box whose font
            // is smaller than the line's tallest moves DOWN to meet it, rather than staying flush with
            // the line's top as it did while this engine had no baseline of its own. Corrected below by
            // the same floor the boxes themselves get, so this names the baseline they actually sit on.
            lineBox.BaselineY = baselineExtent is { } lineExtent
                ? baselineOrigin + lineExtent.AboveBaseline
                : null;

            // How far a box has to move from where the flow left it to sit on this line's baseline.
            // Zero for anything the baseline does not govern: a line with no baseline at all, or a box
            // that has neither text nor atomic replaced content on this line.
            //
            // Expressed as a shift of the whole box - rectangle and words together, via
            // OffsetBoxWithinLine - rather than as an absolute top for its words alone. An inline box's
            // rectangle IS its content area plus its border and padding (CssLineBox.UpdateRectangle), so
            // moving the words out from under it detaches a padded inline-block's label from its own
            // padding box, which is exactly what happened when this set word tops directly.
            // The box's own first word, wherever in its subtree it sits: an inline box that holds no text
            // directly (a <span> around an anonymous text box, an inline-block around its label) still has
            // to move with the content it wraps, or its background and border part company with the words
            // inside it. Null means the baseline does not govern this box at all.
            double? BaselineShiftOf(CssBox box)
            {
                if (lineBox.BaselineY is not { } baselineY) return null;

                // An atomic inline is aligned by its own box (AtomicInlineBaselineOf), and it is atomic,
                // so everything within it moves by ITS delta: the walk starts at the box itself and
                // continues through its ancestors, and a descendant on this line takes the enclosing
                // box's shift rather than deriving one of its own from its own font metrics. Letting a
                // descendant derive its own put an `overflow: hidden` inline-block's clip and the text
                // inside it in different places, and the box then painted completely empty - its words
                // were clipped away (Chrome keeps them, and so does the baseline_alignment showcase).
                for (var atomic = box; atomic is not null; atomic = atomic.ParentBox)
                {
                    // The box establishing this line's formatting context bounds the walk: it takes no
                    // place on its own line, and nothing above it is on this line at all.
                    if (ReferenceEquals(atomic, lineBox.OwnerBox)) break;

                    if (atomic.DerivedStyle.ActualDisplay is not (Keywords.InlineBlock or Keywords.InlineFlex or Keywords.InlineGrid or Keywords.InlineTable)) continue;
                    if (!lineBox.Rectangles.TryGetValue(atomic, out var atomicRect)) continue;
                    if (AtomicInlineBaselineOf(atomic, lineBox, atomicRect) is not { } atomicBaseline) continue;

                    return baselineY - atomicBaseline;
                }

                if (FirstNonReplacedWordOf(box, lineBox) is { } word)
                    return baselineY - (word.FirstLineStyle ?? word.OwnerBox).ActualFont.Ascent - word.Top;

                // Replaced content aligns its bottom margin edge with the shared baseline. Use the
                // replaced word's owner even while visiting an inline ancestor around it: both the
                // descendant's word/rectangle and the ancestor's bubbled decoration rectangle then
                // receive the same delta, so a wrapping span's background stays attached.
                if (FirstReplacedWordOf(box, lineBox) is { } replaced
                    && lineBox.Rectangles.TryGetValue(replaced.OwnerBox, out var replacedRect))
                {
                    return baselineY - (replacedRect.Bottom + (ReferenceEquals(replaced.OwnerBox, lineBox.OwnerBox) ? 0 : replaced.OwnerBox.ActualMarginBottom));
                }

                return null;
            }

            // A ::first-line rule's vertical-align (if it sets one) applies to everything on the
            // target's first formatted line, overriding each box's own value - ::first-line has no
            // synthesized box of its own to carry a per-box override, and unlike font/color/spacing
            // (resolved per-word in FlowBox/PaintWords), vertical-align is inherently a whole-line
            // concept already (this method itself runs once per line), so the simplest, most direct
            // application is a single line-wide override rather than per-word plumbing.
            //
            var boxes = new List<CssBox>(lineBox.Rectangles.Keys);

            // Snapshot the line's own top/bottom extents up front, from the original (pre-alignment)
            // rectangles - same convention this method already uses for "baseline" above, so every
            // case below aligns against the line's original geometry rather than a value some earlier
            // box in this loop already shifted.
            // Seeded from the line box itself, not only from its rectangles: since a word is placed on
            // its baseline, those rectangles sit half a leading below the line's top and end half a
            // leading above its bottom, so reading them alone would align `vertical-align: top` to the
            // topmost INK rather than to the line box §10.8.1 defines it against. The rectangles are
            // still folded in because top/bottom-aligned content can reach past the baseline extent,
            // and because replaced content grows the open line through MaxBottom before its margin-box
            // extent is folded into the closed line above.
            var lineTop = lineBox.FlowTop ?? double.MaxValue;
            var lineBottom = lineBox.FlowTop is { } lineBoxTop && lineBox.BaselineExtent is { } boxExtent
                ? lineBoxTop + boxExtent.Height
                : double.MinValue;

            // With a line box of its own (FlowTop and an extent), the rectangles are NOT folded in: the extent already holds the strut, every
            // box's contribution and the edge-aligned atomics, and a text box's content area may overflow the line box (negative leading, or the
            // font's content area being taller than its `normal` line) without growing it. Folding that overflow in aligned a top-aligned
            // inline-block to the topmost ink, a fraction of a point above the line top.
            if (lineBox.FlowTop is null || lineBox.BaselineExtent is null)
            {
                foreach (var box in boxes)
                {
                    var r = lineBox.Rectangles[box];
                    lineTop = Math.Min(lineTop, r.Top);
                    lineBottom = Math.Max(lineBottom, r.Bottom);
                }
            }

            // Resolved for every box up front, for the same reason lineTop/lineBottom are: each delta is
            // measured from where the FLOW left that box's words, and the loop below moves them. Reading
            // it lazily let a box whose words had already been shifted by its own descendant's turn
            // measure against the shifted position and conclude it had nowhere to go - which detached a
            // padded inline-block's border box from the label inside it.
            var baselineDeltas = new Dictionary<CssBox, double>(boxes.Count);

            // A `line-height` shorter than the font makes the leading negative, and §10.8 then has the
            // content area overflow its line box on BOTH sides (CSS 2.1 §10.8.1). This used to be floored
            // at the line's own top - both here and in HalfLeadingOffsetOf's own flow-time placement -
            // because Fragmentation.FragmentEmitter decided which fragmentainer a word belonged to from
            // the word's own rectangle, and ink escaping above its line box escaped the fragmentainer the
            // line was placed in. The emitter now resolves a word's fragmentainer through the line that
            // owns it (FragmentEmitter.ClaimsLine, keyed by CssRect.Line) rather than the word's own
            // rectangle, so a line's content is claimed as one unit regardless of where its ink actually
            // sits - the floor's only reason to exist is gone, and baseline alignment is free to place
            // content above the line box exactly as a length/percentage vertical-align offset already
            // could.
            foreach (var box in boxes)
            {
                baselineDeltas[box] = BaselineShiftOf(box) ?? 0;
            }

            // What an edge-aligned atomic inline-level box (vertical-align top, bottom, middle, text-top, text-bottom) moves by, from the geometry before any
            // box moved. Its contents are inside it, in a formatting context of their own: they travel with the box, rather than each being aligned to
            // this line on its own (which put the text of a bottom-aligned inline-block at the line's bottom, under the box's top).
            Dictionary<CssBox, double>? edgeAlignedAtomicDeltas = null;
            foreach (var box in boxes)
            {
                if (box.DerivedStyle.ActualDisplay is not (Keywords.InlineBlock or Keywords.InlineFlex or Keywords.InlineGrid)
                    || ReferenceEquals(box, lineBox.OwnerBox))
                {
                    continue;
                }

                var atomicAlign = EffectiveVerticalAlignOf(box, lineBox, out var atomicStyled);
                if (atomicAlign.Value.IsValue || atomicAlign.Value.Keyword is VerticalAlignment.Baseline or VerticalAlignment.Sub or VerticalAlignment.Super)
                    continue;

                (edgeAlignedAtomicDeltas ??= [])[box] = VerticalAlignDeltaOf(lineBox, atomicAlign, atomicStyled, lineBox.Rectangles[box],
                    baselineDeltas[box], lineTop, lineBottom, flowTop) - EnclosingRaiseOf(atomicStyled, lineBox.OwnerBox);
            }

            foreach (var box in boxes)
            {
                var rect = lineBox.Rectangles[box];

                if (edgeAlignedAtomicDeltas is not null)
                {
                    // The nearest edge-aligned atomic box this one is inside (or is): all of it moves by that box's own delta.
                    CssBox? atomicOwner = null;
                    for (var ancestor = box; ancestor is not null && !ReferenceEquals(ancestor, lineBox.OwnerBox); ancestor = ancestor.ParentBox)
                    {
                        if (edgeAlignedAtomicDeltas.ContainsKey(ancestor)) atomicOwner = ancestor;
                    }

                    if (atomicOwner is not null)
                    {
                        OffsetBoxWithinLine(lineBox, box, edgeAlignedAtomicDeltas[atomicOwner]);
                        continue;
                    }
                }

                // "box" here may be an anonymous text-node box rather than the real element
                // vertical-align was declared on (e.g. for "<span style='vertical-align:top'>text
                // </span>", the word's owner is an anonymous child of the span, which never goes
                // through its own CSS cascade and so never gets its own vertical-align declaration -
                // since vertical-align is CSS-spec Inherited: no (CSS 2.1 §10.8.1), an anonymous box's
                // own VerticalAlign always stays at the initial "baseline" regardless of what its
                // originating element declared. Walk up to the nearest ancestor that has an HtmlTag
                // (the same walk TextTop/TextBottom below already needs, for the same reason) to read
                // the value the author actually declared. A synthesized ::marker box stops the walk at
                // itself instead of continuing to its owning <li> - unlike an anonymous text-node
                // wrapper, it IS the thing vertical-align should apply to (CssBoxMarker sets its own
                // VerticalAlign for a list-style-position: inside shape marker, to center it in the
                // line the way an outside marker's own hand-computed position already does).
                var effectiveVerticalAlign = EffectiveVerticalAlignOf(box, lineBox, out var styledBoxForVerticalAlign);

                // A length/percentage (CSS 2.1 §10.8.1, issue #603) raises (positive) or lowers
                // (negative) the box by this distance from its own baseline - a percentage resolves
                // against the styled box's own line-height, mirroring sub/super's own baseline-relative
                // offset below rather than any of the line-extent-relative cases.
                // The offsets of the inlines enclosing the styled box carry it along too (§10.8.1: each is
                // relative to its parent's baseline, which is itself raised), the same sum that sized the line.
                var enclosingRaise = EnclosingRaiseOf(styledBoxForVerticalAlign, lineBox.OwnerBox);

                // In an inline aligned to an edge of the line everything counts from the baseline of that inline.
                if (EdgeAlignedInlineAround(styledBoxForVerticalAlign, lineBox.OwnerBox) is { } edgeAligned && lineBox.BaselineY is { } lineBaseline
                    && lineBox.EdgeAlignedText.TryGetValue(edgeAligned, out var aligned))
                {
                    var ownBaseline = edgeAligned.VerticalAlign.Value.Keyword is VerticalAlignment.Top ? lineTop + aligned.AboveBaseline : lineBottom - aligned.BelowBaseline;
                    enclosingRaise = (ReferenceEquals(edgeAligned, styledBoxForVerticalAlign) ? 0 : enclosingRaise) - (ownBaseline - lineBaseline);

                    if (ReferenceEquals(edgeAligned, styledBoxForVerticalAlign))
                    {
                        OffsetBoxWithinLine(lineBox, box, baselineDeltas[box] - enclosingRaise);
                        continue;
                    }
                }

                OffsetBoxWithinLine(lineBox, box, VerticalAlignDeltaOf(
                    lineBox, effectiveVerticalAlign, styledBoxForVerticalAlign, rect, baselineDeltas[box], lineTop, lineBottom, flowTop)
                    - enclosingRaise);
            }
        }

        /// <summary>
        /// How far an inline box has to move from where the flow left it for its <c>vertical-align</c>
        /// (CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visudet.html#propdef-vertical-align">§10.8.1</see>),
        /// the arithmetic <see cref="ApplyVerticalAlignment"/> applies to every box on a line - and the one
        /// an empty positioned inline's containing block takes too, so the two cannot disagree
        /// (<see cref="EmptyInlineContainingBlockFor"/>).
        /// </summary>
        /// <param name="lineBox">the line the box sits on</param>
        /// <param name="verticalAlign">the box's effective <c>vertical-align</c></param>
        /// <param name="styledBox">the element <paramref name="verticalAlign"/> was declared on</param>
        /// <param name="rect">the box's rectangle where the flow left it</param>
        /// <param name="baselineDelta">the shift that puts the box's own baseline on the line's</param>
        /// <param name="lineTop">the line's top edge, from its pre-alignment geometry</param>
        /// <param name="lineBottom">the line's bottom edge, from its pre-alignment geometry</param>
        /// <param name="flowTop">where the flow left the line's content, the fallback baseline</param>
        private static double VerticalAlignDeltaOf(
            CssLineBox lineBox,
            CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>> verticalAlign,
            CssBox styledBox,
            Rect rect,
            double baselineDelta,
            double lineTop,
            double lineBottom,
            double flowTop)
        {
            // A length/percentage (CSS 2.1 §10.8.1, issue #603) raises (positive) or lowers
            // (negative) the box by this distance from its own baseline - a percentage resolves
            // against the styled box's own line-height, mirroring sub/super's own baseline-relative
            // offset below rather than any of the line-extent-relative cases.
            if (verticalAlign.Value is { IsValue: true, Value: { } lengthOrCalc })
            {
                return baselineDelta - CssValueParser.ParseLength(lengthOrCalc, styledBox.ActualLineHeight, styledBox);
            }

            var alignsMarginBox = (styledBox.IsImage || DomUtils.IsAtomicInline(styledBox)) && !ReferenceEquals(styledBox, lineBox.OwnerBox);

            // The box of an inline that is aligned is as tall as its line-height, whatever its font, padding and border are.
            if (!alignsMarginBox && lineBox.BaselineY is not null
                && verticalAlign.Value.Keyword is VerticalAlignment.Middle or VerticalAlignment.TextTop or VerticalAlignment.TextBottom)
            {
                return baselineDelta - OwnRaiseOf(styledBox);
            }

            //Important notes on http://www.w3.org/TR/CSS21/tables.html#height-layout
            switch (verticalAlign.Value.Keyword)
            {
                case VerticalAlignment.Sub:
                    return baselineDelta + SubscriptShiftOf((styledBox.ParentBox ?? styledBox).ActualFont);
                case VerticalAlignment.Super:
                    return baselineDelta - SuperscriptShiftOf((styledBox.ParentBox ?? styledBox).ActualFont);
                case VerticalAlignment.Top:
                    return lineTop + (alignsMarginBox ? styledBox.ActualMarginTop : 0) - rect.Top;
                case VerticalAlignment.Bottom:
                    return lineBottom - (alignsMarginBox ? styledBox.ActualMarginBottom : 0) - rect.Bottom;
                case VerticalAlignment.Middle:
                    // The box's vertical midpoint on the parent's baseline plus half the parent's x-height. A replaced element is aligned by its margin box,
                    // whose midpoint is below the border box's by half the difference of its margins.
                    return (lineBox.BaselineY ?? flowTop) - XHeightOf((styledBox.ParentBox ?? styledBox).ActualFont) / 2
                           - (rect.Top + rect.Height / 2 + (alignsMarginBox ? (styledBox.ActualMarginBottom - styledBox.ActualMarginTop) / 2 : 0));
                case VerticalAlignment.TextTop:
                case VerticalAlignment.TextBottom:
                    // Align with the top/bottom of the parent's font box, per CSS1 §5.6.11 - not
                    // the line's own extents (that's top/bottom above), so this references the
                    // parent element's own ActualFont rather than lineTop/lineBottom.
                    var referenceFont = (styledBox.ParentBox ?? styledBox).ActualFont;
                    // The parent's own content area, hung from the line's baseline - not from this
                    // box's baseline-aligned top, which is already offset by this box's own ascent.
                    var fontTop = (lineBox.BaselineY ?? flowTop) - referenceFont.Ascent;
                    var target = verticalAlign.Value.Keyword == VerticalAlignment.TextTop
                        ? fontTop + (alignsMarginBox ? styledBox.ActualMarginTop : 0)
                        : fontTop + referenceFont.Height - rect.Height - (alignsMarginBox ? styledBox.ActualMarginBottom : 0);
                    return target - rect.Top;
                default:
                    // baseline, and PeachBaselineMiddle (the deprecated img align=middle sentinel -
                    // see Keywords.PeachBaselineMiddle - has no distinct inline-layout effect,
                    // matching its pre-existing behavior before this typed-storage conversion).
                    return baselineDelta;
            }
        }

        /// <summary>
        /// How far below its line box's top <paramref name="word"/>'s own content area sits — the
        /// half-leading CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visudet.html#leading">§10.8.1</see>
        /// puts above it, measured against the line's extent so far.
        /// </summary>
        /// <remarks>
        /// Can be negative: a <c>line-height</c> shorter than the font makes the leading negative, and
        /// §10.8.1 has the content area overflow the line box on both sides - this used to be floored at
        /// zero because <c>Fragmentation.FragmentEmitter</c> decided which fragmentainer a word belonged
        /// to from the word's own rectangle, and upward-escaping ink would escape the fragmentainer the
        /// line was placed in. The emitter now resolves a word's fragmentainer through the line that owns
        /// it instead (<c>FragmentEmitter.ClaimsLine</c>, keyed by <see cref="CssRect.Line"/>), so a line's
        /// content is claimed as one unit regardless of where its ink sits, and the floor has nothing left
        /// to protect.
        /// <para>
        /// Zero for replaced and atomic inline content, which §10.8 sizes and aligns from the element's
        /// own margin box rather than from font metrics; <see cref="ApplyVerticalAlignment"/> handles it
        /// after the line closes.
        /// </para>
        /// </remarks>
        private static double HalfLeadingOffsetOf(CssRect word, CssLineBox lineBox)
        {
            if (word.IsImage || lineBox.BaselineExtent is not { } extent) return 0;

            var ascent = (word.FirstLineStyle ?? word.OwnerBox).ActualFont.Ascent;

            return extent.AboveBaseline - ascent;
        }

        /// <summary>
        /// The first word of <paramref name="box"/>'s own subtree on <paramref name="lineBox"/> that is
        /// not replaced/atomic content, or null when it has none there — which is what
        /// <see cref="ApplyVerticalAlignment"/> both measures a box's baseline offset from and uses to
        /// decide whether the baseline governs it at all.
        /// </summary>
        /// <remarks>
        /// Null for a box whose content on this line is entirely replaced/atomic — that case is found
        /// separately by <see cref="FirstReplacedWordOf"/> and aligned from its bottom margin edge.
        /// </remarks>
        private static CssRect? FirstNonReplacedWordOf(CssBox box, CssLineBox lineBox)
        {
            foreach (var word in lineBox.Words)
            {
                if (word.IsImage) continue;

                for (var owner = word.OwnerBox; owner is not null; owner = owner.ParentBox)
                {
                    if (ReferenceEquals(owner, box)) return word;
                }
            }

            return null;
        }

        /// <summary>The text entry or drop-down <paramref name="box"/> is, when it is an inline-block on a line of <paramref name="lineOwner"/>'s: those sit on their line of
        /// text (<see cref="CssBoxFormField.HasTextLineBaseline"/>). A control that is a block of its own (positioned, or <c>display: block</c>) is not on a line of anyone's, so
        /// its own line takes it by its bottom edge like any replaced content.</summary>
        private static CssBoxFormField? SitsOnItsTextLine(CssBox box, CssBox lineOwner) =>
            box is CssBoxFormField { HasTextLineBaseline: true } control && !ReferenceEquals(control, lineOwner)
            && control.DerivedStyle.ActualDisplay == Keywords.InlineBlock ? control : null;

        /// <summary>
        /// Where CSS 2.1 <see href="https://www.w3.org/TR/CSS21/visudet.html#line-height">§10.8.1</see>
        /// puts <paramref name="box"/>'s own baseline, given the rectangle <paramref name="rect"/> the
        /// flow left it at on <paramref name="lineBox"/> — or null when <paramref name="box"/> is not an
        /// atomic inline at all, so the line's shared baseline governs it through its font metrics
        /// instead. The one place the rule lives: <see cref="ApplyVerticalAlignment"/> reads it twice,
        /// once to size the closed line around the box and once to decide how far the box has to move,
        /// and the two must not be able to disagree.
        /// </summary>
        /// <remarks>
        /// The four cases §10.8.1 distinguishes, in the order it distinguishes them:
        /// <list type="bullet">
        /// <item>A replaced element (<see cref="CssBox.IsImage"/> — the engine's atomic replaced flag,
        /// shared by raster images, inline SVG, MathML, form controls and vector shape markers) is
        /// aligned by its <b>bottom margin edge</b>.</item>
        /// <item>So is an <c>inline-block</c> whose <c>overflow</c> is not <c>visible</c>, whether or not
        /// it has in-flow line boxes of its own.</item>
        /// <item>An <c>inline-block</c> that was laid out as a genuine atomic unit
        /// (<see cref="FlowAtomicBlockContentChild"/>) holds its content in line boxes of its own, and
        /// the <b>last</b> of those carries the baseline §10.8.1 asks for.</item>
        /// <item>An <c>inline-block</c> whose inlines-only content this engine flowed into the
        /// surrounding line instead has no line box of its own to read, so the baseline is
        /// reconstructed from the content it put on this line — but only while this line both opens and
        /// closes it, since the rule names the box's <i>last</i> line and a box spanning two of the
        /// parent's lines does not have it here.</item>
        /// </list>
        /// With no in-flow line box at all — an empty box — §10.8.1 falls back to the bottom margin edge
        /// again, which is also what lets a tall empty box grow the line <i>above</i> the baseline rather
        /// than merely being moved once the line's height was settled.
        /// </remarks>
        private static double? AtomicInlineBaselineOf(CssBox box, CssLineBox lineBox, Rect rect)
        {
            // A box that ESTABLISHES this line's formatting context takes no place on it. FlowBox
            // iterates a block over itself, so an inline-block laid out atomically appears among the
            // rectangles of its own lines; reading its last line's baseline back there would align every
            // line inside it to the last one, spreading its own content apart and out of its box.
            if (ReferenceEquals(box, lineBox.OwnerBox)) return null;

            // A text entry or drop-down is one line of text in a box, and an inline-block's baseline is its last line box's (HTML renders it as an
            // inline-block depicting a one-line text control), so it sits on its text rather than on its bottom edge like a checkbox or an image.
            if (SitsOnItsTextLine(box, lineBox.OwnerBox) is { } textControl) return textControl.TextLineBaseline(rect);

            if (box.IsImage) return rect.Bottom + box.ActualMarginBottom;

            // Layout containment gives the box no baseline of its own (css-contain-2 §3.2), so it is aligned by its bottom margin edge, as a replaced element is.
            if (box.DerivedStyle.ActualDisplay is Keywords.InlineBlock or Keywords.InlineFlex or Keywords.InlineGrid or Keywords.InlineTable && DomUtils.AppliesLayoutContainment(box))
                return rect.Bottom + box.ActualMarginBottom;

            // An inline flex or grid container's baseline is its first item's first line's (css-flexbox-1 §8.5, css-grid-1 §6.1); with no text in any item it is
            // synthesized from the bottom margin edge, as for a replaced element.
            if (box.DerivedStyle.ActualDisplay is Keywords.InlineFlex or Keywords.InlineGrid)
                return FirstOwnLineBaselineOf(box) ?? rect.Bottom + box.ActualMarginBottom;

            // An inline table's is that of its first row, not of its last line (CSS 2.1 section 10.8.1).
            if (box.DerivedStyle.ActualDisplay == Keywords.InlineTable)
                return FirstRowBaselineOf(box) ?? rect.Bottom + box.ActualMarginBottom;

            if (box.DerivedStyle.ActualDisplay != Keywords.InlineBlock) return null;
            if (box.Overflow.Value != Overflow.Visible) return rect.Bottom + box.ActualMarginBottom;

            // The lines of an orthogonal flow run across this line's axis, so none of them is a baseline of it (css-writing-modes-4 section 4.1).
            if (box.WritingMode.Value.IsVertical() != lineBox.OwnerBox.WritingMode.Value.IsVertical()) return rect.Bottom + box.ActualMarginBottom;

            if (LastOwnLineBaselineOf(box) is { } ownBaseline) return ownBaseline;

            if (FirstNonReplacedWordOf(box, lineBox) is { } word
                && ReferenceEquals(box.FirstHostingLineBox, lineBox)
                && ReferenceEquals(box.LastHostingLineBox, lineBox))
            {
                return word.Top + (word.FirstLineStyle ?? word.OwnerBox).ActualFont.Ascent;
            }

            return HasWordOnLine(box, lineBox) ? null : rect.Bottom + box.ActualMarginBottom;
        }

        /// <summary>
        /// The baseline of the first row of <paramref name="table"/>: that of its cells aligned to the baseline, or, with none, the bottom content edge of its lowest cell
        /// (CSS 2.1 section 17.5.3). Null when the table has no row.
        /// </summary>
        internal static double? FirstRowBaselineOf(CssBox table)
        {
            foreach (var child in table.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay is Keywords.TableHeaderGroup or Keywords.TableRowGroup or Keywords.TableFooterGroup)
                {
                    if (FirstRowBaselineOf(child) is { } inGroup) return inGroup;
                    continue;
                }

                if (child.DerivedStyle.ActualDisplay != Keywords.TableRow) continue;

                double? aligned = null, lowest = null;
                foreach (var cell in child.Boxes)
                {
                    if (!cell.IsTableCell) continue;

                    if (cell.CellAlignment is not (VerticalAlignment.Top or VerticalAlignment.Middle or VerticalAlignment.Bottom))
                        aligned = Math.Max(aligned ?? double.MinValue, cell.Location.Y + CellBaselineInfo(cell).Ascent);

                    lowest = Math.Max(lowest ?? double.MinValue, cell.ActualBottom - cell.ActualBorderBottomWidth - cell.ActualPaddingBottom);
                }

                if ((aligned ?? lowest) is { } baseline) return baseline;
            }

            return null;
        }

        /// <summary>
        /// The baseline of the first line box in <paramref name="box"/>'s own normal flow, or null when it holds none. That of a flex or grid container is the one of
        /// its <see cref="CssBox.BaselineItem"/>, and an item without a line has it at the bottom of its border box.
        /// </summary>
        internal static double? FirstOwnLineBaselineOf(CssBox box)
        {
            if (box.BaselineItem is { } item) return FirstOwnLineBaselineOf(item) ?? item.ActualBottom;

            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None) continue;
                if (child.Position.Value is PositionMode.Absolute or PositionMode.Fixed) continue;
                if (child.Float.Value is not Floating.None) continue;

                // A picture on a block of its own has no line and no baseline, except that a flex or grid container takes the bottom of its first item.
                if (child.IsReplacedBlockWrapper && box.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid)) continue;

                if (child.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.InlineTable && FirstRowBaselineOf(child) is { } ofItsRow) return ofItsRow;

                if (FirstOwnLineBaselineOf(child) is { } nested) return nested;
            }

            foreach (var line in box.LineBoxes)
            {
                if (line.BaselineY is { } baselineY && !LineHasLostItsWords(line)) return baselineY;
            }

            return null;
        }

        // A line box left over from an earlier layout of its box, whose words have since been flowed onto another line (see LastOwnLineBaselineOf).
        private static bool LineHasLostItsWords(CssLineBox line)
        {
            if (line.Words.Count == 0) return false;

            foreach (var word in line.Words)
            {
                if (ReferenceEquals(word.Line, line)) return false;
            }

            return true;
        }

        /// <summary>
        /// The baseline of the last line box in <paramref name="box"/>'s own normal flow — the quantity
        /// CSS 2.1 §10.8.1 names for a baseline-aligned <c>inline-block</c> — or null when it holds none,
        /// which is the ordinary case here: an inline-block whose inlines-only content this engine flowed
        /// into the surrounding formatting context owns no line box anywhere in its subtree.
        /// </summary>
        /// <remarks>
        /// Walks the subtree back-to-front, since "last line box" is the last one in document order and a
        /// box laid out atomically holds its lines on the block-level descendants inside it rather than on
        /// itself. Out-of-flow and floated descendants are skipped: §10.8.1 says <i>in the normal flow</i>,
        /// and a float hanging below the box's own content would otherwise supply the baseline.
        /// </remarks>
        internal static double? LastOwnLineBaselineOf(CssBox box)
        {
            // A block-level replaced element (`img { display: block }`) is not a line box and has no baseline: the inline-block around it rests on its
            // bottom margin edge, so the strut's descent stays below it - the logo in a header link, 72px of image in a 79px line. The line this
            // engine gives such an image to lay it out on is not one of the inline-block's own.
            if (box.IsReplacedBlockWrapper) return null;

            for (var i = box.Boxes.Count - 1; i >= 0; i--)
            {
                var child = box.Boxes[i];

                if (child.DerivedStyle.ActualDisplay == Keywords.None) continue;
                if (child.Position.Value is PositionMode.Absolute or PositionMode.Fixed) continue;
                if (child.Float.Value is not Floating.None) continue;
                // A ruby column is on the line by its base, not by the annotation after it.
                if (box.IsRubyColumn && i > 0) continue;
                // The lines in a table are in the flows of its cells. Browsers let an inline-block rest on its bottom margin edge rather than on a row.
                if (child.DerivedStyle.ActualDisplay is Keywords.Table) continue;
                // A scrolling block shows an unknown part of its lines, and its bottom margin edge stands for them as an inline-block's own does.
                if (child.Overflow.Value is Overflow.Hidden or Overflow.Scroll or Overflow.Auto) return child.ActualBottom + child.ActualMarginBottom;
                // The lines of a flex or grid container are in its items, and the container has the baseline of its first one.
                if (child.BaselineItem is not null) return FirstOwnLineBaselineOf(child);

                if (LastOwnLineBaselineOf(child) is { } nested) return nested;
            }

            for (var i = box.LineBoxes.Count - 1; i >= 0; i--)
            {
                var line = box.LineBoxes[i];
                if (line.BaselineY is { } baselineY && !HasLostItsWords(line)) return baselineY;
            }

            return null;

            // A line box left over from an earlier layout of this box whose words have since been flowed onto
            // another line (an inline-block's intrinsic-size layouts leave one behind before the surrounding
            // line takes its words). Its baseline describes where the words were then, not where they are,
            // and a translation of the box moves it along with everything else, so read as this box's
            // baseline it threw the box's content off by the translation: a grid item's inline-block was
            // aligned 214pt below its line and drawn on no page.
            static bool HasLostItsWords(CssLineBox line)
            {
                if (line.Words.Count == 0) return false;

                foreach (var word in line.Words)
                {
                    if (ReferenceEquals(word.Line, line)) return false;
                }

                return true;
            }
        }

        /// <summary>
        /// The first atomic replaced word in <paramref name="box"/>'s subtree on
        /// <paramref name="lineBox"/>, or null when it has none there. Walking ancestors as well as the
        /// direct owner keeps an inline wrapper's decoration rectangle coupled to the replaced element
        /// it contains when baseline alignment moves both.
        /// </summary>
        private static CssRect? FirstReplacedWordOf(CssBox box, CssLineBox lineBox)
        {
            foreach (var word in lineBox.Words)
            {
                if (!word.IsImage) continue;

                for (var owner = word.OwnerBox; owner is not null; owner = owner.ParentBox)
                {
                    if (ReferenceEquals(owner, box)) return word;
                }
            }

            return null;
        }

        /// <summary>
        /// Whether <paramref name="box"/>'s subtree owns any word on <paramref name="lineBox"/>,
        /// including replaced content. Used to distinguish a genuinely empty inline-block (whose
        /// baseline is its bottom margin edge) from one whose line contains only an image or another
        /// atomic word and therefore needs that content's baseline handling.
        /// </summary>
        private static bool HasWordOnLine(CssBox box, CssLineBox lineBox)
        {
            foreach (var word in lineBox.Words)
            {
                for (var owner = word.OwnerBox; owner is not null; owner = owner.ParentBox)
                {
                    if (ReferenceEquals(owner, box)) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The line-box extent an <c>outside</c> <c>::marker</c> on <paramref name="blockBox"/> claims of
        /// its item's first line, or null when the box is not a list item carrying one. Only the
        /// <see cref="LineBoxExtent.AboveBaseline"/> side is consumed - see the call site.
        /// </summary>
        /// <remarks>
        /// The marker is excluded from the item's inline flow (<see cref="CssBox.IsOutsideMarker"/>) — it
        /// is positioned beside the principal block box, not inside it — but it does sit on that box's
        /// first baseline (<c>CssBoxMarker.PerformLayoutImp</c>), so the line has to be tall enough to
        /// hold it: a marker in a font larger than its item's own text would otherwise reach up out of
        /// the line and collide with whatever precedes the item.
        /// <see href="https://www.w3.org/TR/css-lists-3/#list-style-position-property">css-lists-3
        /// §3.5</see> leaves this interaction expressly undefined ("The size or contents of the marker
        /// box may affect … the height of its first line box; this interaction is also not defined"), so
        /// this follows what browsers actually do rather than a rule.
        /// <para>
        /// The first line of an item can be in a block the item begins with (<c>&lt;li&gt;&lt;p&gt;…&lt;/p&gt;&lt;/li&gt;</c>), and the item can be such a block of
        /// another one, whose marker is on the same line.
        /// </para>
        /// </remarks>
        private static async ValueTask<LineBoxExtent?> OutsideMarkerExtentOf(Canvas g, CssBox blockBox)
        {
            LineBoxExtent? extent = null;

            for (var box = blockBox; box is not null; box = box.ParentBox)
            {
                if (box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.ListItem or Keywords.FlowRoot)) break;

                if (box.DerivedStyle.ActualDisplay is Keywords.ListItem)
                {
                    foreach (var child in box.Boxes)
                    {
                        if (!CssBox.IsOutsideMarker(child)) continue;

                        // The marker itself is laid out after the item's content.
                        await child.MeasureWordsSize(g);
                        if (child.Words.Count == 0) break;

                        // A picture stands on the baseline with nothing around it (CssBoxMarker.PerformLayoutImp).
                        var own = child.ContentImage is not null ? new LineBoxExtent(child.Words[0].Height, 0) : HalfLeadingExtentOf(child.ActualFont, child.ActualLineHeight);
                        extent = extent?.Union(own) ?? own;
                        break;
                    }
                }

                if (box.ParentBox is not { } parent || !ReferenceEquals(BreakPropagation.FirstInFlowChild(parent), box)) break;
            }

            return extent;
        }

        /// <summary>
        /// Shifts a single box's rectangle and words within one specific line box by <paramref name="delta"/>.
        /// Scoped to this <paramref name="lineBox"/> only (via <see cref="CssLineBox.WordsOf"/>/
        /// <see cref="CssLineBox.Rectangles"/>) rather than <see cref="CssBox.OffsetTop(double)"/>'s all-lines,
        /// all-descendants offset - necessary since a single inline box can participate in multiple
        /// line boxes (when its content wraps), each needing independent vertical alignment.
        /// </summary>
        private static void OffsetBoxWithinLine(CssLineBox lineBox, CssBox box, double delta)
        {
            if (delta == 0) return;

            // A box laid out as a genuine atomic unit (FlowAtomicBlockContentChild) keeps its content in
            // line boxes of ITS own rather than in this one, so none of it is reachable through
            // lineBox.WordsOf and none of it would move. Translate the whole subtree instead - which also
            // carries its own Location (what the fragment emitter reads) and notifies a fragmentainer an
            // earlier pass may already have frozen. Its own rectangle on this line is still moved below:
            // OffsetTop walks CssBox.Rectangles, which CssLineBox.AssignRectanglesToBoxes has not yet
            // populated for this line - it runs after alignment.
            // An inline-flex, inline-grid or inline-table box is such a unit even when none of its
            // items holds text (so it has no baseline to recognise it by): its in-flow items and
            // out-of-flow children are positioned against its Location and have to travel with it.
            // An inline box around such a unit is not one: the unit is a box of this line and is moved on its own turn.
            if (IsAtomicLineUnit(lineBox, box))
            {
                box.OffsetTop(delta);

                // An absolutely positioned descendant with auto offsets sits at its static position, inside
                // the content just moved, even though its containing block (and so the translation) is
                // outside the box.
                MoveStaticallyPlacedDescendants(box, box, delta, isVertical: false);
            }

            if (lineBox.Rectangles.TryGetValue(box, out var r))
                lineBox.Rectangles[box] = new Rect(r.X, r.Y + delta, r.Width, r.Height);

            // An image word's own Rectangle (not lineBox.Rectangles/box.Location) is exactly what
            // CssBoxImage/CssBoxObject.PaintImpCore reads to position the drawn image
            // ("var r = _imageWord.Rectangle; ...; g.DrawImage(_imageWord.Image, r)") - so it must move
            // with everything else here. Previously excluded, which made `vertical-align: top/bottom/
            // middle` a complete no-op for inline replaced elements (e.g. an <object>/<img>): the word
            // kept its original flow-assigned Top forever, regardless of the declared alignment.
            foreach (var word in lineBox.Words)
            {
                if (word.OwnerBox.Equals(box))
                    word.Top += delta;
            }
        }

        /// <summary>
        /// Resolves the used <c>text-indent</c> for one line (CSS Text 3 §3): the plain
        /// <c>&lt;length-percentage&gt;</c> applies to the block's first formatted line only; <c>each-line</c>
        /// additionally applies it to the line following every forced break; <c>hanging</c> inverts the
        /// selection (every line *except* the ones above). <paramref name="isFirstLine"/> is the block's true
        /// first formatted line, not merely the first line of a page fragment - a resumed fragment's opening
        /// line passes <c>false</c> here, so under <c>hanging</c> it is (correctly) still indented, being a
        /// non-first line. Its <paramref name="followsForcedBreak"/> is carried over from the line-in-progress
        /// the break discarded (<see cref="Fragmentation.InlineBreakToken.FollowsForcedBreak"/>) rather than
        /// assumed false, so <c>each-line</c> still recognizes a resumed line that follows a forced break in
        /// the source.
        /// </summary>
        internal static double GetLineTextIndent(CssBox blockBox, bool isFirstLine, bool followsForcedBreak)
        {
            // The one line that holds a picture laid out for itself (a float, display: block) is not a line of text; the indent is only inherited from the text around it.
            if (blockBox.IsReplacedBlockWrapper || blockBox.IsImage) return 0;

            isFirstLine = isFirstLine && !GoesOnWithTheLinesOfItsParent(blockBox);
            var selected = isFirstLine || (blockBox.ActualTextIndentEachLine && followsForcedBreak);
            var indent = (blockBox.ActualTextIndentHanging ? !selected : selected) ? blockBox.ActualTextIndent : 0d;

            // hanging-punctuation: first (CSS Text 3 §8.1): the hung opening punctuation sits outside the
            // line's start edge and is not measured, which is exactly what a start-edge shift of its own
            // advance does - the line begins that far outside the content box and gains the same width.
            // Only the block's true first line, so a resumed fragment's opening line does not hang again.
            return isFirstLine ? indent - blockBox.HangingFirstWidth : indent;
        }

        /// <summary>
        /// Whether the lines in <paramref name="box"/> are those of its parent after a block in it, so that its first one is not a first line: "the first line of an anonymous
        /// block box is only affected if it is the first child of its parent block container" (css-text-3 section 8.1). The items of a flex or grid container are not such
        /// boxes, and what follows a <c>summary</c> or a <c>legend</c> is in a box of its own (HTML sections 15.5.5 and 15.3.12).
        /// </summary>
        private static bool GoesOnWithTheLinesOfItsParent(CssBox box)
        {
            if (box.TextIndent == "0" && box.HangingFirstWidth == 0) return false;

            while (box is { IsAnonymousBox: true, ParentBox: { } parent } && parent.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid))
            {
                if (DomUtils.GetPreviousSibling(box, false) is { } before) return !before.IsLegendInBorder && before.HtmlTag?.Name.Equals("summary", StringComparison.OrdinalIgnoreCase) is not true;
                box = parent;
            }

            return false;
        }

        /// <summary>The outermost inline box above <paramref name="box"/> (or itself) that is a nowrap run, below <paramref name="blockBox"/>.</summary>
        private static CssBox NoWrapRunRoot(CssBox box, CssBox blockBox)
        {
            var root = box;
            while (root.ParentBox is { IsInline: true, IsNoWrapRun: true } parent && !ReferenceEquals(parent, blockBox))
                root = parent;

            return root;
        }

        /// <summary>
        /// The full width of every word of <paramref name="root"/> and of the in-flow boxes inside it, with the edges of these boxes, except those at which the boxes around
        /// <paramref name="first"/> begin: the line has them already.
        /// </summary>
        private static double WidthOfWordsWithin(CssBox root, CssBox first)
        {
            var width = root.ActualMarginRight + root.ActualBorderRightWidth + root.ActualPaddingRight;
            if (!IsWithin(first, root)) width += root.ActualMarginLeft + root.ActualBorderLeftWidth + root.ActualPaddingLeft;

            foreach (var word in root.Words)
                width += word.FullWidth;

            foreach (var child in root.Boxes)
            {
                if (!child.IsOutOfFlow && child.DerivedStyle.ActualDisplay != Keywords.None)
                    width += WidthOfWordsWithin(child, first);
            }

            return width;
        }

        /// <summary>
        /// The letter-spacing a word carries after its last character, or 0. The spacing goes between adjacent characters (css-text-4 section
        /// 7.2), so the one after the last character of a line is not applied: a word that ends a line leaves it out of the line's width.
        /// </summary>
        internal static double TrailingLetterSpacing(CssRect word)
        {
            if (word is not CssRectWord { Text.Length: > 0 }) return 0d;

            var spacing = word.OwnerBox.ActualLetterSpacing;
            return double.IsNaN(spacing) || spacing <= 0d ? 0d : spacing;
        }

        /// <summary>What a word that ends a line leaves out of the line's width: the space separators that hang, or else its trailing letter-spacing.</summary>
        internal static double MeasureLineEndOverhang(Canvas g, CssRect word) =>
            MeasureTrailingHangingSpace(g, word) is > 0d and var hang ? hang : TrailingLetterSpacing(word);

        /// <summary>
        /// The width of the space separators (the ideographic space and its kin, see <see cref="HtmlUtils.IsHangingSpaceSeparator"/>) that
        /// end <paramref name="word"/>, or 0. css-text-3 section 4.1.3 has such a space at the end of a line hang, as a preserved space
        /// does, so it is neither measured for the line's fit nor counted in its content width. A space that wraps (<c>break-spaces</c>) or sits in a box that does not wrap does not hang.
        /// </summary>
        internal static double MeasureTrailingHangingSpace(Canvas g, CssRect word)
        {
            if (word is not CssRectWord { Text: { Length: > 0 } text } || !HtmlUtils.IsHangingSpaceSeparator(text[^1])) return 0d;

            var owner = word.OwnerBox;
            if (!owner.WhiteSpacePermitsWrapping || owner.WhiteSpaceCollapse.Value == PeachBrackets.Css.WhiteSpaceCollapse.BreakSpaces) return 0d;

            var runStart = text.Length - 1;
            while (runStart > 0 && HtmlUtils.IsHangingSpaceSeparator(text[runStart - 1])) runStart--;

            return g.MeasureString(text.Substring(runStart), owner.ActualFont, owner.ActualTextShapingFeatures).Width;
        }

        /// <summary>
        /// The advance of the last character of <paramref name="word"/> when it is one that
        /// <c>hanging-punctuation</c> may hang at a line's end edge for <paramref name="wanted"/> (CSS Text 3
        /// §8.1), or 0. <see cref="HangingPunctuationFlags.AllowEnd"/>/<see cref="HangingPunctuationFlags.ForceEnd"/>
        /// qualify a stop or comma, <see cref="HangingPunctuationFlags.Last"/> a closing bracket or quote
        /// (Pe, Pf, Pi, apostrophe, quotation mark). A border or padding closing the owning inline after the
        /// character sits between it and the edge, so it blocks hanging.
        /// </summary>
        private static double MeasureEndHang(Canvas g, CssBox blockBox, CssRect word, HangingPunctuationFlags wanted)
        {
            if (word.Text is not { Length: > 0 } text) return 0d;

            Rune.DecodeLastFromUtf16(text.AsSpan(), out var rune, out _);
            var isStop = rune.Value is ',' or '.' or '،' or '۔' or '、' or '。' or '，' or '．'
                or '﹐' or '﹑' or '﹒' or '｡' or '､';
            var isClosing = !isStop && (rune.Value is '\'' or '"'
                || Rune.GetUnicodeCategory(rune) is UnicodeCategory.ClosePunctuation
                    or UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.FinalQuotePunctuation);
            if (!isStop && !isClosing) return 0d;

            if (blockBox.HangingPunctuation is not { Length: > 0 } declared
                || !HangingPunctuationGrammar.TryParse(declared, out var flags)) return 0d;

            var applies = isStop
                ? (flags & wanted & (HangingPunctuationFlags.AllowEnd | HangingPunctuationFlags.ForceEnd)) != 0
                : (flags & wanted & HangingPunctuationFlags.Last) != 0;
            if (!applies) return 0d;

            var owner = word.OwnerBox;

            // Each inline the word closes (the word is its last content) puts its border and padding
            // between the character and the line's edge.
            var closes = ReferenceEquals(owner.Words[^1], word);
            for (var inline = owner; closes && inline is not null && !ReferenceEquals(inline, blockBox); inline = inline.ParentBox)
            {
                if (inline.ActualBorderRightWidth + inline.ActualPaddingRight > 0) return 0d;
                closes = inline.ParentBox is { } parent && ReferenceEquals(parent.Boxes[^1], inline);
            }

            return g.MeasureString(rune.ToString(), owner.ActualFont, owner.ActualTextShapingFeatures).Width;
        }

        /// <summary>
        /// <c>hanging-punctuation: force-end</c> and <c>last</c> at line close (CSS Text 3 §8.1): the last
        /// word of a line whose final character is a stop or comma (force-end), or - on the block's last
        /// line - a closing bracket or quote (last), has that character excluded from the line's measure
        /// (<see cref="CssRect.HungEndWidth"/>), so right/centre alignment and justification let it overhang
        /// the end edge. A word <c>allow-end</c> already hung while fitting keeps its width. The end edge is
        /// the physical right edge of a horizontal left-to-right line; other directions are left unhung.
        /// </summary>
        private static void ApplyEndHang(Canvas g, CssBox blockBox, CssLineBox lineBox, bool blockFinished)
        {
            if (lineBox.Words.Count == 0 || blockBox.Direction.Value == DirectionMode.Rtl) return;

            // The line's last word, the break marker of a forced break aside: an ideographic space that ends it hangs (css-text-3 section 4.1.3).
            var closing = lineBox.Words[^1];
            if (closing.IsLineBreak && lineBox.Words.Count > 1) closing = lineBox.Words[^2];
            if (!closing.IsLineBreak && MeasureTrailingHangingSpace(g, closing) is > 0d and var spaceHang)
            {
                // The run reaches back over the words before it that are nothing but ideographic spaces (the white space between them
                // collapsed away), up to the first one's start.
                var start = closing.Right - spaceHang;
                var wordAt = lineBox.Words.IndexOf(closing);
                for (var i = wordAt; i > 0 && MeasureTrailingHangingSpace(g, lineBox.Words[i]) >= lineBox.Words[i].Width - 0.01d
                    && (lineBox.Words[i - 1] is { IsLineBreak: false } before) && MeasureTrailingHangingSpace(g, before) > 0d; i--)
                {
                    start = before.Right - MeasureTrailingHangingSpace(g, before);
                }

                closing.HungEndWidth = closing.Right - start;
            }

            // Preserved white space at the end of a wrapping line hangs (css-text-3 section 4.1.3): the spaces that end it do not count
            // toward the content the line aligns. Before a forced break, or at the end of the block, they hang only conditionally, when they
            // would overflow, so they still count here (which keeps the end of the line symmetric with its start).
            if (!lineBox.PrecedesForcedBreak && !(blockFinished && lineBox.Equals(blockBox.LineBoxes[^1])) && !closing.IsLineBreak && closing.IsSpaces && HangsAtLineEnd(closing.OwnerBox))
            {
                var hangStart = closing.Left;
                for (var i = lineBox.Words.IndexOf(closing) - 1;
                     i >= 0 && lineBox.Words[i] is { IsSpaces: true, IsLineBreak: false } earlier && HangsAtLineEnd(earlier.OwnerBox); i--)
                {
                    hangStart = earlier.Left;
                }

                closing.HungEndWidth = Math.Max(closing.HungEndWidth, closing.Right - hangStart);
            }

            if (!closing.IsLineBreak && closing.HungEndWidth == 0d) closing.HungEndWidth = TrailingLetterSpacing(closing);

            if (blockBox.HangingPunctuation is not { Length: > 0 }) return;

            var word = lineBox.Words[^1];
            if (word.IsSpaces || word.IsLineBreak || word.HungEndWidth > 0d) return;

            var wanted = HangingPunctuationFlags.ForceEnd;
            if (blockFinished && lineBox.Equals(blockBox.LineBoxes[^1])) wanted |= HangingPunctuationFlags.Last;

            word.HungEndWidth = MeasureEndHang(g, blockBox, word, wanted);
        }

        /// <summary>Whether the preserved spaces of <paramref name="box"/> hang at the end of a line: they are kept and the box wraps (<c>pre-wrap</c>).</summary>
        private static bool HangsAtLineEnd(CssBox box) => box.PreservedSpacesHang && box.WhiteSpacePermitsWrapping;

        /// <summary>
        /// The advance of the opening punctuation <c>hanging-punctuation: first</c> hangs outside the start
        /// edge of <paramref name="blockBox"/>'s first line (CSS Text 3 §8.1), or 0 when the property is off
        /// or the line does not open with such a character. Qualifying characters are the Unicode categories
        /// Ps, Pf and Pi plus the ASCII apostrophe and quotation mark. A border or padding on an inline that
        /// opens the line sits between the edge and the character, so it blocks hanging.
        /// </summary>
        private static double MeasureHangingFirst(Canvas g, CssBox blockBox)
        {
            if (blockBox.HangingPunctuation is not { Length: > 0 } declared
                || !HangingPunctuationGrammar.TryParse(declared, out var flags)
                || (flags & HangingPunctuationFlags.First) == 0)
            {
                return 0d;
            }

            if (FirstTextWordOf(blockBox) is not { } word || word.Text is not { Length: > 0 } text) return 0d;

            Rune.TryGetRuneAt(text, 0, out var rune);
            if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.OpenPunctuation
                    or UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.FinalQuotePunctuation)
                && rune.Value is not ('\'' or '"'))
            {
                return 0d;
            }

            var owner = word.OwnerBox;
            return g.MeasureString(rune.ToString(), owner.ActualFont, owner.ActualTextShapingFeatures).Width;
        }

        /// <summary>
        /// The first word of <paramref name="container"/>'s first line, found through inline descendants only:
        /// a nested block, float, absolutely positioned or atomic inline box ends the search, and an inline
        /// with its own start border or padding (which would sit between the edge and the word) returns null.
        /// </summary>
        private static CssRect? FirstTextWordOf(CssBox container)
        {
            foreach (var child in container.Boxes)
            {
                foreach (var word in child.Words)
                {
                    if (!word.IsSpaces) return word;
                }

                if (child.IsOutOfFlow) return null;

                if (child.IsBlock)
                {
                    if (child.Words.Count == 0) return FirstTextWordOf(child);
                    return null;
                }

                if (child.DerivedStyle.ActualDisplay != Keywords.Inline) return null;

                var rtl = child.Direction.Value == DirectionMode.Rtl;
                if ((rtl ? child.ActualPaddingRight + child.ActualBorderRightWidth
                        : child.ActualPaddingLeft + child.ActualBorderLeftWidth) > 0)
                {
                    return null;
                }

                if (FirstTextWordOf(child) is { } nested) return nested;
            }

            return null;
        }

        /// <summary>
        /// Spreads the words of <paramref name="lineBox"/> to fill its measure, per
        /// <see href="https://www.w3.org/TR/css-text-3/#text-align-property">css-text-3 §6.1</see>'s
        /// <c>justify</c>: the leftover width is distributed over the line's
        /// <see cref="IsJustificationOpportunity">justification opportunities</see> only - never over
        /// every word boundary, which opens a gap where the source has no white space at all
        /// (<c>A&lt;span&gt;B&lt;/span&gt;</c>, an <c>&lt;img&gt;</c> with nothing around it).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Shifts each word progressively rather than re-walking the line from its start edge (the same
        /// approach <see cref="ApplyLeaderFill"/> takes, and for the same reason): every natural advance
        /// the flow computed - <c>word-spacing</c>, <c>letter-spacing</c>, a float-narrowed line start,
        /// an inline box's own padding, a whitespace-only inline box - is preserved exactly, and
        /// §6.4.1's "space distributed by justification is <i>in addition to</i> the spacing defined by
        /// letter-spacing or word-spacing" is then true by construction. A from-scratch walk has to
        /// re-derive each of those, and the one it used to re-derive (a flat per-word share) is what
        /// this fixes.
        /// </para>
        /// <para>
        /// A line whose content is too long for its measure is not stretched at all: it is §6.1's
        /// overflowing line, explicitly start-aligned ("any content that doesn't fit overflows the line
        /// box's end edge"). Confirmed against Chromium, which leaves a lone overflowing word on a
        /// justified non-last line at the line's start edge. §6.4.3's <i>unexpandable text</i> - a line
        /// with no justification opportunity at all - never reaches here in the first place; see
        /// <see cref="ResolveUsedAlignment"/>.
        /// </para>
        /// </remarks>
        /// <param name="lineBox">the line to justify</param>
        /// <param name="opportunities">
        /// how many justification opportunities the line has, already counted by
        /// <see cref="ResolveUsedAlignment"/> - which is also what decided this line is to be stretched at
        /// all, so it is always positive here.
        /// </param>
        private static void ApplyJustifyAlignment(CssLineBox lineBox, int opportunities)
        {
            var indent = GetLineTextIndent(lineBox.OwnerBox, lineBox.Equals(lineBox.OwnerBox.LineBoxes[0]),
                lineBox.FollowsForcedBreak);

            // text-indent belongs on the line-start side (css-text-3 §3), which is the physical right
            // under RTL - and FlowBox reserves it there by narrowing the *wrap boundary* rather than by
            // moving the start position, so RTL's end edge is inset by the indent here while LTR's is
            // not (LTR's indent is already baked into where the flow started the line). This runs before
            // ApplyBidiReordering, which only reflects positions within the span these two edges bound -
            // it never moves the span itself - so which edge carries the indent here is what decides
            // which physical side it ends up on after mirroring.
            var isRtl = lineBox.OwnerBox.Direction.Value == DirectionMode.Rtl;
            var lineEnd = lineBox.AlignmentRight - (isRtl ? indent : 0);
            var leftover = lineEnd - Math.Max(lineBox.Words.Count == 0 ? double.MinValue : lineBox.Words[^1].Right, LineContentEnd(lineBox));

            // §6.1: an overflowing line is start-aligned and spills past the end edge. Distributing the
            // negative leftover instead would pull each word back through the previous one's trailing
            // edge - overlapping, garbled text rather than a coherent overflowing line (issue #840).
            // For LTR the start edge is where the flow already left the line, so nothing is done; for RTL
            // it is the physical right one, and reaching it from an overflowing natural position is
            // exactly ApplyRightAlignment's own negative-diff case.
            if (leftover <= 0)
            {
                if (isRtl) ApplyRightAlignment(lineBox);
                return;
            }

            // Scaled from the running opportunity count rather than accumulated per gap, so the final
            // word lands exactly on the end edge instead of a rounding error short of it.
            var seen = 0;
            var items = LineItemsOf(lineBox);

            for (var i = 1; i < items.Count; i++)
            {
                if (IsJustificationOpportunityBetween(items[i - 1], items[i]))
                    seen++;

                if (items[i].Word is { } word) word.Left += leftover * seen / opportunities;
                else MoveAtomicLineUnit(lineBox, items[i].Unit!, leftover * seen / opportunities);
            }
        }

        /// <summary>
        /// How many <see cref="IsJustificationOpportunity">justification opportunities</see> sit between
        /// the words of <paramref name="lineBox"/> and the boxes that stand on it as a whole, in logical order.
        /// Zero for a line holding one of them, and for one where they are all contiguous in the source.
        /// </summary>
        private static int CountJustificationOpportunities(CssLineBox lineBox)
        {
            var opportunities = 0;
            var items = LineItemsOf(lineBox);

            for (var i = 1; i < items.Count; i++)
            {
                if (IsJustificationOpportunityBetween(items[i - 1], items[i]))
                    opportunities++;
            }

            return opportunities;
        }

        /// <summary>
        /// <see cref="IsJustificationOpportunity"/> for a line that also holds atomic inline-level boxes with lines of their own: the space on either side of
        /// one is a word separator like any other. What the word after it says of the space before itself is not asked, because the flow counts the one before the box there too.
        /// </summary>
        private static bool IsJustificationOpportunityBetween(LineItem previous, LineItem item)
        {
            // A ruby column is text by its base.
            if (item.Word is not { } word)
            {
                return item.Unit!.IsPrecededByWordSeparator || previous.Word is { } before && EndsWithBlockScriptLetter(before)
                    || EdgeWordOfRubyBase(item.Unit, last: false) is { } first && StartsWithBlockScriptLetter(first)
                    || EdgeWordOfRubyBase(previous.Unit, last: true) is { } end && EndsWithBlockScriptLetter(end);
            }

            if (previous.Word is { } previousWord) return IsJustificationOpportunity(previousWord, word);
            if (EdgeWordOfRubyBase(previous.Unit, last: true) is { } last && EndsWithBlockScriptLetter(last)) return true;

            return word.HasSpaceBefore || word is CssRectWord textWord && HasInterElementWhitespaceBefore(textWord) || StartsWithBlockScriptLetter(word);
        }

        /// <summary>
        /// Whether the boundary between <paramref name="previous"/> and <paramref name="word"/> - two
        /// words adjacent on one line, in logical order - is a justification opportunity, per
        /// <see href="https://www.w3.org/TR/css-text-3/#justify-algos">css-text-3 §6.4.5</see>'s minimum
        /// requirements for <c>text-justify: auto</c> (the only method PeachPDF implements): a word
        /// separator, or the boundary between a typographic character unit of a block script and any
        /// other one. §6.4.5's third bullet - the same rule for <i>clustered</i> (South-East Asian)
        /// scripts - has nothing to apply to: this engine has no clustered-script line breaking at all,
        /// so such a run is never split into the words an opportunity would sit between.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Block scripts are approximated by <see cref="CommonUtils.IsAsianCharacter"/> (U+4E00 to
        /// U+FA2D). <c>CssBox.ParseToWords</c> no longer uses that predicate: it cuts words where the Unicode
        /// line breaking algorithm allows a line to end, which includes kana and CJK punctuation, so the
        /// opportunities recognized here are a subset of the word boundaries that split produces. A Latin word has no internal boundary to see (the whole word is one
        /// <see cref="CssRect"/>), and the boundary a hyphen or a <c>word-break: break-all</c> /
        /// <c>overflow-wrap</c> split leaves behind is deliberately not one either - §6.4.5 lists word
        /// separators and block/clustered-script letters, not every soft wrap opportunity.
        /// </para>
        /// <para>
        /// Tying the model to that split does cost one boundary §6.4.5 would grant. The split breaks
        /// <i>after</i> the first ideograph it meets, so a Latin run immediately followed by one comes
        /// out as a single word (<c>AB書</c>) and the Latin-to-ideograph boundary inside it is invisible
        /// to every layer, not only to this one - Chromium does expand there. Widening it would mean
        /// changing <c>ParseToWords</c>, which is line-breaking infrastructure, so it stays as it is;
        /// the ideograph-to-Latin direction (<c>書AB</c>) is unaffected and does get its opportunity.
        /// </para>
        /// <para>
        /// Verified against Chromium, which gives a word separator and a CJK letter boundary the same
        /// expansion on one mixed line (0.297px each at <c>font: 16px monospace</c> on
        /// <c>一二AB三四 CD 五六…</c>) - the equal-priority treatment §6.4.1 describes, and the
        /// reason a single count and a single share are enough here.
        /// </para>
        /// <para>
        /// <see cref="CssRect.PrecededByWordSeparator"/> only ever sees <i>collapsible</i> white space,
        /// which is the only kind the flow turns into an advance rather than into a word of its own.
        /// Preserved white space (<c>white-space: pre</c>/<c>pre-wrap</c>) arrives as a real
        /// <see cref="CssRect.IsSpaces"/> word instead, and is just as much a word separator - §6.1 does
        /// permit a UA to treat non-collapsible white space as offering no opportunity at all, but that
        /// would stop a <c>pre-wrap</c> block justifying entirely, which is neither what a browser does
        /// nor what this engine did before. The opportunity is taken to sit <i>after</i> the run, so a
        /// space between two words contributes one opportunity and not two.
        /// </para>
        /// <para>
        /// A forced break is excluded from that arm even though it satisfies it: a
        /// <c>&lt;br&gt;</c>'s marker word is a newline, so
        /// <see cref="CssRect.IsSpaces"/> is true of it - but it is a line terminator, not white space
        /// between two pieces of content, and §6.4.1's opportunities sit between characters. It is
        /// also placed on the line it <i>opens</i> (see <see cref="IsAtLineStart"/>), so counting it
        /// expanded the head of every justified line a <c>&lt;br&gt;</c> began, indenting that line by
        /// one share with no white space in the source at all (issue #1087).
        /// </para>
        /// </remarks>
        private static bool IsJustificationOpportunity(CssRect previous, CssRect word) =>
            word.PrecededByWordSeparator
            || previous is { IsSpaces: true, IsLineBreak: false }
            || EndsWithBlockScriptLetter(previous)
            || StartsWithBlockScriptLetter(word);

        /// <summary>Whether <paramref name="word"/>'s last character belongs to a block script.</summary>
        private static bool EndsWithBlockScriptLetter(CssRect word) =>
            word.Text is { Length: > 0 } text
            && Rune.DecodeLastFromUtf16(text.AsSpan(), out var rune, out _) == OperationStatus.Done
            && CommonUtils.ExpandsWhenJustified(rune);

        /// <summary>Whether <paramref name="word"/>'s first character belongs to a block script.</summary>
        private static bool StartsWithBlockScriptLetter(CssRect word) =>
            word.Text is { Length: > 0 } text
            && Rune.DecodeFromUtf16(text.AsSpan(), out var rune, out _) == OperationStatus.Done
            && CommonUtils.ExpandsWhenJustified(rune);

        /// <summary>
        /// Whether <paramref name="box"/> is an atomic inline-level box that keeps its content in line boxes
        /// of its own - an <c>inline-flex</c>, <c>inline-grid</c> or <c>inline-table</c> - rather than as
        /// words on <paramref name="line"/>, so alignment has to measure and move it as a unit. An <c>inline-block</c> is one too when it
        /// was laid out by itself (<see cref="FlowAtomicBlockContentChild"/>); one whose inline content was flowed into this line is not.
        /// </summary>
        internal static bool IsAtomicLineUnit(CssLineBox line, CssBox box) =>
            !ReferenceEquals(box, line.OwnerBox)
            && (box.DerivedStyle.ActualDisplay is Keywords.InlineFlex or Keywords.InlineGrid or Keywords.InlineTable
                || (box.DerivedStyle.ActualDisplay == Keywords.InlineBlock && (box.IsLaidOutByItself || LastOwnLineBaselineOf(box) is not null)));

        /// <summary>Whether the flow <paramref name="box"/> is in counts it as one word: a box laid out with lines, rows or items of its own.</summary>
        internal static bool IsPlacedAsOneWord(CssBox box) =>
            box.DerivedStyle.ActualDisplay is Keywords.InlineFlex or Keywords.InlineGrid or Keywords.InlineTable
            || (box.DerivedStyle.ActualDisplay == Keywords.InlineBlock && (box.IsLaidOutByItself || HasBlockLevelDescendant(box) || LastOwnLineBaselineOf(box) is not null));

        private static bool HasAtomicLineUnit(CssLineBox line)
        {
            foreach (var box in line.Rectangles.Keys)
            {
                if (IsAtomicLineUnit(line, box)) return true;
            }

            return false;
        }

        /// <summary>
        /// The right edge of what <paramref name="line"/> holds: its last word including the inline
        /// decoration closing after it, or the margin box of an atomic unit that reaches further
        /// (CSS Text 3 §6.1 aligns the line's atomic inlines at their margin-box width, like characters).
        /// </summary>
        private static double LineContentEnd(CssLineBox line)
        {
            var end = double.MinValue;

            if (line.Words.Count > 0)
            {
                var lastWord = line.Words[^1];
                // The edges of the box the word is in are on the line, unless the line is inside that box.
                end = lastWord.Right - lastWord.HungEndWidth;
                if (!ReferenceEquals(lastWord.OwnerBox, line.OwnerBox)) end += lastWord.OwnerBox.ActualBorderRightWidth + lastWord.OwnerBox.ActualPaddingRight;
            }

            foreach (var box in line.Rectangles.Keys)
            {
                if (IsAtomicLineUnit(line, box))
                    end = Math.Max(end, box.ActualRight + box.ActualMarginRight);
            }

            return end;
        }

        private static bool IsWithinAny(CssBox? box, List<CssBox> units)
        {
            for (; box is not null; box = box.ParentBox)
            {
                if (units.Contains(box)) return true;
            }

            return false;
        }

        /// <summary>
        /// Moves everything on <paramref name="line"/> right by <paramref name="diff"/>: its words, its
        /// rectangles and each atomic unit's whole subtree, which lives in line boxes of its own.
        /// </summary>
        private static void ShiftLineContentLeft(CssLineBox line, double diff)
        {
            List<CssBox>? units = null;
            foreach (var b in line.Rectangles.Keys)
            {
                if (IsAtomicLineUnit(line, b)) (units ??= []).Add(b);
            }

            foreach (var word in line.Words)
            {
                // The words of an atomic unit that this line lists travel with the unit's subtree below; moving them here too would shift them twice.
                if (units is not null && IsWithinAny(word.OwnerBox, units)) continue;

                word.Left += diff;
            }

            if (line.Rectangles.Count <= 0) return;

            foreach (var b in line.Rectangles.Keys.ToList())
            {
                if (units is not null && units.Contains(b))
                {
                    MoveAtomicLineUnit(line, b, diff);
                    continue;
                }

                var r = line.Rectangles[b];
                line.Rectangles[b] = new Rect(r.X + diff, r.Y, r.Width, r.Height);
            }
        }

        /// <summary>Moves a box that has been laid out right by <paramref name="diff"/>, with everything in it and the absolutely positioned boxes that stand where they are written in it.</summary>
        internal static void MoveAlongTheLine(CssBox box, double diff)
        {
            box.OffsetLeft(diff);
            MoveStaticallyPlacedDescendants(box, box, diff, isVertical: true);
        }

        /// <summary>Moves an atomic unit of <paramref name="line"/> right by <paramref name="diff"/>: its whole subtree, which lives in line boxes of its own, and its rectangle on the line.</summary>
        private static void MoveAtomicLineUnit(CssLineBox line, CssBox unit, double diff)
        {
            MoveAlongTheLine(unit, diff);

            var rect = line.Rectangles[unit];
            line.Rectangles[unit] = new Rect(rect.X + diff, rect.Y, rect.Width, rect.Height);
        }

        /// <summary>
        /// Applies centered alignment to the text on the line-box
        /// </summary>
        /// <param name="line"></param>
        private static void ApplyCenterAlignment(CssLineBox line)
        {
            if (line.Words.Count == 0 && !HasAtomicLineUnit(line))
                return;

            // text-indent's line-start side is physical-left under LTR, where the flow-time CurrentX
            // offset (CreateLineBoxes/FlowBox) already starts every word `indent` further right - so the
            // ragged slack this function centers (`diff` below) already excludes the indent, and halving
            // it evenly keeps the full indent as a fixed left-side offset while only splitting the actual
            // leftover space (verified empirically: a 40pt indent measures as a full 40pt leftGap-minus-
            // rightGap difference with no change here). Physical-right under RTL is different: FlowBox
            // reserves RTL's indent by narrowing the *wrap boundary*, not by moving the start position, so
            // nothing here excludes it from `diff` on its own - insetting the flush target by `indent`,
            // mirroring ApplyRightAlignment's/ApplyJustifyAlignment's identical `isRtl` handling, is what
            // moves it onto the line-start (physical right) side instead of splitting it away to nothing
            // (issue #623).
            var isFirstLine = line.Equals(line.OwnerBox.LineBoxes[0]);
            var indent = GetLineTextIndent(line.OwnerBox, isFirstLine, line.FollowsForcedBreak);
            var isRtl = line.OwnerBox.Direction.Value == DirectionMode.Rtl;

            var right = line.AlignmentRight - (isRtl ? indent : 0);
            var diff = (right - LineContentEnd(line)) / 2;

            // A line too long for its box is not centred: it starts at the line's start and runs over its end (css-text-3 section 6.1).
            if (diff < 0) diff = isRtl ? diff * 2 : 0;

            if (!(Math.Abs(diff) > 0)) return;

            ShiftLineContentLeft(line, diff);
        }

        /// <summary>
        /// Applies right alignment to the text on the line-box
        /// </summary>
        /// <param name="line"></param>
        /// <param name="onlyWhatDoesNotFit">Leave a line that fits where it is.</param>
        private static void ApplyRightAlignment(CssLineBox line, bool onlyWhatDoesNotFit = false)
        {
            if (line.Words.Count == 0 && !HasAtomicLineUnit(line))
                return;

            // ApplyRightAlignment runs for every plain RTL paragraph (RTL's default `text-align: start`
            // resolves to `right`), and it runs before ApplyBidiReordering, which only mirrors positions
            // within the span this flush-right shift establishes - it never moves the span's own edges.
            // text-indent's line-start-side space (CSS Text 3 §3) is what puts it on the physical right
            // after mirroring, instead of stranding it on the left next to the reading-order-last
            // character - but insetting the flush target here is only half of that: FlowBox already
            // narrowed the wrap boundary by this same amount for RTL (its own `isRtl` handling), so
            // content never naturally reaches past this reduced target in the first place. Insetting only
            // here, while still adding the indent to the flow-time CurrentX offset (what an earlier version
            // of this fix did), double-reserves the space and can leave `diff` negative even for a line
            // that isn't actually overflowing - which the guard below now shifts (see its own remarks)
            // rather than leaving un-aligned, so double-reserving the indent is a correctness bug to avoid
            // here, not a harmlessly-absorbed edge case.
            var isFirstLine = line.Equals(line.OwnerBox.LineBoxes[0]);
            var indent = GetLineTextIndent(line.OwnerBox, isFirstLine, line.FollowsForcedBreak);
            var isRtl = line.OwnerBox.Direction.Value == DirectionMode.Rtl;

            var right = line.AlignmentRight - (isRtl ? indent : 0);
            var diff = right - LineContentEnd(line);

            // A line too long for its box starts at the line's start and runs over its end (css-text-3 section 6.1), which is the left edge only where the text runs from the right.
            if (diff < 0 ? !isRtl : onlyWhatDoesNotFit) return;
            if (!(Math.Abs(diff) > 0)) return;

            ShiftLineContentLeft(line, diff);
        }

        #endregion
    }
}
