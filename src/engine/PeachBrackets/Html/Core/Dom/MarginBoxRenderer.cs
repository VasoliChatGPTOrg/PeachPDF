using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using PeachPDF;
using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Handlers;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    internal static class MarginBoxRenderer
    {
        /// <summary>
        /// Paints the margin boxes of one page. <paramref name="margins"/> are the rules that apply to it, merged
        /// declaration by declaration over all matching <c>@page</c> rules, and <paramref name="contents"/> is what
        /// they hold on this page: its text already has what it inherits from the page and the root element.
        /// </summary>
        public static async ValueTask Render(
            Canvas canvas,
            MarginBoxPage page,
            IReadOnlyList<MarginStyleRule> margins,
            MarginBoxContents contents,
            RenderContext renderContext,
            HtmlContainerInt htmlContainer,
            Dictionary<string, IReadOnlyList<CssImage?>?> backgroundImageCache)
        {
            var remPt = htmlContainer.PageLengthContext?.RemPt ?? DefaultFontResolver.FontSize;
            var pixelsPerPoint = renderContext.LayoutUnitsPerPoint;

            // content: element() (css-gcpm-3) is a box of the document, which HtmlContainerInt lays out for the page and PagePainter paints, with the background and border of its margin box.
            List<(MarginStyleRule Rule, string Name, Rect Outer)> boxes = [];
            foreach (var rule in margins)
            {
                if (NameOf(rule) is not { } name || !IsGenerated(rule) || (ShownContentOf(rule) is { } content && TryParseElementFunction(content, out _, out _))) continue;
                boxes.Add((rule, name, GetMarginBoxRect(name, page.Sheet, page.Left, page.Top, page.Right, page.Bottom, margins, contents.PageStyle, remPt, contents.Extents)));
            }

            if (boxes.Count == 0) return;

            // A running head is no part of the document's structure (ISO 14289-1 section 7.8 has it be an artifact).
            using var artifact = htmlContainer.StructureTagBuilder is { IsInMarkedContent: false } tags ? tags.OpenArtifact(canvas) : null;

            // The backgrounds go first, so that none covers the text of a box beside it that has more lines than room.
            foreach (var (rule, name, outer) in boxes)
            {
                await PaintBackgroundAndBorder(canvas, outer, page.Sheet, rule, contents.PageStyle, remPt, MarginAreaWidth(name, page.Sheet, page.Left, page.Right),
                    MarginAreaHeight(name, page.Sheet, page.Top, page.Bottom), renderContext, htmlContainer, backgroundImageCache);
            }

            foreach (var (rule, name, outer) in boxes)
            {
                var rect = ApplyBoxModel(outer, rule, contents.PageStyle, remPt, MarginAreaWidth(name, page.Sheet, page.Left, page.Right), MarginAreaHeight(name, page.Sheet, page.Top, page.Bottom));
                if (rect.Width <= 0 || rect.Height <= 0) continue;

                var verticalAlign = ResolveVerticalAlign(rule.Style, name);

                if (contents.PictureOf(name) is { } image)
                {
                    // Only a gradient's em/ex/ch stop-position/explicit-radius resolution ever consults
                    // this (issue #827) - skip it for a plain url()/SVG image, which never does.
                    var emSizePt = image is CssImage.LinearGradient or CssImage.RadialGradient ? ResolveFontSizePt(rule.Style, contents.PageStyle) : (double?)null;
                    var position = $"{ResolveTextAlign(rule.Style, contents.PageStyle, name)} {(verticalAlign == "middle" ? "center" : verticalAlign)}";
                    PaintImage(canvas, image, rect, position, renderContext, htmlContainer, emSizePt, ResolveColor(rule.Style, contents.PageStyle, htmlContainer, renderContext));
                }
                else if (contents.TextOf(name) is { } text)
                {
                    await MarginBoxContents.Place(canvas, text, rect, verticalAlign);
                    MarginBoxContents.Paint(canvas, text, pixelsPerPoint);
                }
            }
        }

        /// <summary>The name of a margin box in lower case, without the at sign; null for a rule that has none.</summary>
        internal static string? NameOf(MarginStyleRule rule) => rule.Selector?.Text?.Trim().ToLowerInvariant() is { Length: > 0 } name ? name : null;

        /// <summary>Whether a margin box is one of those at the left or right side of the page, whose heights share the height of its content.</summary>
        internal static bool IsAtTheSide(string name) => name.StartsWith("left-", StringComparison.Ordinal) || name.StartsWith("right-", StringComparison.Ordinal);

        /// <summary>The <c>content</c> of a margin box without its alternative text; null when it is <c>none</c>, <c>normal</c> or not declared.</summary>
        internal static string? ShownContentOf(MarginStyleRule rule) =>
            WithoutAlternative(rule.Style.Content) is { Length: > 0 } content
            && !content.Equals(Keywords.None, StringComparison.OrdinalIgnoreCase) && !content.Equals(Keywords.Normal, StringComparison.OrdinalIgnoreCase)
                ? content
                : null;

        /// <summary>
        /// Whether there is a box at all: only where <c>content</c> is not <c>none</c> (css-page-3 section 5.2). A rule that says nothing of the content and gives the box a background or
        /// border makes a decorative one.
        /// </summary>
        internal static bool IsGenerated(MarginStyleRule rule) =>
            ShownContentOf(rule) is not null
            || string.IsNullOrEmpty(rule.Style.Content)
            && (new[] { rule.Style.BackgroundColor, rule.Style.BackgroundImage, rule.Style.BorderTopStyle, rule.Style.BorderRightStyle, rule.Style.BorderBottomStyle, rule.Style.BorderLeftStyle })
                .Any(static value => !string.IsNullOrEmpty(value) && value != Keywords.None);

        /// <summary>The character that stands for a picture in the text of a margin box, as the bidirectional algorithm has it for an inline object.</summary>
        internal const char PictureCharacter = '\uFFFC';

        /// <summary>The natural size in points of a picture that is the whole content of a margin box; nothing for one that states none or could not be read.</summary>
        internal static Size NaturalSizeOf(CssImage image, CssBox root)
        {
            if (image is not CssImage.Url picture) return default;

            if (picture.SvgDocument is { } drawing)
                return Svg.SvgIntrinsicSize.ResolveForBox(drawing) is (Width: { } width, Height: { } height, _) ? new Size(width * 0.75, height * 0.75) : default;

            if (picture.Image is not { } raster) return default;

            var (rasterWidth, rasterHeight) = ImageResolutionResolver.NaturalSize(root, raster);
            return new Size(rasterWidth / picture.Density * 0.75, rasterHeight / picture.Density * 0.75);
        }

        /// <summary>
        /// A margin box's own margin and padding on one axis, resolved against
        /// <paramref name="basisPt"/>. One implementation because the two callers need it in
        /// opposite directions: <see cref="GetMarginBoxRect"/> ADDS it, since a declared
        /// <c>width</c>/<c>height</c> is the CONTENT-box dimension and the slot it distributes is
        /// therefore the outer size (css-page-3 §5.3.2/§5.3.3's fixed-dimension equality:
        /// <c>margin + border + padding + width + padding + border + margin = the margin area's
        /// extent</c>), and <see cref="ApplyBoxModel"/> SUBTRACTS the same amount back to reach the
        /// content box the caller paints into.
        ///
        /// <paramref name="basisPt"/> is the CONTAINING BLOCK's extent along this axis — its WIDTH for
        /// the left/right edges, its HEIGHT for the top/bottom ones. css-page-3 §6 overrides CSS 2.1
        /// §8.3/§8.4 here, which resolve every edge against the containing block's width: "For right
        /// and left values, percentages are relative to the width of the containing block; for top and
        /// bottom values, percentages are relative to the height of the containing block."
        ///
        /// The containing block is the page-margin box's own slot in the margin area (§5.3.1): for a
        /// top or bottom row, the content band's width by the used page margin's thickness; for a left
        /// or right column, that margin's thickness by the content band's height; and for a corner, the
        /// rectangle where the two page margins meet. <see cref="MarginAreaWidth"/> and
        /// <see cref="MarginAreaHeight"/> resolve those two dimensions from the box's name.
        ///
        /// Padding may not be negative (CSS 2.1 §8.4); a margin may be, which is how a footer band
        /// on a page margin shallower than the inset it wants grows back over the page the way a
        /// browser's print-footer overlay does.
        ///
        /// Composed from <see cref="MarginExtent"/>, <see cref="BorderExtent(MarginStyleRule,StyleDeclaration,double,bool)"/> and
        /// <see cref="PaddingExtent(MarginStyleRule,StyleDeclaration,double,double,bool)"/> (closing #943 - border is now part of this, resolved and
        /// charged exactly like margin/padding already were) so <see cref="ApplyBoxModel"/> and
        /// <see cref="GetMarginBoxRect"/>'s own <c>Outer</c> pick it up with no further change.
        /// </summary>
        internal static (double Start, double End) BoxModelExtent(
            MarginStyleRule rule, StyleDeclaration? pageStyle, double remPt, double basisPt, bool horizontal)
        {
            var (marginStart, marginEnd) = MarginExtent(rule, pageStyle, remPt, basisPt, horizontal);
            var (borderStart, borderEnd) = BorderExtent(rule, pageStyle, remPt, horizontal);
            var (paddingStart, paddingEnd) = PaddingExtent(rule, pageStyle, remPt, basisPt, horizontal);
            return (marginStart + borderStart + paddingStart, marginEnd + borderEnd + paddingEnd);
        }

        /// <summary>
        /// The margin half of <see cref="BoxModelExtent"/>, split out so a caller that needs only the
        /// border-box rect (background/border painting - see <see cref="ApplyMarginOnly"/>) doesn't have
        /// to resolve padding/border too. Unlike padding, a margin may be negative (CSS 2.1 §8.4) - see
        /// <see cref="BoxModelExtent"/>'s own remarks on why.
        /// </summary>
        internal static (double Start, double End) MarginExtent(
            MarginStyleRule rule, StyleDeclaration? pageStyle, double remPt, double basisPt, bool horizontal)
        {
            var style = rule.Style;
            var emPt = ResolveFontSizePt(style, pageStyle);

            double Len(string? value) => string.IsNullOrWhiteSpace(value)
                ? 0
                : DomParser.ParseLengthToPdfPoints(value, new PageLengthContext(emPt, remPt, basisPt)) ?? 0;

            return horizontal
                ? (Len(style.MarginLeft), Len(style.MarginRight))
                : (Len(style.MarginTop), Len(style.MarginBottom));
        }

        /// <summary>
        /// The padding half of <see cref="BoxModelExtent"/>, split out so <see cref="ApplyMarginAndBorder"/>
        /// (the padding-box rect - a <c>background-origin</c>/<c>-clip: padding-box</c> layer's own
        /// positioning/clip area, and the default per CSS Backgrounds 3 §3.9/§3.10) can stop one step
        /// short of it. Clamped to zero, unlike margin - CSS 2.1 §8.4 disallows a negative padding.
        /// </summary>
        internal static (double Start, double End) PaddingExtent(
            MarginStyleRule rule, StyleDeclaration? pageStyle, double remPt, double basisPt, bool horizontal)
            => PaddingExtent(rule.Style, pageStyle, remPt, basisPt, horizontal);

        /// <summary>
        /// The <see cref="StyleDeclaration"/>-based overload <see cref="PaddingExtent(MarginStyleRule,StyleDeclaration,double,double,bool)"/>
        /// delegates to - see that overload's own remarks and <see cref="BorderExtent(StyleDeclaration,StyleDeclaration,double,bool)"/>'s
        /// (issue #1147).
        /// </summary>
        internal static (double Start, double End) PaddingExtent(
            StyleDeclaration style, StyleDeclaration? pageStyle, double remPt, double basisPt, bool horizontal)
        {
            var emPt = ResolveFontSizePt(style, pageStyle);

            double Len(string? value) => string.IsNullOrWhiteSpace(value)
                ? 0
                : Math.Max(0, DomParser.ParseLengthToPdfPoints(value, new PageLengthContext(emPt, remPt, basisPt)) ?? 0);

            return horizontal
                ? (Len(style.PaddingLeft), Len(style.PaddingRight))
                : (Len(style.PaddingTop), Len(style.PaddingBottom));
        }

        /// <summary>
        /// A margin box's own border width per axis (css-page-3 §5.1's whole box model - closes #943).
        /// Unlike <see cref="MarginExtent"/>/<see cref="PaddingExtent(MarginStyleRule,StyleDeclaration,double,double,bool)"/>, <c>border-*-width</c> never
        /// accepts a percentage, so this needs no containing-block basis, only the box's own em (for a
        /// value like <c>0.1em</c>) via <see cref="ResolveBorderWidthPt"/>, which also treats
        /// <c>border-*-style: none</c>/<c>hidden</c> as zero width regardless of any declared
        /// <c>border-*-width</c> (CSS 2.1 §8.5.3).
        /// </summary>
        internal static (double Start, double End) BorderExtent(
            MarginStyleRule rule, StyleDeclaration? pageStyle, double remPt, bool horizontal)
            => BorderExtent(rule.Style, pageStyle, remPt, horizontal);

        /// <summary>
        /// The <see cref="StyleDeclaration"/>-based overload <see cref="BorderExtent(MarginStyleRule,StyleDeclaration,double,bool)"/>
        /// delegates to - split out so a caller with no <see cref="MarginStyleRule"/> wrapper (the
        /// <c>@page</c> box's own border, resolved from its per-declaration-merged page style rather
        /// than a single margin-box rule - see <see cref="PageRuleResolver.ResolvePageBorderAndPadding"/>)
        /// can reuse the identical box-model math instead of re-deriving it (issue #1147).
        /// </summary>
        internal static (double Start, double End) BorderExtent(
            StyleDeclaration style, StyleDeclaration? pageStyle, double remPt, bool horizontal)
        {
            var emPt = ResolveFontSizePt(style, pageStyle);

            double Width(string? widthValue, string? styleValue) => ResolveBorderWidthPt(widthValue, styleValue, emPt, remPt);

            return horizontal
                ? (Width(style.BorderLeftWidth, style.BorderLeftStyle), Width(style.BorderRightWidth, style.BorderRightStyle))
                : (Width(style.BorderTopWidth, style.BorderTopStyle), Width(style.BorderBottomWidth, style.BorderBottomStyle));
        }

        /// <summary>
        /// Resolves one margin-box border edge's width in points. In practice
        /// <paramref name="widthValue"/> is never the bare <c>thin</c>/<c>medium</c>/<c>thick</c>
        /// keyword by the time it reaches here - the <c>border-*-width</c> CSS-OM property already
        /// resolves those to their UA-default pixel lengths (<see cref="Length.Thin"/>/
        /// <see cref="Length.Medium"/>/<see cref="Length.Thick"/>: <c>1px</c>/<c>3px</c>/<c>5px</c>,
        /// confirmed empirically) at declaration-set time, the same as it does for a normal element's
        /// <c>border-*-width</c> (which is why <see cref="CssValueParser.GetActualBorderWidth"/>'s own
        /// hardcoded thin/medium/thick branch is equally unreachable there) - so those three keyword
        /// cases below are a defensive fallback, not the common path; the ordinary length parse handles
        /// every real declaration.
        /// <c>border-*-style</c>'s own initial value is <c>none</c> (CSS 2.1 §8.5.3), so an
        /// <em>unset</em> style computes to <c>none</c> exactly like an explicit one - both force width
        /// to zero regardless of any declared <c>border-*-width</c>, the same as <c>hidden</c>.
        /// </summary>
        internal static double ResolveBorderWidthPt(string? widthValue, string? styleValue, double emPt, double remPt)
        {
            if (string.IsNullOrWhiteSpace(styleValue) ||
                string.Equals(styleValue, Keywords.None, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(styleValue, Keywords.Hidden, StringComparison.OrdinalIgnoreCase))
                return 0;

            var value = string.IsNullOrWhiteSpace(widthValue) ? Keywords.Medium : widthValue;
            return value switch
            {
                Keywords.Thin => Length.Thin.Value * Length.PointsPerPx,
                Keywords.Medium => Length.Medium.Value * Length.PointsPerPx,
                Keywords.Thick => Length.Thick.Value * Length.PointsPerPx,
                _ => Math.Max(0, DomParser.ParseLengthToPdfPoints(value, new PageLengthContext(emPt, remPt, 0)) ?? 0)
            };
        }

        /// <summary>
        /// Applies a margin box's margin and padding to its rect, so <c>content</c> is painted in the
        /// content box rather than the border box. Per css-page-3 §5.1 a margin box is a block-level
        /// box that accepts the whole box model, and <see cref="GetMarginBoxRect"/> already resolves
        /// <c>width</c>/<c>height</c> from the same declaration; margin and padding were simply never
        /// read.
        ///
        /// It matters because a text margin box is painted with a single <c>DrawString</c> into this
        /// rect, so <c>vertical-align</c> offers exactly three positions within it and nothing else
        /// moves the content -- <c>line-height</c> included. On a 1.5in bottom margin those three are
        /// 98pt, 49pt and 0pt from the page edge, and a page number that has to land 15pt from the
        /// edge (which is where a browser's print footer sits) cannot be expressed at all. A negative
        /// margin covers the other end of the same problem: a browser's footer band is an overlay over
        /// the page rather than a box inside the page margin, so it keeps that 15pt inset even on a
        /// margin thinner than 15pt, which a margin box can only follow by growing past its band.
        ///
        /// This subtracts exactly what <see cref="GetMarginBoxRect"/> added for an explicitly sized
        /// box, so a declared <c>width</c> survives as the content width rather than being charged
        /// for its own padding twice. For an auto-sized box the slot really was an outer allocation,
        /// and subtracting is what turns it into the content box.
        /// </summary>
        /// <param name="rect">the box's slot, as <see cref="GetMarginBoxRect"/> allocated it</param>
        /// <param name="rule">the <c>@page</c> margin-box rule whose box model to apply</param>
        /// <param name="pageStyle">the base <c>@page</c> declaration, for the em basis</param>
        /// <param name="remPt">the root element's font size, in points</param>
        /// <param name="containingBlockWidthPt">
        /// The width of this box's containing block — the percentage basis for the left and right
        /// edges. See <see cref="MarginAreaWidth"/>.
        /// </param>
        /// <param name="containingBlockHeightPt">
        /// The height of this box's containing block — the percentage basis for the top and bottom
        /// edges, which is a DIFFERENT number per css-page-3 §6. See <see cref="MarginAreaHeight"/>.
        /// </param>
        internal static Rect ApplyBoxModel(Rect rect, MarginStyleRule rule, StyleDeclaration? pageStyle,
            double remPt, double containingBlockWidthPt, double containingBlockHeightPt)
        {
            var (left, right) = BoxModelExtent(rule, pageStyle, remPt, containingBlockWidthPt, horizontal: true);
            var (top, bottom) = BoxModelExtent(rule, pageStyle, remPt, containingBlockHeightPt, horizontal: false);
            return Shrink(rect, left, top, right, bottom);
        }

        /// <summary>
        /// Shrinks <paramref name="rect"/> to the margin box's own border-box - its outer slot
        /// (<see cref="GetMarginBoxRect"/>) minus its own margin only, per <see cref="MarginExtent"/>.
        /// The background/border paint rect: background's <c>background-origin</c>/<c>-clip:
        /// border-box</c> layer positions/clips against exactly this, and border itself paints at this
        /// rect's own four edges (see <see cref="PaintBorder"/>).
        /// </summary>
        internal static Rect ApplyMarginOnly(Rect rect, MarginStyleRule rule, StyleDeclaration? pageStyle,
            double remPt, double containingBlockWidthPt, double containingBlockHeightPt)
        {
            var (left, right) = MarginExtent(rule, pageStyle, remPt, containingBlockWidthPt, horizontal: true);
            var (top, bottom) = MarginExtent(rule, pageStyle, remPt, containingBlockHeightPt, horizontal: false);
            return Shrink(rect, left, top, right, bottom);
        }

        /// <summary>
        /// Shrinks <paramref name="rect"/> to the margin box's own padding-box - its border-box
        /// (<see cref="ApplyMarginOnly"/>) minus its own border width. The default
        /// <c>background-origin</c>/<c>-clip</c> positioning/clip area (CSS Backgrounds 3 §3.9/§3.10) -
        /// distinct from the border-box now that a margin box's own border can be non-zero (#943).
        /// </summary>
        internal static Rect ApplyMarginAndBorder(Rect rect, MarginStyleRule rule, StyleDeclaration? pageStyle,
            double remPt, double containingBlockWidthPt, double containingBlockHeightPt)
        {
            var (marginLeft, marginRight) = MarginExtent(rule, pageStyle, remPt, containingBlockWidthPt, horizontal: true);
            var (marginTop, marginBottom) = MarginExtent(rule, pageStyle, remPt, containingBlockHeightPt, horizontal: false);
            var (borderLeft, borderRight) = BorderExtent(rule, pageStyle, remPt, horizontal: true);
            var (borderTop, borderBottom) = BorderExtent(rule, pageStyle, remPt, horizontal: false);
            return Shrink(rect, marginLeft + borderLeft, marginTop + borderTop, marginRight + borderRight, marginBottom + borderBottom);
        }

        /// <summary>
        /// Shared box-model rect shrink - <see cref="ApplyBoxModel"/>/<see cref="ApplyMarginOnly"/>/
        /// <see cref="ApplyMarginAndBorder"/> differ only in which extents they resolve before calling
        /// this. <c>Rect</c> refuses a negative extent; a caller's own positive-size guard then skips
        /// the box, which is what an over-padded/over-bordered box should do anyway. Promoted to
        /// internal so <c>PdfGenerator</c> can derive the page box's own border-box/padding-box/
        /// content-box rects from the same primitive (issue #1147) instead of re-deriving the shrink
        /// arithmetic a second time.
        /// </summary>
        internal static Rect Shrink(Rect rect, double left, double top, double right, double bottom)
        {
            if (left == 0 && right == 0 && top == 0 && bottom == 0)
                return rect;

            return new Rect(rect.X + left, rect.Y + top,
                Math.Max(0, rect.Width - left - right),
                Math.Max(0, rect.Height - top - bottom));
        }

        /// <summary>
        /// The WIDTH of <paramref name="name"/>'s containing block (css-page-3 §5.3.1) — the basis a
        /// <c>margin-left</c>/<c>margin-right</c>/<c>padding-left</c>/<c>padding-right</c> percentage
        /// resolves against. A left or right column is as wide as that page margin; a corner is as wide
        /// as the margin it sits in; a top or bottom row spans the content band.
        /// </summary>
        internal static double MarginAreaWidth(string name, Size page, double mL, double mR) => name switch
        {
            "top-left-corner" or "bottom-left-corner" or "left-top" or "left-middle" or "left-bottom" => mL,
            "top-right-corner" or "bottom-right-corner" or "right-top" or "right-middle" or "right-bottom" => mR,
            _ => page.Width - mL - mR,
        };

        /// <summary>
        /// The HEIGHT of <paramref name="name"/>'s containing block (css-page-3 §5.3.1) — the basis a
        /// <c>margin-top</c>/<c>margin-bottom</c>/<c>padding-top</c>/<c>padding-bottom</c> percentage
        /// resolves against, and a different number from <see cref="MarginAreaWidth"/> for every box.
        /// A top or bottom row is as tall as that page margin; a corner is as tall as the margin it sits
        /// in; a left or right column spans the content band's height.
        /// </summary>
        internal static double MarginAreaHeight(string name, Size page, double mT, double mB) => name switch
        {
            "top-left-corner" or "top-right-corner" or "top-left" or "top-center" or "top-right" => mT,
            "bottom-left-corner" or "bottom-right-corner" or "bottom-left" or "bottom-center" or "bottom-right" => mB,
            _ => page.Height - mT - mB,
        };

        /// <summary>
        /// Detects and resolves an <c>&lt;image&gt;</c>-valued <c>content</c> (a bare <c>url()</c>, or
        /// one of the gradient functions) on a margin box - per CSS Paged Media Level 3 §7, a margin
        /// box's <c>content</c> accepts an <c>&lt;image&gt;</c> value, not just text/counter/string
        /// content. Mirrors the same first-token image detection <see cref="CssContentEngine.ApplyContent"/>
        /// uses for in-flow <c>content</c> (an image value makes the whole declaration an image, not
        /// text to append to) via the shared <see cref="CssContentEngine.IsGradientFunctionName"/>.
        /// Loaded images are cached by their raw declaration text across the whole document render,
        /// since the same margin-box rule (and so the same image) repeats identically on every page.
        /// </summary>
        internal static async ValueTask<CssImage?> ResolveContentImage(
            string contentValue,
            RenderContext renderContext,
            HtmlContainerInt htmlContainer,
            Dictionary<string, CssImage?> imageCache)
        {
            // An empty token list and a not-image-content first token both fall through to the same
            // "return null" outcome, so they collapse into a single false. The pooled ref-struct token
            // list is scoped to this block so it does not live across an await.
            bool isImageContent;
            {
                using var pooledTokens = CssValueParser.GetCssTokensPooled(contentValue);
                List<Token> tokens = pooledTokens;
                isImageContent = tokens.Count != 0 &&
                    (tokens[0].Type == TokenType.Url ||
                     (tokens[0] is { Type: TokenType.Function } ft && CssContentEngine.IsImageFunctionName(ft.Data)));
            }

            if (!isImageContent)
                return null;

            if (imageCache.TryGetValue(contentValue, out var cached))
                return cached;

            var image = new CssValueParser(renderContext).ParseImage(contentValue, htmlContainer);
            if (image != null)
                await image.EnsureLoadedAsync(htmlContainer);

            imageCache[contentValue] = image;
            return image;
        }

        /// <summary>
        /// The pictures of a content list that has more in it than one picture, in order; their places in its text are those of <see cref="PictureCharacter"/>. A gradient or barcode
        /// among text has no size and is left out.
        /// </summary>
        internal static async ValueTask<List<CssImage>> ResolvePicturesAmongText(
            string contentValue, RenderContext renderContext, HtmlContainerInt htmlContainer, Dictionary<string, CssImage?> imageCache)
        {
            var pictures = new List<CssImage>();
            foreach (var declaration in DeclarationsOf(contentValue))
            {
                if (await ResolveContentImage(declaration, renderContext, htmlContainer, imageCache) is { } picture) pictures.Add(picture);
                else pictures.Add(new CssImage.Url(declaration));
            }

            return pictures;

            // The pooled token list must not live across an await.
            static List<string> DeclarationsOf(string contentValue)
            {
                using var pooledTokens = CssValueParser.GetCssTokensPooled(contentValue);
                List<Token> tokens = pooledTokens;
                if (tokens.Count(static token => token.Type is not TokenType.Whitespace) < 2) return [];

                return [.. tokens.Where(CssContentEngine.IsPicture).Select(static token => new[] { token }.ToText())];
            }
        }

        /// <summary>A <c>content</c> value up to the slash before its alternative text.</summary>
        private static string? WithoutAlternative(string? contentValue)
        {
            if (contentValue is null || !contentValue.Contains('/')) return contentValue;

            using var pooledTokens = CssValueParser.GetCssTokensPooled(contentValue);
            List<Token> tokens = pooledTokens;
            var shown = CssContentEngine.LengthWithoutAlternative(tokens);
            return shown == tokens.Count ? contentValue : tokens.GetRange(0, shown).ToText().Trim();
        }

        /// <summary>
        /// Paints one margin box's own <c>background</c> then <c>border</c>, in that order - matching
        /// normal CSS box painting order and #943's own suggested placement ("between the background
        /// fill and the content"). <paramref name="outerRect"/> is the box's slot as
        /// <see cref="GetMarginBoxRect"/> allocated it (unconditionally, even for a box with no
        /// <c>content</c> at all - a margin box can be a purely decorative band). Background layers pick
        /// between the border-box (<see cref="ApplyMarginOnly"/>), padding-box
        /// (<see cref="ApplyMarginAndBorder"/>) and content-box (<see cref="ApplyBoxModel"/>) rects per
        /// their own <c>background-origin</c>/<c>-clip</c> value via
        /// <see cref="LayeredBackgroundPainter.PaintAsync"/> - the same shared primitive the <c>@page</c>
        /// box's own background uses (see that class's own remarks). Border paints through
        /// <see cref="PaintBorder"/>, which mitres the four edges at the corners like an ordinary box's.
        /// </summary>
        internal static async ValueTask PaintBackgroundAndBorder(
            Canvas canvas, Rect outerRect, Size pageSize, MarginStyleRule rule, StyleDeclaration? pageStyle,
            double remPt, double containingBlockWidthPt, double containingBlockHeightPt,
            RenderContext renderContext, HtmlContainerInt htmlContainer,
            Dictionary<string, IReadOnlyList<CssImage?>?> backgroundImageCache)
        {
            // Root is only ever null before the document's initial layout, which has already run by the
            // time page rendering (and so margin-box painting) begins - null here would mean there's no
            // laid-out document at all to be generating a PDF page for (see PaintImage's own remarks,
            // which this mirrors for consistency between the two).
            if (htmlContainer.Root is not { } rootBox)
                return;

            var borderBoxRect = ApplyMarginOnly(outerRect, rule, pageStyle, remPt, containingBlockWidthPt, containingBlockHeightPt);
            if (borderBoxRect.Width <= 0 || borderBoxRect.Height <= 0)
                return;

            // Built by shrinking borderBoxRect further (border, then padding) rather than independently
            // re-deriving margin+border(+padding) from outerRect the way the public ApplyMarginAndBorder/
            // ApplyBoxModel do - those stay as their own tested, single-purpose API for a caller that only
            // needs one rect (e.g. Render's content-path ApplyBoxModel call below), but resolving all
            // three margin-box rects here from the same outer slot would otherwise re-parse the same
            // margin/border/padding declarations up to three times over.
            var emPt = ResolveFontSizePt(rule.Style, pageStyle);
            var (borderLeft, borderRight) = BorderExtent(rule, pageStyle, remPt, horizontal: true);
            var (borderTop, borderBottom) = BorderExtent(rule, pageStyle, remPt, horizontal: false);
            var paddingBoxRect = Shrink(borderBoxRect, borderLeft, borderTop, borderRight, borderBottom);

            var (paddingLeft, paddingRight) = PaddingExtent(rule, pageStyle, remPt, containingBlockWidthPt, horizontal: true);
            var (paddingTop, paddingBottom) = PaddingExtent(rule, pageStyle, remPt, containingBlockHeightPt, horizontal: false);
            var contentBoxRect = Shrink(paddingBoxRect, paddingLeft, paddingTop, paddingRight, paddingBottom);

            var pixelsPerPoint = renderContext.LayoutUnitsPerPoint;

            Rect ToPixelRect(Rect r) => new(r.X * pixelsPerPoint, r.Y * pixelsPerPoint, r.Width * pixelsPerPoint, r.Height * pixelsPerPoint);

            var borderBoxPx = ToPixelRect(borderBoxRect);
            var paddingBoxPx = ToPixelRect(paddingBoxRect);
            var contentBoxPx = ToPixelRect(contentBoxRect);
            // background-attachment: fixed's positioning area is the page box, the same paginated-media
            // convention the canvas (html/body) background already uses - not this one box's own rect.
            var pageBoxPx = new Rect(0, 0, pageSize.Width * pixelsPerPoint, pageSize.Height * pixelsPerPoint);

            Rect ResolvePositioningRect(string value) => value switch
            {
                Keywords.ContentBox => contentBoxPx,
                Keywords.BorderBox => borderBoxPx,
                // padding-box is the initial value (CSS Backgrounds 3 §3.9/§3.10) and what an
                // unrecognized/empty value falls back to.
                _ => paddingBoxPx,
            };

            var boxColor = ResolveColor(rule.Style, pageStyle, htmlContainer, renderContext);

            await LayeredBackgroundPainter.PaintAsync(
                canvas, rule.Style, renderContext, htmlContainer, rootBox, emPt,
                ResolvePositioningRect, pageBoxPx, backgroundImageCache, boxColor);

            PaintBorder(canvas, borderBoxPx, rule.Style, emPt, remPt, pixelsPerPoint, renderContext, boxColor);
        }

        /// <summary>
        /// Paints a margin box's own border at <paramref name="borderBoxRect"/>'s edges through
        /// <see cref="BoxEdgesDrawHandler.DrawBoxEdges(Canvas, Rect, BoxEdgesDrawHandler.EdgeSet, BorderRadii?, bool)"/>, the primitive an ordinary
        /// box's border uses, so adjacent edges mitre at the corners. <c>border-color</c>'s own initial value
        /// is <c>currentcolor</c> (CSS Backgrounds 3 §4), so an edge with no explicit color (or an
        /// explicit <c>currentcolor</c>) resolves against the box's own already-resolved text
        /// <c>color</c>, which is <paramref name="color"/> when the caller has resolved it through the page context and the root element
        /// (<see cref="ResolveColor"/>), else the style's own <c>color</c>, black without one.
        /// Internal (not private) so <c>PdfGenerator</c> can reuse it for the page box's own border - a
        /// distinct paint layer from a page-<em>margin</em>-box's border (this method still paints those
        /// too, via <see cref="PaintBackgroundAndBorder"/>) but identical box-model math (issue #1147).
        /// </summary>
        internal static void PaintBorder(Canvas g, Rect borderBoxRect, StyleDeclaration style,
            double emPt, double remPt, double pixelsPerPoint, RenderContext renderContext, PaintColor? color = null)
        {
            // borderBoxRect is already known positive-size here - the sole caller, PaintBackgroundAndBorder,
            // returns before this call otherwise. emPt is the same em-basis BorderExtent already used to
            // charge this box's own space - a border-*-width of "0.1em" must paint at the identical width
            // it was charged, or content would sit under (or float above) the stroke it made room for.
            var colorParser = new CssValueParser(renderContext);
            var textColor = color ?? (string.IsNullOrEmpty(style.Color) ? PaintColor.Black : colorParser.GetActualColor(style.Color));

            // An edge with no explicit colour resolves currentColor exactly as
            // DerivedStyle.ResolveBorderSideColor does for an ordinary box: against the text colour
            // normally, but against the fixed light base when the edge is bevelled - a page box is
            // never a table display type, so it always takes that base. Without the second arm an
            // `@page { border: 20px inset }` would shade black text into a bevel the identical
            // declaration on a <div> no longer produces.
            //
            // The literal "initial" counts as "no explicit colour" here: an omitted slot of a `border`/
            // `border-top` shorthand is exported as that sentinel (ShorthandProperty.Export, and see
            // OptionValueConverter), and border-*-color's initial value IS currentcolor. Resolving it
            // through GetActualColor instead yields black, whatever the style - which is how
            // `border-top: 4pt inset` came out a shade of black on a margin box while the identical
            // declaration on a <div>, whose cascade path leaves the longhand at `currentcolor`, came
            // out the two greys, and how a flat `border-bottom: 6pt solid` under `color: red` came out
            // black rather than red.
            PaintColor ResolveBorderColor(string? colorValue, LineStyle lineStyle) =>
                string.IsNullOrWhiteSpace(colorValue) ||
                colorValue.Equals(Keywords.CurrentColor, StringComparison.OrdinalIgnoreCase) ||
                colorValue.Equals(Keywords.Initial, StringComparison.OrdinalIgnoreCase)
                    ? BorderBevelColors.IsBeveled(lineStyle) ? BorderBevelColors.CurrentColorBase : textColor
                    : colorParser.GetActualColor(colorValue);

            // The four edges are drawn together by the same routine an ordinary box's border goes through, so adjacent edges mitre along the
            // diagonal from the border box's outer corner to its inner corner instead of overlapping, and a bevelled one shades per side
            // (issue #1237).
            BoxEdgesDrawHandler.Edge ResolveEdge(string? widthValue, string? styleValue, string? colorValue)
            {
                if (!Map.LineStyles.TryGetValue(styleValue ?? string.Empty, out var lineStyle))
                    lineStyle = LineStyle.None;

                var widthPx = ResolveBorderWidthPt(widthValue, styleValue, emPt, remPt) * pixelsPerPoint;
                return new BoxEdgesDrawHandler.Edge(widthPx, lineStyle, ResolveBorderColor(colorValue, lineStyle), IsPhysical: true, IsPainted: true);
            }

            BoxEdgesDrawHandler.DrawBoxEdges(g, borderBoxRect, new BoxEdgesDrawHandler.EdgeSet(
                ResolveEdge(style.BorderTopWidth, style.BorderTopStyle, style.BorderTopColor),
                ResolveEdge(style.BorderRightWidth, style.BorderRightStyle, style.BorderRightColor),
                ResolveEdge(style.BorderBottomWidth, style.BorderBottomStyle, style.BorderBottomColor),
                ResolveEdge(style.BorderLeftWidth, style.BorderLeftStyle, style.BorderLeftColor)));
        }

        /// <summary>
        /// Paints a margin box's image content via the same <see cref="CssImagePainter"/>/
        /// <see cref="BackgroundImageDrawHandler"/> pipeline used for in-flow <c>content: url(...)</c>
        /// (<c>FragmentPainter.PaintContentImage</c>) - natural size, aligned within the box per
        /// <paramref name="positionList"/> (a CSS <c>background-position</c> value derived from the
        /// box's resolved <c>text-align</c>/<c>vertical-align</c>, so an image follows the same
        /// alignment its text content would - CSS Paged Media Level 3 §7.2), clipped to the box, no
        /// repeat. The rect arrives in raw, unshrunk PDF-point space so it is pre-multiplied by <c>PixelsPerPoint</c> into <paramref name="canvas"/>'s
        /// own layout-unit space.
        /// <paramref name="htmlContainer"/>'s root box stands in for the (non-existent, for a margin
        /// box) owning <c>CssBox</c> that <see cref="BackgroundLayerResolver"/> needs for potential
        /// em/rem length resolution - unreachable for the keyword position/"auto" values used here, but
        /// a real, already-laid-out box is a safe, defensible fallback if that ever changes. A
        /// gradient's own stop-position/explicit-radius <c>em</c>/<c>ex</c>/<c>ch</c> units (issues
        /// #823/#824) would otherwise resolve against this root box's font-size instead of the margin
        /// box's own declared font-size when the two differ (issue #827) - <paramref name="emSizePt"/>
        /// (the same <see cref="ResolveFontSizePt(StyleDeclaration,StyleDeclaration?)"/> resolution the
        /// margin box's own text content and its width/height em-basis already use, css-page-3 §8)
        /// overrides <see cref="StyleCarrier.GetEmHeight"/> for that resolution specifically. <c>rem</c> is
        /// unaffected - it always resolves against the document root's font-size regardless of context,
        /// which <paramref name="htmlContainer"/>'s root box's own <see cref="StyleCarrier.GetRemHeight"/>
        /// already correctly is.
        /// </summary>
        private static void PaintImage(Canvas canvas, CssImage image, Rect rect, string positionList, RenderContext renderContext,
            HtmlContainerInt htmlContainer, double? emSizePt, PaintColor boxColor)
        {
            // Root is only ever null before the document's initial layout, which has already run by
            // the time page rendering (and so margin-box painting) begins - null here would mean
            // there's no laid-out document at all to be generating a PDF page for.
            if (htmlContainer.Root is not { } rootBox)
                return;

            var pixelsPerPoint = renderContext.LayoutUnitsPerPoint;
            var paintRect = new Rect(rect.X * pixelsPerPoint, rect.Y * pixelsPerPoint, rect.Width * pixelsPerPoint, rect.Height * pixelsPerPoint);

            CssImagePainter.Paint(canvas, image, layerIndex: 0,
                originRect: paintRect, clipRect: paintRect, roundedClipPath: null,
                positionList: positionList, sizeList: Keywords.Auto, repeatList: "no-repeat",
                attachmentList: Keywords.Scroll, viewportRect: paintRect, box: rootBox,
                drawBrush: brush =>
                {
                    canvas.DrawRectangle(brush, paintRect.X, paintRect.Y, paintRect.Width, paintRect.Height);
                    brush.Dispose();
                },
                gradientEmSizePt: emSizePt,
                // The margin box's text colour (its own, else the page context's, else the root element's): the root box passed above is
                // only the geometry stand-in.
                currentColor: boxColor);
        }

        /// <summary>
        /// Resolves a margin box's text <c>content</c> declaration - string literals, <c>counter()</c>/
        /// <c>counters()</c>, and <c>string()</c> - against this page's context. <c>string()</c>'s page
        /// attribution goes through <see cref="ResolveNamedString"/> via <see cref="HtmlContainerInt.SlotStartingAt"/>,
        /// the same table <paramref name="pageY"/> itself was derived from - see that method's own
        /// <c>pageIndexOf</c> doc for why a raw Y-range window isn't used here. With <paramref name="hasPlacesOfPictures"/> the text has a
        /// <see cref="PictureCharacter"/> for each picture in the list.
        /// </summary>
        internal static string? ResolveContent(
            string contentValue,
            int pageNumber,
            int totalPages,
            double pageY,
            HtmlContainerInt htmlContainer,
            IReadOnlyList<NamedString> namedStrings,
            bool hasPlacesOfPictures = false)
        {
            if (contentValue.Equals("none", StringComparison.OrdinalIgnoreCase))
                return null;

            using var pooledTokens = CssValueParser.GetCssTokensPooled(contentValue);
            List<Token> tokens = pooledTokens;
            var text = ResolveTokens(tokens, pageNumber, totalPages, pageY, htmlContainer, namedStrings);
            if (!hasPlacesOfPictures) text = text.Replace(PictureCharacter.ToString(), "");
            return text.Length > 0 ? text : null;
        }

        // The text of a list of content items against this page's context; prince-script() resolves each of its own items through it again.
        private static string ResolveTokens(
            IReadOnlyList<Token> tokens,
            int pageNumber,
            int totalPages,
            double pageY,
            HtmlContainerInt htmlContainer,
            IReadOnlyList<NamedString> namedStrings)
        {
            var sb = new StringBuilder();

            foreach (var token in tokens)
            {
                switch (token)
                {
                    case { Type: TokenType.String } stringToken:
                        sb.Append(stringToken.Data);
                        break;
                    case var picture when CssContentEngine.IsPicture(picture):
                        sb.Append(PictureCharacter);
                        break;
                    case { Type: TokenType.Function, Data: FunctionNames.ScriptFunction } scriptToken:
                    {
                        var args = scriptToken.ArgumentTokens.Where(t => t.Type != TokenType.Whitespace).ToList();
                        if (args.Count == 0)
                            break;

                        var values = new List<string>();
                        for (var i = 2; i < args.Count; i += 2)
                            values.Add(ResolveTokens([args[i]], pageNumber, totalPages, pageY, htmlContainer, namedStrings));

                        sb.Append(htmlContainer.CallScriptFunction(args[0].Data.ToString(), values));
                        break;
                    }
                    case { Type: TokenType.Function, Data: "counter" } counterToken:
                    {
                        var args = counterToken.ArgumentTokens
                            .Where(t => t.Type != TokenType.Whitespace)
                            .ToArray();
                        if (args.Length > 0 && args[0] is { Type: TokenType.Hash or TokenType.AtKeyword or TokenType.Ident } nameToken)
                        {
                            // counter(page, <style>) and counter(pages, <style>): the style names a predefined or @counter-style list; none means decimal.
                            var value = nameToken.Data.Equals("pages", StringComparison.OrdinalIgnoreCase) ? totalPages : pageNumber;
                            var style = args.Length > 1 ? CssContentEngine.CounterStyleArgument(args.Where(t => t.Type != TokenType.Comma).ToArray(), 1) : Keywords.Decimal;
                            sb.Append(CssCounterEngine.FormatCounterValue(value, style, htmlContainer.CounterStyles));
                        }
                        break;
                    }
                    case { Type: TokenType.Function, Data: "string" } stringFunctionToken:
                    {
                        var args = stringFunctionToken.ArgumentTokens
                            .Where(t => t.Type != TokenType.Whitespace && t.Type != TokenType.Comma)
                            .ToArray();
                        if (args.Length > 0 && args[0] is { Type: TokenType.Hash or TokenType.AtKeyword or TokenType.Ident } nameToken)
                        {
                            var keyword = args.Length > 1 && args[1] is { Type: TokenType.Hash or TokenType.AtKeyword or TokenType.Ident } kw ? kw.Data.ToString() : "first";
                            var currentPageIndex = htmlContainer.SlotStartingAt(pageY);
                            sb.Append(ResolveNamedString(nameToken.Data.ToString(), keyword, currentPageIndex, htmlContainer.SlotStartingAt, namedStrings));
                        }
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Detects <c>content: element(&lt;name&gt; [, first|start|last|first-except]?)</c> (css-gcpm-3) -
        /// checked as an exclusive, first-checked whole-declaration match (mirroring how
        /// <see cref="ResolveContentImage"/>'s image detection already short-circuits before
        /// <see cref="ResolveContent"/>'s text resolution), since per spec <c>element()</c> cannot combine
        /// with any other <c>content</c> value.
        /// </summary>
        internal static bool TryParseElementFunction(
            string contentValue,
            [NotNullWhen(true)] out string? name,
            out string keyword)
        {
            name = null;
            keyword = "first";

            using var pooledTokens = CssValueParser.GetCssTokensPooled(contentValue);
            List<Token> tokens = pooledTokens;
            if (tokens is not [{ Type: TokenType.Function, Data: "element" } elementToken])
                return false;

            var args = elementToken.ArgumentTokens
                .Where(t => t.Type != TokenType.Whitespace && t.Type != TokenType.Comma)
                .ToArray();

            if (args.Length == 0 || args[0] is not { Type: TokenType.Ident } nameToken)
                return false;

            name = nameToken.Data.ToString();

            if (args.Length > 1)
            {
                if (args[1] is not { Type: TokenType.Ident } keywordToken)
                    return false;

                keyword = keywordToken.Data.ToString();
            }

            return true;
        }

        /// <summary>
        /// Resolves <c>string(&lt;name&gt;, first|start|last|first-except)</c> against the document-level
        /// <see cref="NamedString"/> list for the page starting at pagination slot <paramref name="currentPageIndex"/>.
        /// </summary>
        /// <param name="name">The <c>string-set</c> name (the <c>string()</c> function's first argument).</param>
        /// <param name="keyword">One of <c>first</c>/<c>start</c>/<c>last</c>/<c>first-except</c> (the
        /// <c>string()</c> function's optional second argument, defaulting to <c>first</c>).</param>
        /// <param name="currentPageIndex">The pagination slot of the page this margin box is being
        /// painted for, from the same <paramref name="pageIndexOf"/> table every candidate is measured
        /// against.</param>
        /// <param name="pageIndexOf">
        /// Maps a <see cref="NamedString"/>'s own document Y to the pagination slot that owns it - always
        /// <see cref="HtmlContainerInt.SlotStartingAt"/> in production, so every candidate is attributed to
        /// a page via the exact same authoritative table <paramref name="currentPageIndex"/> itself was
        /// derived from. This replaces an earlier design that compared a candidate's raw Y against
        /// <c>[pageY - epsilon, pageY + pageHeight + epsilon)</c> directly: two boxes at the very top of
        /// different columns on the *same* page can land on the same Y (both are "row 1" of their own
        /// column), and when that shared Y sits within a hairline of a page boundary, a symmetric epsilon
        /// widened at both ends of *every* page's window let a box on the far side of the boundary satisfy
        /// the near side's window too - observed against css4.pub's Icelandic dictionary, where a
        /// paragraph opening column 2 of one page was picked as the running header's "last" value for the
        /// *previous* page. Attributing every candidate to an unambiguous single slot up front - the same
        /// slot a fresh top-of-page box would resolve to via <see cref="HtmlContainerInt.SlotStartingAt"/>
        /// elsewhere - removes the overlap a symmetric window can't avoid, without reintroducing the
        /// original hairline-exclusion bug the epsilon existed to fix in the first place (a value meant to
        /// land exactly on a page's own top, but off by float noise, is still nudged onto that same page by
        /// the shared <see cref="HtmlContainerInt.PageBoundaryEpsilon"/> baked into <c>SlotStartingAt</c>).
        /// </param>
        /// <param name="namedStrings">The document-level named-string list, in registration order.</param>
        internal static string ResolveNamedString(
            string name,
            string keyword,
            int currentPageIndex,
            Func<double, int> pageIndexOf,
            IReadOnlyList<NamedString> namedStrings)
        {
            return RunningSelectionEngine.SelectByKeyword(
                namedStrings, name, keyword, currentPageIndex,
                static s => s.Name, static s => s.Y, pageIndexOf)?.Value ?? string.Empty;
        }

        /// <summary>
        /// Resolves <c>element(&lt;name&gt;, first|start|last|first-except)</c> (css-gcpm-3) against the
        /// document-level <see cref="RunningElement"/> list, for the page starting at pagination slot
        /// <paramref name="currentPageIndex"/> - the whole-box analog of <see cref="ResolveNamedString"/>,
        /// sharing its selection rules via <see cref="RunningSelectionEngine"/>. Returns the selected
        /// box's <see cref="CssBox"/> itself (not a value to draw), since <c>element()</c> content needs
        /// to be laid out for real against the margin box's own rect - see <c>RunningElementLayout</c>.
        /// </summary>
        internal static CssBox? ResolveRunningElement(
            string name,
            string keyword,
            int currentPageIndex,
            Func<double, int> pageIndexOf,
            IReadOnlyList<RunningElement> runningElements)
        {
            return RunningSelectionEngine.SelectByKeyword(
                runningElements, name, keyword, currentPageIndex,
                static r => r.Name, static r => r.Y, pageIndexOf)?.Box;
        }

        /// <summary>
        /// Returns the outer rectangle, in points, of a named margin box (css-page-3 section 5.3): its place along the side of the page is shared with the two other boxes there
        /// (<see cref="ShareSide"/>), across it the box fills the page margin unless it says otherwise (<see cref="AcrossTheMargin"/>), and a corner box fills its corner.
        /// Relative <c>width</c>/<c>height</c>/<c>min-*</c>/<c>max-*</c> values resolve per
        /// <see href="https://www.w3.org/TR/css-page-3/#margin-dimension">css-page-3</see>:
        /// <c>%</c> against the margin-area dimension the box sits in, <c>em</c>/<c>ex</c>/<c>ch</c>
        /// against the box's own computed font size (<c>ch</c> approximates <c>0.5em</c>), and
        /// <c>rem</c> against the root (<paramref name="remPt"/>). Viewport units (<c>vw</c>/<c>vh</c>/
        /// <c>vmin</c>/<c>vmax</c>, and their logical/small/large/dynamic variants) have no page context
        /// here, resolve to null, and the box sizes as <c>auto</c>.
        /// </summary>
        /// <param name="name">the name of the box</param>
        /// <param name="page">the size of the sheet</param>
        /// <param name="mL">the left page margin</param>
        /// <param name="mT">the top page margin</param>
        /// <param name="mR">the right page margin</param>
        /// <param name="mB">the bottom page margin</param>
        /// <param name="margins">the margin boxes of the page</param>
        /// <param name="pageStyle">the declarations of the page context</param>
        /// <param name="remPt">the font size of the root element</param>
        /// <param name="extents">the room the content of each box needs along its side; a box that is not in it needs none</param>
        internal static Rect GetMarginBoxRect(string name, Size page, double mL, double mT, double mR, double mB,
            IReadOnlyList<MarginStyleRule> margins, StyleDeclaration? pageStyle, double remPt, IReadOnlyDictionary<string, MarginBoxExtent>? extents = null)
        {
            var box = new MarginBoxSizing(pageStyle, remPt);
            var (width, height) = (page.Width - mL - mR, page.Height - mT - mB);

            Rect Row(string side, double top, double thickness, bool isBeforeThePage)
            {
                var (x, boxWidth) = ShareSide(name, [$"{side}-left", $"{side}-center", $"{side}-right"], width, margins, box, isHorizontal: true, extents);
                var (y, boxHeight) = AcrossTheMargin(FindMargin(margins, name), thickness, isBeforeThePage, box, isHorizontal: false);
                return new Rect(mL + x, top + y, boxWidth, boxHeight);
            }

            Rect Column(string side, double left, double thickness, bool isBeforeThePage)
            {
                var (y, boxHeight) = ShareSide(name, [$"{side}-top", $"{side}-middle", $"{side}-bottom"], height, margins, box, isHorizontal: false, extents);
                var (x, boxWidth) = AcrossTheMargin(FindMargin(margins, name), thickness, isBeforeThePage, box, isHorizontal: true);
                return new Rect(left + x, mT + y, boxWidth, boxHeight);
            }

            Rect Corner(double left, double thicknessX, bool isLeft, double top, double thicknessY, bool isTop)
            {
                var (x, boxWidth) = AcrossTheMargin(FindMargin(margins, name), thicknessX, isLeft, box, isHorizontal: true);
                var (y, boxHeight) = AcrossTheMargin(FindMargin(margins, name), thicknessY, isTop, box, isHorizontal: false);
                return new Rect(left + x, top + y, boxWidth, boxHeight);
            }

            var (right, bottom) = (page.Width - mR, page.Height - mB);

            return name switch
            {
                "top-left-corner" => Corner(0, mL, true, 0, mT, true),
                "top-right-corner" => Corner(right, mR, false, 0, mT, true),
                "bottom-left-corner" => Corner(0, mL, true, bottom, mB, false),
                "bottom-right-corner" => Corner(right, mR, false, bottom, mB, false),
                "top-left" or "top-center" or "top-right" => Row("top", 0, mT, true),
                "bottom-left" or "bottom-center" or "bottom-right" => Row("bottom", bottom, mB, false),
                "left-top" or "left-middle" or "left-bottom" => Column("left", 0, mL, true),
                "right-top" or "right-middle" or "right-bottom" => Column("right", right, mR, false),
                _ => Rect.Empty,
            };
        }

        /// <summary>Resolves the stated dimensions of a margin box to those of its margin box in the CSS sense: a declared width or height is that of its content.</summary>
        private readonly record struct MarginBoxSizing(StyleDeclaration? PageStyle, double RemPt)
        {
            internal double? Resolve(MarginStyleRule rule, string? value, double available, bool isHorizontal)
            {
                if (string.IsNullOrWhiteSpace(value)
                    || DomParser.ParseLengthToPdfPoints(value, new PageLengthContext(ResolveFontSizePt(rule.Style, PageStyle), RemPt, available)) is not { } length) return null;

                return length + Around(rule, available, isHorizontal);
            }

            internal double Around(MarginStyleRule rule, double available, bool isHorizontal)
            {
                var (start, end) = BoxModelExtent(rule, PageStyle, RemPt, available, isHorizontal);
                return start + end;
            }
        }

        /// <summary>The place and the outer size of a margin box between the edges of the page and the page area, where one box stands alone (css-page-3 section 5.3.3).</summary>
        private static (double Offset, double Size) AcrossTheMargin(MarginStyleRule? rule, double thickness, bool isBeforeThePage, MarginBoxSizing box, bool isHorizontal)
        {
            if (rule is null) return (0, thickness);

            var style = rule.Style;
            var (size, min, max, before, after) = isHorizontal
                ? (style.Width, style.MinWidth, style.MaxWidth, style.MarginLeft, style.MarginRight)
                : (style.Height, style.MinHeight, style.MaxHeight, style.MarginTop, style.MarginBottom);

            var outer = box.Resolve(rule, size, thickness, isHorizontal) ?? thickness;
            outer = Math.Min(outer, box.Resolve(rule, max, thickness, isHorizontal) ?? double.MaxValue);
            outer = Math.Max(outer, box.Resolve(rule, min, thickness, isHorizontal) ?? 0);

            var spare = thickness - outer;
            var (isBeforeAuto, isAfterAuto) = (before == Keywords.Auto && spare > 0, after == Keywords.Auto && spare > 0);

            // Where nothing gives, the margin at the edge of the sheet does: the box stands at the page area.
            return ((isBeforeAuto, isAfterAuto) switch
            {
                (true, true) => spare / 2,
                (false, true) => 0,
                (true, false) => spare,
                _ => isBeforeThePage ? spare : 0,
            }, outer);
        }

        internal static MarginStyleRule? FindMargin(IReadOnlyList<MarginStyleRule> margins, string name) =>
            margins.FirstOrDefault(m =>
                (m.Selector?.Text?.Trim().ToLowerInvariant() ?? "") == name);

        /// <summary>One of the three boxes at a side of the page: its stated outer size and limits, and the outer size its content needs.</summary>
        private readonly record struct SideBox(double? Size, double? Min, double? Max, MarginBoxExtent Content)
        {
            /// <summary>The narrowest and widest the box is by what it states, else by its content.</summary>
            internal MarginBoxExtent Extent => Size is { } size ? new MarginBoxExtent(size, size) : Content;
        }

        /// <summary>
        /// The place and outer size of a margin box along its side of the page (css-page-3 section 5.3.2): the box in the middle is centered, whatever the two others are, and what is
        /// <c>auto</c> shares the room in proportion to its content.
        /// </summary>
        private static (double Offset, double Size) ShareSide(string name, string[] names, double available, IReadOnlyList<MarginStyleRule> margins, MarginBoxSizing box,
            bool isHorizontal, IReadOnlyDictionary<string, MarginBoxExtent>? extents)
        {
            var boxes = names.Select(BoxOf).ToArray();
            var sizes = Shares(boxes, available);

            // A limit takes the place of the size it is over, and the others share again.
            if (Limit(static (box, size) => box.Max < size, static box => box.Max)) sizes = Shares(boxes, available);
            if (Limit(static (box, size) => box.Min > size, static box => box.Min)) sizes = Shares(boxes, available);

            return Array.IndexOf(names, name) switch
            {
                0 => (0, sizes[0]),
                1 => ((available - sizes[1]) / 2, sizes[1]),
                _ => (available - sizes[2], sizes[2]),
            };

            SideBox BoxOf(string boxName)
            {
                // A box that is not generated takes no room.
                if (FindMargin(margins, boxName) is not { } rule || !IsGenerated(rule)) return new SideBox(0, null, null, default);

                var (size, min, max) = isHorizontal ? (rule.Style.Width, rule.Style.MinWidth, rule.Style.MaxWidth) : (rule.Style.Height, rule.Style.MinHeight, rule.Style.MaxHeight);
                var around = box.Around(rule, available, isHorizontal);
                var content = extents is not null && extents.TryGetValue(boxName, out var extent) ? extent : default;

                return new SideBox(
                    box.Resolve(rule, size, available, isHorizontal), box.Resolve(rule, min, available, isHorizontal), box.Resolve(rule, max, available, isHorizontal),
                    new MarginBoxExtent(Math.Max(0, content.Min + around), Math.Max(0, content.Max + around)));
            }

            bool Limit(Func<SideBox, double, bool> isOver, Func<SideBox, double?> limit)
            {
                var hasChanged = false;
                for (var i = 0; i < boxes.Length; i++)
                {
                    if (!isOver(boxes[i], sizes[i])) continue;

                    boxes[i] = boxes[i] with { Size = limit(boxes[i]) };
                    hasChanged = true;
                }

                return hasChanged;
            }
        }

        private static double[] Shares(SideBox[] boxes, double available)
        {
            var (first, middle, last) = (boxes[0], boxes[1], boxes[2]);

            if (middle.Size is 0)
            {
                return (first.Size, last.Size) switch
                {
                    ({ } a, { } c) => [a, 0, c],
                    ({ } a, null) => [a, 0, Math.Max(0, available - a)],
                    (null, { } c) => [Math.Max(0, available - c), 0, c],
                    _ => FitTwo(first.Content, last.Content) is var (a, c) ? [a, 0, c] : [],
                };
            }

            // The boxes beside it are taken for one that is twice the larger of them, which leaves the middle one in the middle.
            var sides = new MarginBoxExtent(2 * Math.Max(first.Extent.Min, last.Extent.Min), 2 * Math.Max(first.Extent.Max, last.Extent.Max));
            var size = middle.Size ?? (first.Size is not null && last.Size is not null ? Math.Max(0, available - sides.Max) : FitTwo(middle.Content, sides).First);
            var side = Math.Max(0, (available - size) / 2);
            return [first.Size ?? side, size, last.Size ?? side];

            (double First, double Second) FitTwo(MarginBoxExtent one, MarginBoxExtent other)
            {
                var (from, by) = one.Max + other.Max < available
                    ? ((one.Max, other.Max), (one.Max, other.Max))
                    : one.Min + other.Min < available
                        ? ((one.Min, other.Min), (one.Max - one.Min, other.Max - other.Min))
                        : ((one.Min, other.Min), (one.Min, other.Min));

                if (by.Item1 + by.Item2 <= 0) by = (1, 1);
                var spare = available - from.Item1 - from.Item2;
                var share = from.Item1 + spare * by.Item1 / (by.Item1 + by.Item2);
                return (share, available - share);
            }
        }

        /// <summary>
        /// Resolves a margin box's computed font size in points: its own <c>font-size</c>, relative to that of the page context, which <paramref name="pageStyle"/> states. This is the
        /// <c>em</c>/<c>ex</c> basis for a margin box's own <c>width</c>/<c>height</c> per css-page-3 §8.
        /// </summary>
        internal static double ResolveFontSizePt(StyleDeclaration style, StyleDeclaration? pageStyle)
        {
            var inherited = string.IsNullOrEmpty(pageStyle?.FontSize) ? DefaultFontResolver.FontSize : ResolveFontSizePt(pageStyle.FontSize);
            return string.IsNullOrEmpty(style.FontSize) ? inherited : FontSizeResolver.Resolve(style.FontSize, inherited, DefaultFontResolver.FontSize);
        }

        /// <summary>
        /// Resolves a <c>font-size</c> declaration string to true PDF points for a page/margin context that
        /// has no real inheritance chain (an absolute length directly; otherwise a keyword or relative unit
        /// against the CSS initial for both the parent and root basis). Reused to derive the <c>em</c>/<c>ex</c>
        /// basis of a <c>@page</c> context's own <c>font-size</c> (issue #162).
        /// </summary>
        internal static double ResolveFontSizePt(string sizeStr) =>
            DomParser.ParseLengthToPdfPoints(sizeStr)
            ?? FontSizeResolver.Resolve(sizeStr, DefaultFontResolver.FontSize, DefaultFontResolver.FontSize);

        private static string? FirstNonEmpty(string? a, string? b) =>
            !string.IsNullOrEmpty(a) ? a : (!string.IsNullOrEmpty(b) ? b : null);

        /// <summary>
        /// The <c>color</c> of a page or page-margin box: its own, else the page context's, else the root element's, since the margin boxes inherit
        /// from the page context, which inherits from the root element (css-page-3 section 4.1 and section 5). Text, border <c>currentcolor</c> and a
        /// gradient's <c>currentcolor</c> all read it. Pass a null <paramref name="pageStyle"/> for the page box itself.
        /// </summary>
        internal static PaintColor ResolveColor(StyleDeclaration style, StyleDeclaration? pageStyle, HtmlContainerInt container, RenderContext renderContext)
        {
            var colorStr = FirstNonEmpty(style.Color, pageStyle?.Color);
            if (colorStr is not null)
                return new CssValueParser(renderContext).GetActualColor(colorStr);

            return DomUtils.GetBoxByTagName(container.Root, "html")?.ActualColor ?? PaintColor.Black;
        }

        private static PaintColor UnpackArgb(int argb) =>
            PaintColor.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        private static PaintColor? ParseColor(string value)
        {
            if (string.IsNullOrEmpty(value))
                return null;

            value = value.Trim();

            if (value.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase))
            {
                var inner = value.Substring(4, value.Length - 5);
                var parts = inner.Split(',');
                if (parts.Length >= 3 &&
                    double.TryParse(parts[0].Trim(), out var r) &&
                    double.TryParse(parts[1].Trim(), out var gg) &&
                    double.TryParse(parts[2].Trim(), out var b))
                {
                    return PaintColor.FromArgb((int)r, (int)gg, (int)b);
                }
            }

            if (value.StartsWith('#'))
            {
                try { return UnpackArgb(int.Parse(value.Substring(1), System.Globalization.NumberStyles.HexNumber)); }
                catch { }
            }

            return null;
        }

        /// <summary>The side a picture that is the whole content of a margin box stands at, by the <c>text-align</c> of the box: <c>left</c>, <c>center</c> or <c>right</c>.</summary>
        private static string ResolveTextAlign(StyleDeclaration style, StyleDeclaration? pageStyle, string boxName)
        {
            var textAlign = string.IsNullOrWhiteSpace(style.TextAlignAll)
                ? InferAlignment(boxName)
                : style.TextAlignAll.ToLowerInvariant();

            // text-align's initial/logical values (CSS Text 3 §7.1) resolve against the margin box's
            // own direction, the same as an in-flow box's - see CssLayoutEngine.ResolveHorizontalAlign.
            // match-parent (#1027) is the one exception: css-text-3 §6.2 has it resolve against the
            // *parent's* own direction rather than the box's own - a margin box has no real box-tree
            // parent to consult (see IsRtl's own doc comment), so the page context (pageStyle) is that
            // parent, the same role it already plays as this method's direction/font fallback elsewhere.
            return textAlign switch
            {
                "left" or "right" => textAlign,
                "start" => IsRtl(style, pageStyle) ? Keywords.Right : Keywords.Left,
                "end" => IsRtl(style, pageStyle) ? Keywords.Left : Keywords.Right,
                "match-parent" => IsPageRtl(pageStyle) ? Keywords.Right : Keywords.Left,
                _ => "center"
            };
        }

        /// <summary>
        /// A margin box's own resolved <c>direction</c> - falls back to the <c>@page</c> context's own
        /// declaration, then <c>ltr</c>, since margin boxes have no real inheritance chain (see
        /// <see cref="ResolveFontSizePt(StyleDeclaration,StyleDeclaration?)"/>'s own doc comment).
        /// </summary>
        private static bool IsRtl(StyleDeclaration style, StyleDeclaration? pageStyle) =>
            (FirstNonEmpty(style.Direction, pageStyle?.Direction) ?? Keywords.Ltr)
            .Equals(Keywords.Rtl, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The page context's own resolved <c>direction</c> - unlike <see cref="IsRtl"/>, never falls
        /// back to the margin box's own declaration, since <c>match-parent</c> (css-text-3 §6.2)
        /// specifically wants the *parent's* direction rather than the box's own, and the page context
        /// is a margin box's stand-in parent (see <see cref="IsRtl"/>'s own doc comment).
        /// </summary>
        private static bool IsPageRtl(StyleDeclaration? pageStyle) =>
            (FirstNonEmpty(pageStyle?.Direction, null) ?? Keywords.Ltr)
            .Equals(Keywords.Rtl, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// A margin box's resolved <c>vertical-align</c> reduced to <c>top</c>/<c>middle</c>/<c>bottom</c> (css-page-3 section 6: it behaves as for table cells). The boxes at the top and at
        /// the bottom of the left and right sides stand at that end, all others in the middle (section 6.2).
        /// </summary>
        internal static string ResolveVerticalAlign(StyleDeclaration style, string boxName) =>
            (string.IsNullOrWhiteSpace(style.VerticalAlign) ? boxName : style.VerticalAlign.ToLowerInvariant()) switch
            {
                "top" or "left-top" or "right-top" => "top",
                "bottom" or "left-bottom" or "right-bottom" => "bottom",
                _ => "middle",
            };

        /// <summary>The <c>text-align</c> of a margin box by its place (css-page-3 section 6.2): a corner box has its text toward the page.</summary>
        internal static string InferAlignment(string boxName) => boxName switch
        {
            "top-left" or "bottom-left" or "top-right-corner" or "bottom-right-corner" => Keywords.Left,
            "top-right" or "bottom-right" or "top-left-corner" or "bottom-left-corner" => Keywords.Right,
            _ => Keywords.Center,
        };
    }
}
