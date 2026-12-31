using PeachBrackets.Css;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Paint;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The page the margin boxes stand on: its sheet and margins in points, and what its counters and strings are read for.</summary>
    /// <param name="Sheet">the size of the sheet</param>
    /// <param name="Left">the left page margin</param>
    /// <param name="Top">the top page margin</param>
    /// <param name="Right">the right page margin</param>
    /// <param name="Bottom">the bottom page margin</param>
    /// <param name="Number">what <c>counter(page)</c> shows</param>
    /// <param name="Total">what <c>counter(pages)</c> shows</param>
    /// <param name="Y">where the page begins in the document, in layout units</param>
    internal readonly record struct MarginBoxPage(Size Sheet, double Left, double Top, double Right, double Bottom, int Number, int Total, double Y);

    /// <summary>The room the content of a margin box takes along its side of the page, in points: its narrowest and widest width, or its height for both.</summary>
    internal readonly record struct MarginBoxExtent(double Min, double Max);

    /// <summary>
    /// The content of the margin boxes of one page: their text laid out as the lines of a block (css-page-3 section 5.1 has a margin box be a block-level box), and the room each needs along
    /// its side of the page, which the widths and heights that are <c>auto</c> are shared out by (section 5.3.2).
    /// </summary>
    internal sealed class MarginBoxContents
    {
        // Longer than any text of a margin box on one line, in points.
        private const double LongestLine = 100_000;

        private readonly Dictionary<string, CssBox> _texts = [];
        private readonly Dictionary<string, CssImage> _pictures = [];
        private readonly Dictionary<string, MarginBoxExtent> _extents = [];

        private MarginBoxContents(StyleDeclaration? pageStyle) => PageStyle = pageStyle;

        /// <summary>The declarations of the page context with the font size and direction it inherits from the root element.</summary>
        internal StyleDeclaration? PageStyle { get; }

        /// <summary>The room each margin box needs for its content, by its name.</summary>
        internal IReadOnlyDictionary<string, MarginBoxExtent> Extents => _extents;

        /// <summary>The text of a margin box, not laid out yet; null when it has none.</summary>
        internal CssBox? TextOf(string boxName) => _texts.GetValueOrDefault(boxName);

        /// <summary>The picture that is the whole content of a margin box; null when it has other content or none.</summary>
        internal CssImage? PictureOf(string boxName) => _pictures.GetValueOrDefault(boxName);

        /// <summary>Resolves the content of every margin box of a page and measures it.</summary>
        /// <param name="g">the canvas that measures the text</param>
        /// <param name="container">the document</param>
        /// <param name="renderContext">its fonts and pictures</param>
        /// <param name="page">the page</param>
        /// <param name="margins">the margin boxes of the page</param>
        /// <param name="pageStyle">the declarations of the page context</param>
        /// <param name="imageCache">the pictures that were loaded for earlier pages</param>
        /// <param name="measureElement">measures the running element of a margin box whose content is <c>element()</c>, in the width given for a box at the left or right side</param>
        internal static async ValueTask<MarginBoxContents> For(
            Canvas g, HtmlContainerInt container, RenderContext renderContext, MarginBoxPage page, IReadOnlyList<MarginStyleRule> margins, StyleDeclaration? pageStyle,
            Dictionary<string, CssImage?> imageCache, Func<MarginStyleRule, double?, ValueTask<MarginBoxExtent?>> measureElement)
        {
            var contents = new MarginBoxContents(WithInheritedValues(pageStyle, container));
            var remPt = container.PageLengthContext?.RemPt ?? DefaultFontResolver.FontSize;

            foreach (var rule in margins)
            {
                if (MarginBoxRenderer.NameOf(rule) is not { } name || MarginBoxRenderer.ShownContentOf(rule) is not { } content) continue;

                // Across its side of the page the size of a box does not depend on what it holds: one at the left or right is as wide as the page margin, whatever its height.
                var across = MarginBoxRenderer.ApplyBoxModel(
                    MarginBoxRenderer.GetMarginBoxRect(name, page.Sheet, page.Left, page.Top, page.Right, page.Bottom, margins, contents.PageStyle, remPt), rule, contents.PageStyle, remPt,
                    MarginBoxRenderer.MarginAreaWidth(name, page.Sheet, page.Left, page.Right), MarginBoxRenderer.MarginAreaHeight(name, page.Sheet, page.Top, page.Bottom));
                var isAtTheSide = MarginBoxRenderer.IsAtTheSide(name);
                double? width = isAtTheSide ? across.Width : null;

                if (MarginBoxRenderer.TryParseElementFunction(content, out _, out _))
                {
                    if (await measureElement(rule, width) is { } extent) contents._extents[name] = extent;
                    continue;
                }

                var pictures = await MarginBoxRenderer.ResolvePicturesAmongText(content, renderContext, container, imageCache);
                if (pictures.Count == 0 && await MarginBoxRenderer.ResolveContentImage(content, renderContext, container, imageCache) is { } picture)
                {
                    contents._pictures[name] = picture;
                    contents._extents[name] = ExtentOf(picture, container, width);
                    continue;
                }

                if (MarginBoxRenderer.ResolveContent(content, page.Number, page.Total, page.Y, container, container.NamedStrings, pictures.Count > 0) is not { } text) continue;

                var box = TextBox(name, rule.Style, contents.PageStyle, container, renderContext, text, pictures);
                contents._texts[name] = box;

                contents._extents[name] = await ExtentOf(g, box, across.Size, isAtTheSide);
            }

            return contents;
        }

        /// <summary>
        /// The room the text of a margin box needs along its side of the page. Where the lines run along that side it is the length of the longest word and of the text on one line, else the
        /// extent of the lines in the size the box has across it.
        /// </summary>
        private static async ValueTask<MarginBoxExtent> ExtentOf(Canvas g, CssBox text, Size across, bool isAtTheSide)
        {
            var isVertical = text.WritingMode.Value.IsVertical();
            if (isVertical != isAtTheSide)
            {
                var extent = await LayOut(g, text, new Rect(0, 0, across.Width, across.Height));
                return new MarginBoxExtent(extent, extent);
            }

            if (isVertical)
            {
                await LayOut(g, text, new Rect(0, 0, across.Width, 1));
                var narrowest = LengthOfTheLines(text);
                await LayOut(g, text, new Rect(0, 0, across.Width, LongestLine));
                return new MarginBoxExtent(narrowest, LengthOfTheLines(text));
            }

            await CssLayoutEngine.MeasureWords(text, g);
            text.GetMinMaxWidth(g, out var min, out var max);
            return new MarginBoxExtent(min, max);
        }

        /// <summary>The length of the longest of the lines of a vertical text, from the first to the last of its characters.</summary>
        private static double LengthOfTheLines(CssBox text)
        {
            var longest = 0d;
            foreach (var line in text.LineBoxes)
            {
                if (line.Words.Count > 0) longest = Math.Max(longest, line.Words.Max(static word => word.Bottom) - line.Words.Min(static word => word.Top));
            }

            return longest;
        }

        /// <summary>
        /// Lays the text of a margin box out in <paramref name="content"/> and moves it to where <paramref name="verticalAlign"/> has it there (<c>top</c>, <c>middle</c> or <c>bottom</c>),
        /// which is along the lines' own block axis for vertical text. Lines that take more room than there is begin at the start of the box, so the first of them is the one that is read.
        /// </summary>
        internal static async ValueTask Place(Canvas g, CssBox text, Rect content, string verticalAlign)
        {
            var extent = await LayOut(g, text, content);
            var mode = text.WritingMode.Value;
            var spare = Math.Max(0, (mode.IsVertical() ? content.Width : content.Height) - extent);
            var fromTheStart = verticalAlign switch { "top" => 0, "bottom" => spare, _ => spare / 2 };

            if (!mode.IsVertical()) text.OffsetTop(fromTheStart);
            else text.OffsetLeft(mode == WritingMode.VerticalRl ? content.Width - extent - fromTheStart : fromTheStart);
        }

        /// <summary>
        /// Lays the text of a margin box out in <paramref name="content"/>, whose size across the lines says nothing about them, and gives the extent the lines have there. One unit is a point
        /// here, whatever a layout unit of the document is on this page: a document made smaller to fit its page leaves its margin boxes as they are.
        /// </summary>
        private static async ValueTask<double> LayOut(Canvas g, CssBox text, Rect content)
        {
            var page = text.ParentBox!;
            page.Location = new PaintPoint(content.X, content.Y);
            page.Size = new Size(content.Width, content.Height);
            text.Location = page.Location;
            text.ActualBottom = text.Location.Y;
            if (text.WritingMode.Value.IsVertical())
                CssUtils.SetPropertyValue(new CssValueParser(text.HtmlContainer!.RenderContext!), text, PropertyNames.Height, string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, content.Height)}pt"));

            RunningElementLayout.ResetRectanglesRecursively(text);

            await RunningElementLayout.LayOutOnItsOwn(g, text, text.HtmlContainer!);
            return text.WritingMode.Value.IsVertical() ? text.ActualRight - text.Location.X : text.ActualBottom - text.Location.Y;
        }

        /// <summary>Draws the text of a margin box where <see cref="Place"/> put it.</summary>
        internal static void Paint(Canvas canvas, CssBox text, double layoutUnitsPerPoint)
        {
            var isScaled = Math.Abs(layoutUnitsPerPoint - 1) > 1e-9;
            if (isScaled) canvas.PushTransform(Matrix3x2.CreateScale((float)layoutUnitsPerPoint));

            new FragmentPainter(text.HtmlContainer!) { SuppressTagging = true }.PaintDetached(canvas, MarginBoxContentFragmentBuilder.Build(text));

            if (isScaled) canvas.PopTransform();
        }

        /// <summary>
        /// The block that holds the text of a margin box. It inherits from the page context, and that from the root element (css-page-3 section 4.1); of the declarations of the margin box it
        /// takes those a text is drawn with, for the box around it is drawn from the rule.
        /// </summary>
        internal static CssBox TextBox(
            string boxName, StyleDeclaration style, StyleDeclaration? pageStyle, HtmlContainerInt container, RenderContext renderContext, string text, IReadOnlyList<CssImage> pictures)
        {
            var parser = new CssValueParser(renderContext);
            var root = new CssBox(null, null) { HtmlContainer = container };
            if (container.Root is { } document && DomUtils.GetBoxByTagName(document, "html") is { } html) root.InheritStyle(html);

            // The running heads of a vertical book are horizontal lines, unless its @page rule or the margin box says otherwise.
            CssUtils.SetPropertyValue(parser, root, PropertyNames.WritingMode, Keywords.HorizontalTb);

            var page = Block(root);
            if (pageStyle is not null) DomParser.ApplyTextDeclarations(parser, page, pageStyle);

            var box = Block(page);
            CssUtils.SetPropertyValue(parser, box, PropertyNames.TextAlignAll, MarginBoxRenderer.InferAlignment(boxName));
            DomParser.ApplyTextDeclarations(parser, box, style);

            var next = 0;
            var start = 0;
            for (var i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != MarginBoxRenderer.PictureCharacter) continue;

                if (i > start) Part().Text = text[start..i];
                if (i < text.Length && next < pictures.Count) Part().ContentImage = pictures[next++];
                start = i + 1;
            }

            CssBidiParagraphResolver.ResolveParagraph(box);
            foreach (var part in box.Boxes)
                if (part.Text is not null) part.ParseToWords();

            return box;

            CssBox Part()
            {
                var part = new CssBox(box, null);
                part.InheritStyle();
                return part;
            }

            static CssBox Block(CssBox parent)
            {
                var block = new CssBox(parent, null);
                block.InheritStyle();
                block.Display = CssProperty<DisplayMode>.FromValue(Keywords.Block, DisplayMode.Block);
                return block;
            }
        }

        /// <summary>
        /// The declarations of the page context, with the size of its font in points and the direction of its text: what it does not declare it inherits from the root element.
        /// </summary>
        private static StyleDeclaration? WithInheritedValues(StyleDeclaration? pageStyle, HtmlContainerInt container)
        {
            if (container.Root is not { } root || DomUtils.GetBoxByTagName(root, "html") is not { } html) return pageStyle;

            var style = new StyleDeclaration(new StylesheetParser());
            if (pageStyle is not null)
            {
                foreach (var declaration in pageStyle) style.SetProperty(declaration);
            }

            var inherited = html.ActualFont.Size;
            var size = string.IsNullOrEmpty(pageStyle?.FontSize) ? inherited : FontSizeResolver.Resolve(pageStyle.FontSize, inherited, inherited);
            style.FontSize = string.Create(CultureInfo.InvariantCulture, $"{size}pt");
            if (string.IsNullOrEmpty(style.Direction)) style.Direction = html.Direction.Value == DirectionMode.Rtl ? Keywords.Rtl : Keywords.Ltr;

            return style;
        }

        private static MarginBoxExtent ExtentOf(CssImage picture, HtmlContainerInt container, double? availableWidth)
        {
            if (picture is not CssImage.Url || container.Root is not { } root) return default;

            var size = MarginBoxRenderer.NaturalSizeOf(picture, root);
            var extent = availableWidth is null ? size.Width : size.Height;
            return new MarginBoxExtent(extent, extent);
        }
    }
}
