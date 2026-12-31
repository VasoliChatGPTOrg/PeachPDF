using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Parse
{
    // The attributes of HTML that mean a style (HTML Standard section 15, "presentational hints"). Each means it on the elements the standard, and the browsers beyond it, name, and is
    // nothing but an attribute on any other: a paragraph with a width and a height, which converters write by the thousand, is as wide as its container.
    internal sealed partial class DomParser
    {
        /// <summary>The deprecated <c>border</c> attribute always resolves to a solid border style.</summary>
        private static readonly CssProperty<LineStyle> SolidBorderStyle = CssProperty<LineStyle>.FromValue(Keywords.Solid, LineStyle.Solid);

        private static readonly CssProperty<LineStyle> HiddenBorderStyle = CssProperty<LineStyle>.FromValue(Keywords.Hidden, LineStyle.Hidden);

        private static FrozenSet<string> Tags(params string[] names) => names.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        /// <summary>The elements that <c>align</c> places in or beside the line, instead of the text in them.</summary>
        private static readonly FrozenSet<string> _embeddedTags = Tags("img", "iframe", "object", "embed");

        private static readonly FrozenSet<string> _rowGroupAndCellTags = Tags("thead", "tbody", "tfoot", "tr", "td", "th");

        private static readonly FrozenSet<string> _widthTags = Tags("hr", "table", "colgroup", "col", "td", "th", "img", "video", "iframe", "object", "embed", "marquee");

        private static readonly FrozenSet<string> _heightTags =
            Tags("table", "colgroup", "col", "thead", "tbody", "tfoot", "tr", "td", "th", "img", "video", "iframe", "object", "embed", "marquee");

        private static readonly FrozenSet<string> _backgroundTags = Tags("body", "table", "colgroup", "col", "thead", "tbody", "tfoot", "tr", "td", "th", "marquee");

        /// <summary>The elements that <c>hspace</c> and <c>vspace</c> give margins.</summary>
        private static readonly FrozenSet<string> _spacedTags = Tags("img", "object", "embed", "marquee");

        /// <summary>
        /// Writes the styles the attributes of <paramref name="tag"/> mean into <paramref name="box"/>. They stand between the rules of the user agent and those of the author, so any author
        /// declaration wins over them.
        /// </summary>
        /// <param name="tag">The source element whose attributes are translated.</param>
        /// <param name="box">The box receiving the translated presentational values.</param>
        /// <param name="valueParser">Used to resolve <c>face</c> against installed font families via <see cref="CssValueParser.GetFontFamilyByName"/>.</param>
        private static void TranslateAttributes(HtmlTag tag, StyleCarrier box, CssValueParser valueParser)
        {
            CenterTableInLegacyCenteredParent(tag, box);
            StopTableInheritingLegacyTextAlign(tag, box);
            TranslateTableRulesOfParts(tag, box);
            TranslateLinkColor(tag, box, valueParser);

            if (!tag.HasAttributes()) return;

            if (box.InForeignContent)
            {
                // HTML's presentational attributes (color, face, size, bgcolor, width...) are not MathML's: Core 2.1.5 maps only its own, and the deprecated
                // MathML 3 ones (color, fontfamily, background...) to nothing.
                if (IsInsideMath(box)) TranslateMathAttributes(tag, box, valueParser);
                else TranslateSvgAttributes(tag, box, valueParser);
                return;
            }

            if (tag.Name.Equals("body", StringComparison.OrdinalIgnoreCase)) TranslateBodyMargins(tag, box);
            if (tag.Name.Equals("svg", StringComparison.OrdinalIgnoreCase))
            {
                TranslateSvgAttributes(tag, box, valueParser);
                return;
            }

            if (Is(tag, HtmlConstants.Table) && TableLineColor(tag, valueParser) is { } lineColor)
                box.BorderLeftColor = box.BorderTopColor = box.BorderRightColor = box.BorderBottomColor = lineColor;

            foreach (var (attribute, value) in tag.Attributes!)
            {
                switch (attribute.ToLowerInvariant())
                {
                    case HtmlConstants.Align:
                        TranslateAlign(tag, box, value.ToLowerInvariant());
                        break;
                    case HtmlConstants.Clear when Is(tag, "br"):
                        TranslateBrClear(box, valueParser, value);
                        break;
                    case HtmlConstants.Background when _backgroundTags.Contains(tag.Name) && value.Trim() is { Length: > 0 } address:
                        box.BackgroundImages = [new CssImage.Url(address)];
                        break;
                    case HtmlConstants.Bgcolor when _backgroundTags.Contains(tag.Name) && LegacyColor(value, valueParser) is { } color:
                        box.BackgroundColor = color;
                        break;
                    case HtmlConstants.Border when Is(tag, HtmlConstants.Table):
                        TranslateTableBorder(tag, box, value);
                        break;
                    case HtmlConstants.Border when Is(tag, HtmlConstants.Img) || Is(tag, "object") || IsImageButton(tag):
                        TranslateImageBorder(box, value);
                        break;
                    case "frameborder" when Is(tag, "iframe") && ParseLeadingInteger(value) == 0:
                        box.BorderLeftWidth = box.BorderTopWidth = box.BorderRightWidth = box.BorderBottomWidth = Pixels(0);
                        break;
                    // A table's cellpadding and border reach its cells through TranslateTableCellAttributes,
                    // from each cell's own cascade.
                    case HtmlConstants.Cellspacing when Is(tag, HtmlConstants.Table) && HtmlIntegerParser.TryParseNonNegative(value, out var spacing):
                        box.BorderSpacing = Pixels(spacing);
                        break;
                    case HtmlConstants.Color when (Is(tag, HtmlConstants.Font) || Is(tag, HtmlConstants.Hr)) && LegacyColor(value, valueParser) is { } color:
                        box.Color = color;
                        break;
                    case "text" when Is(tag, "body") && LegacyColor(value, valueParser) is { } color:
                        box.Color = color;
                        break;
                    case HtmlConstants.Face when Is(tag, HtmlConstants.Font) && value.Trim().Length > 0:
                        TranslateFace(box, valueParser, value);
                        break;
                    case "frame" when Is(tag, HtmlConstants.Table):
                        TranslateTableFrame(tag, box, value);
                        break;
                    case "rules" when Is(tag, HtmlConstants.Table):
                        TranslateTableRules(tag, box, value);
                        break;
                    case HtmlConstants.Height when IsCanvas(tag):
                        // A canvas's attribute is the size of its bitmap, a whole number of pixels read by the rules for non-negative integers; there is no length or
                        // percentage in it, and one that cannot be read leaves the box its default intrinsic size.
                        if (HtmlIntegerParser.TryParseNonNegative(value, out var canvasHeight) && canvasHeight <= int.MaxValue) box.Height = Pixels(canvasHeight);
                        break;
                    case HtmlConstants.Height when IsAmong(_heightTags, tag) && Dimension(value, aboveZero: IsCell(tag)) is { } height:
                        box.Height = height;
                        break;
                    case HtmlConstants.Hspace when IsAmong(_spacedTags, tag) && Dimension(value) is { } space:
                        SetHorizontalMargins(box, space, space);
                        break;
                    case HtmlConstants.Vspace when IsAmong(_spacedTags, tag) && Dimension(value) is { } space:
                        SetVerticalMargins(box, space);
                        break;
                    case HtmlConstants.Nowrap when IsCell(tag):
                        // HTML Standard 15.3.8: in quirks mode a td or th with a nowrap attribute and a width attribute that is a length (not a
                        // percentage) wraps as usual: its width, not its content, decides how wide it is.
                        box.TextWrapMode = IsQuirksCellWithLengthWidth(tag, box)
                            ? CssProperty<TextWrapMode>.FromValue(Keywords.Wrap, TextWrapMode.Wrap)
                            : CssProperty<TextWrapMode>.FromValue(Keywords.Nowrap, TextWrapMode.NoWrap);
                        break;
                    case "wrap" when Is(tag, "pre"):
                        box.TextWrapMode = CssProperty<TextWrapMode>.FromValue(Keywords.Wrap, TextWrapMode.Wrap);
                        break;
                    case HtmlConstants.Size when Is(tag, HtmlConstants.Hr):
                        TranslateHrSize(tag, box, value);
                        break;
                    case HtmlConstants.Size when Is(tag, HtmlConstants.Font) && LegacyFontSize(value) is { } size:
                        CssUtils.SetPropertyValue(valueParser, box, "font-size", size);
                        break;
                    case HtmlConstants.Type:
                        TranslateListType(tag, box, value);
                        break;
                    case HtmlConstants.Valign when _rowGroupAndCellTags.Contains(tag.Name) || Is(tag, HtmlConstants.Img):
                        TranslateValign(box, value.ToLowerInvariant());
                        break;
                    case HtmlConstants.Width when IsCanvas(tag):
                        if (HtmlIntegerParser.TryParseNonNegative(value, out var canvasWidth) && canvasWidth <= int.MaxValue) box.Width = Pixels(canvasWidth);
                        break;
                    case HtmlConstants.Width when IsAmong(_widthTags, tag) && Dimension(value, aboveZero: IsCell(tag) || Is(tag, HtmlConstants.Table)) is { } width:
                        box.Width = width;
                        break;
                }
            }
        }

        private static bool Is(HtmlTag tag, string name) => tag.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

        /// <summary>An <c>input</c> that is an image has the attributes of one; any other has none of them.</summary>
        private static bool IsImageButton(HtmlTag tag) => Is(tag, "input") && string.Equals(tag.TryGetAttribute("type"), "image", StringComparison.OrdinalIgnoreCase);

        /// <summary>Whether <paramref name="tag"/> is one of the elements, or an image button where images are among them.</summary>
        private static bool IsAmong(FrozenSet<string> tags, HtmlTag tag) => tags.Contains(tag.Name) || (IsImageButton(tag) && tags.Contains("img"));

        private static bool IsCanvas(HtmlTag tag) => Is(tag, "canvas");

        private static bool IsCell(HtmlTag tag) => Is(tag, HtmlConstants.Td) || Is(tag, HtmlConstants.Th);

        private static string Pixels(long number) => string.Create(CultureInfo.InvariantCulture, $"{number}px");

        /// <summary>
        /// The rules for parsing dimension values (HTML Standard section 2.3.4.4), as a CSS length: the number the text begins with, in pixels, or of a percent sign after it. Anything else
        /// after the number is passed over, so <c>5em</c> is five pixels. Null for a text that does not begin with a digit, for a share (<c>2*</c>), and for a zero where zero is no value.
        /// </summary>
        private static string? Dimension(string text, bool aboveZero = false)
        {
            var value = text.AsSpan().TrimStart(" \t\n\f\r");
            var end = 0;
            while (end < value.Length && char.IsAsciiDigit(value[end])) end++;
            if (end == 0) return null;

            if (end + 1 < value.Length && value[end] == '.' && char.IsAsciiDigit(value[end + 1]))
            {
                end++;
                while (end < value.Length && char.IsAsciiDigit(value[end])) end++;
            }

            if (end < value.Length && value[end] == '*') return null;
            if (aboveZero && !value[..end].ContainsAnyInRange('1', '9')) return null;

            return string.Concat(value[..end], end < value.Length && value[end] == '%' ? "%" : "px");
        }

        /// <summary>
        /// The rules for parsing a legacy colour value (HTML Standard section 2.3.6): the names and <c>#rgb</c> of CSS, and any other text as hexadecimal digits, in which whatever is not
        /// one is a zero. Null for no text and for <c>transparent</c>.
        /// </summary>
        private static string? LegacyColor(string text, CssValueParser valueParser)
        {
            var value = text.Trim(' ', '\t', '\n', '\f', '\r').ToLowerInvariant();
            if (value.Length == 0 || value == "transparent") return null;
            if (value != "currentcolor" && !value.AsSpan().ContainsAnyExceptInRange('a', 'z') && valueParser.IsColorValid(value)) return value;
            if (value.Length == 4 && value[0] == '#' && IsHexadecimal(value.AsSpan(1))) return value;

            var digits = new System.Text.StringBuilder(value.Length);
            foreach (var rune in value.EnumerateRunes()) digits.Append(rune.IsBmp ? rune.ToString() : "00");
            if (digits.Length > 128) digits.Length = 128;
            if (digits[0] == '#') digits.Remove(0, 1);
            for (var i = 0; i < digits.Length; i++)
            {
                if (!char.IsAsciiHexDigit(digits[i])) digits[i] = '0';
            }

            while (digits.Length == 0 || digits.Length % 3 != 0) digits.Append('0');

            var all = digits.ToString();
            var length = all.Length / 3;
            var skipped = Math.Max(0, length - 8);
            while (length - skipped > 2 && all[skipped] == '0' && all[length + skipped] == '0' && all[2 * length + skipped] == '0') skipped++;

            return "#" + Component(0) + Component(1) + Component(2);

            string Component(int index) => all.Substring(index * length + skipped, Math.Min(2, length - skipped)).PadLeft(2, '0');

            static bool IsHexadecimal(ReadOnlySpan<char> text)
            {
                foreach (var c in text)
                {
                    if (!char.IsAsciiHexDigit(c)) return false;
                }

                return true;
            }
        }

        /// <summary>
        /// The rules for parsing a legacy font size (HTML Standard section 15.3.4): one to seven, or so many steps from three. Null for a text without a number.
        /// </summary>
        private static string? LegacyFontSize(string text)
        {
            var value = text.AsSpan().TrimStart(" \t\n\f\r");
            if (value.IsEmpty) return null;

            var digit = value[0] is '+' or '-' ? 1 : 0;
            if (digit >= value.Length || !char.IsAsciiDigit(value[digit])) return null;

            var number = ParseLeadingInteger(text);
            return Math.Clamp(digit == 0 ? number : 3 + number, 1, 7) switch
            {
                1 => "x-small",
                2 => "small",
                3 => "medium",
                4 => "large",
                5 => "x-large",
                6 => "xx-large",
                _ => "xxx-large"
            };
        }

        /// <summary>The attributes of inline SVG that are properties of its box: its size, and <c>color</c>, which <c>currentColor</c> refers to.</summary>
        private static void TranslateSvgAttributes(HtmlTag tag, StyleCarrier box, CssValueParser valueParser)
        {
            foreach (var (attribute, value) in tag.Attributes!)
            {
                switch (attribute.ToLowerInvariant())
                {
                    case HtmlConstants.Color when valueParser.IsColorValid(value.Trim()):
                        box.Color = value.Trim().ToLowerInvariant();
                        break;
                    case HtmlConstants.Height when SvgLength(value) is { } height:
                        box.Height = height;
                        break;
                    case HtmlConstants.Width when SvgLength(value) is { } width:
                        box.Width = width;
                        break;
                }
            }
        }

        /// <summary>The margins of the page in the attributes of <c>body</c>: the first of the two that is there, for both sides (HTML Standard section 15.3.2).</summary>
        private static void TranslateBodyMargins(HtmlTag tag, StyleCarrier box)
        {
            if (HtmlIntegerParser.TryParseNonNegative(tag.TryGetAttribute("marginheight") ?? tag.TryGetAttribute("topmargin"), out var vertical)) SetVerticalMargins(box, Pixels(vertical));
            if (HtmlIntegerParser.TryParseNonNegative(tag.TryGetAttribute("marginwidth") ?? tag.TryGetAttribute("leftmargin"), out var horizontal))
                SetHorizontalMargins(box, Pixels(horizontal), Pixels(horizontal));
        }

        /// <summary>The <c>link</c> attribute of <c>body</c> is the colour of the links in it (HTML Standard section 15.3.4).</summary>
        private static void TranslateLinkColor(HtmlTag tag, StyleCarrier box, CssValueParser valueParser)
        {
            if (!Is(tag, "a") || !tag.HasAttribute("href")) return;

            for (var ancestor = box.ParentCarrier; ancestor is not null; ancestor = ancestor.ParentCarrier)
            {
                if (ancestor.ElementTag is not { } body || !Is(body, "body")) continue;

                if (body.TryGetAttribute("link") is { } link && LegacyColor(link, valueParser) is { } color) box.Color = color;
                return;
            }
        }

        /// <summary>
        /// Maps the <c>type</c> attribute of <c>ol</c>, <c>ul</c> and <c>li</c> to <c>list-style-type</c>
        /// (HTML Standard rendering, Lists): <c>1</c>/<c>a</c>/<c>A</c>/<c>i</c>/<c>I</c> on <c>ol</c> and <c>li</c>
        /// (case-sensitive), <c>disc</c>/<c>circle</c>/<c>square</c> on <c>ul</c> and <c>li</c> (ASCII case-insensitive).
        /// An unrecognized value leaves the box alone.
        /// </summary>
        private static void TranslateListType(HtmlTag tag, StyleCarrier box, string value)
        {
            var isOl = tag.Name.Equals("ol", StringComparison.OrdinalIgnoreCase);
            var isUl = tag.Name.Equals("ul", StringComparison.OrdinalIgnoreCase);
            var isLi = tag.Name.Equals(HtmlConstants.Li, StringComparison.OrdinalIgnoreCase);
            if (!isOl && !isUl && !isLi) return;

            if (isOl || isLi)
            {
                var numbering = value switch
                {
                    "1" => "decimal",
                    "a" => "lower-alpha",
                    "A" => "upper-alpha",
                    "i" => "lower-roman",
                    "I" => "upper-roman",
                    _ => null
                };
                if (numbering is not null)
                {
                    box.ListStyleType = numbering;
                    return;
                }
            }

            if (isUl || isLi)
            {
                foreach (var bullet in new[] { "disc", "circle", "square" })
                {
                    if (value.Equals(bullet, StringComparison.OrdinalIgnoreCase))
                    {
                        box.ListStyleType = bullet;
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// Translates the <c>align</c> attribute, which is about the place of an <c>img</c> or of another embedded object, of an <c>hr</c> and of a <c>table</c>, about the side of a
        /// <c>caption</c>, and about the text in any other element.
        /// </summary>
        /// <param name="tag">the element</param>
        /// <param name="box">its style</param>
        /// <param name="value">the value in small letters; one with a space around it is none of the keywords</param>
        private static void TranslateAlign(HtmlTag tag, StyleCarrier box, string value)
        {
            if (IsAmong(_embeddedTags, tag))
                TranslateImgAlign(box, value);
            else if (Is(tag, HtmlConstants.Hr))
                TranslateHrAlign(box, value);
            else if (Is(tag, HtmlConstants.Table))
                TranslateTableAlign(box, value);
            else if (Is(tag, HtmlConstants.Caption))
            {
                if (value == HtmlConstants.Bottom) box.CaptionSide = CssProperty<CaptionSideMode>.FromValue(Keywords.Bottom, CaptionSideMode.Bottom);
            }
            else if (value is HtmlConstants.Left or HtmlConstants.Right or HtmlConstants.Center or HtmlConstants.Justify or HtmlConstants.Middle
                || (value == "absmiddle" && _rowGroupAndCellTags.Contains(tag.Name)))
            {
                box.TextAlignAll = CssProperty<HorizontalAlignment>.FromCssText(
                    value is HtmlConstants.Middle or "absmiddle" ? HtmlConstants.Center : value, Map.HorizontalAlignments, HorizontalAlignment.Start);
            }
        }

        /// <summary>
        /// Translates <c>&lt;hr align&gt;</c>: the HTML Standard maps it to <b>margins</b>, not
        /// <c>text-align</c> - a rule has no inline content for <c>text-align</c> to act on. <c>left</c> is
        /// <c>margin-left: 0; margin-right: auto</c>, <c>right</c> the mirror, and <c>center</c> both
        /// <c>auto</c>.
        /// </summary>
        /// <remarks>
        /// The match is on the exact value, ASCII case-insensitively, with no trimming - <c>" right "</c> does
        /// not match, in the specification or in Blink. Anything else maps to nothing at all, which leaves the
        /// UA sheet's own <c>margin-inline: auto</c> to centre the rule. Physical, not logical: <c>left</c> is the
        /// left in an <c>rtl</c> block too.
        /// </remarks>
        private static void TranslateHrAlign(StyleCarrier box, string value)
        {
            string left, right;

            if (value.Equals(HtmlConstants.Left, StringComparison.OrdinalIgnoreCase))
                (left, right) = ("0", Keywords.Auto);
            else if (value.Equals(HtmlConstants.Right, StringComparison.OrdinalIgnoreCase))
                (left, right) = (Keywords.Auto, "0");
            else if (value.Equals(HtmlConstants.Center, StringComparison.OrdinalIgnoreCase))
                (left, right) = (Keywords.Auto, Keywords.Auto);
            else
                return;

            SetHorizontalMargins(box, left, right);
        }

        /// <summary>
        /// Translates <c>&lt;table align&gt;</c>: the HTML Standard maps it to the table's own placement, never to
        /// <c>text-align</c> - <c>left</c> and <c>right</c> are <c>float: left</c> and <c>float: right</c>, and
        /// <c>center</c> is <c>margin-left: auto; margin-right: auto</c>. The match is on the exact value, ASCII
        /// case-insensitively, with no trimming. The table's own <c>text-align</c> is reset to <c>start</c>, so the text of
        /// its cells is not aligned by the attribute.
        /// </summary>
        /// <remarks>
        /// The reset also stops a <c>text-align</c> the table would inherit from a <c>&lt;td align="center"&gt;</c> or a
        /// <c>&lt;center&gt;</c> around it, which a browser never passes into a table (its legacy alignment is
        /// <c>-webkit-center</c>, which a table does not inherit). Nothing here records whether an inherited
        /// <c>text-align</c> came from such an attribute or from CSS, so a CSS <c>text-align: center</c> on the parent
        /// is reset too, as it always was for a table with an <c>align</c> attribute.
        /// </remarks>
        private static void TranslateTableAlign(StyleCarrier box, string value)
        {
            if (value.Equals(HtmlConstants.Left, StringComparison.OrdinalIgnoreCase))
                box.Float = CssProperty<Floating>.FromValue(Keywords.Left, Floating.Left);
            else if (value.Equals(HtmlConstants.Right, StringComparison.OrdinalIgnoreCase))
                box.Float = CssProperty<Floating>.FromValue(Keywords.Right, Floating.Right);
            else if (value.Equals(HtmlConstants.Center, StringComparison.OrdinalIgnoreCase))
                SetHorizontalMargins(box, Keywords.Auto, Keywords.Auto);
            else
                return;

            box.TextAlignAll = CssProperty<HorizontalAlignment>.FromCssText(Keywords.Start, Map.HorizontalAlignments, HorizontalAlignment.Start);
        }

        private static void SetHorizontalMargins(StyleCarrier box, string left, string right)
        {
            box.MarginLeft = CssKeywordOrValueParser.FromCssText<AutoKeyword, LengthOrCalc>(
                left, Map.AutoKeywords, CssValueParser.TryParseLengthOrCalc, AutoKeyword.Auto);
            box.MarginRight = CssKeywordOrValueParser.FromCssText<AutoKeyword, LengthOrCalc>(
                right, Map.AutoKeywords, CssValueParser.TryParseLengthOrCalc, AutoKeyword.Auto);
        }

        /// <summary>Builds a purely-keyword <c>vertical-align</c> value - the shape every presentational
        /// attribute translation needs, since none of them ever produce a length/percentage.</summary>
        private static CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>> VerticalAlignKeyword(
            string cssText, VerticalAlignment keyword) =>
            CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>>.FromValue(
                cssText, new CssKeywordOrValue<VerticalAlignment, LengthOrCalc>(keyword, null));

        private static void SetVerticalMargins(StyleCarrier box, string margin)
        {
            box.MarginTop = box.MarginBottom = CssKeywordOrValueParser.FromCssText<AutoKeyword, LengthOrCalc>(
                margin, Map.AutoKeywords, CssValueParser.TryParseLengthOrCalc, AutoKeyword.Auto);
        }

        private static void TranslateImgAlign(StyleCarrier box, string value)
        {
            switch (value)
            {
                case HtmlConstants.Left:
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.Top, VerticalAlignment.Top);
                    box.Float = CssProperty<Floating>.FromValue(Keywords.Left, Floating.Left);
                    break;
                case HtmlConstants.Right:
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.Top, VerticalAlignment.Top);
                    box.Float = CssProperty<Floating>.FromValue(Keywords.Right, Floating.Right);
                    break;
                case HtmlConstants.Bottom or "baseline":
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.Baseline, VerticalAlignment.Baseline);
                    break;
                case HtmlConstants.Middle or HtmlConstants.Center:
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.PeachBaselineMiddle, VerticalAlignment.PeachBaselineMiddle);
                    break;
                case "absmiddle" or "abscenter":
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.Middle, VerticalAlignment.Middle);
                    break;
                case HtmlConstants.Top:
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.Top, VerticalAlignment.Top);
                    break;
                case "texttop":
                    box.VerticalAlign = VerticalAlignKeyword(Keywords.TextTop, VerticalAlignment.TextTop);
                    break;
            }
        }

        /// <summary>
        /// The <c>valign</c> attribute of a row, a row group or a cell. An unrecognized value leaves the box's already-cascaded <c>vertical-align</c> alone (issue #642).
        /// </summary>
        private static void TranslateValign(StyleCarrier box, string value)
        {
            if (value is HtmlConstants.Top or HtmlConstants.Middle or HtmlConstants.Bottom or "baseline")
                box.VerticalAlign = CssKeywordOrValueParser.FromCssText<VerticalAlignment, LengthOrCalc>(
                    value, Map.VerticalAlignments, CssValueParser.TryParseLengthOrCalc, VerticalAlignment.Baseline);
        }

        /// <summary>The <c>border</c> attribute of an image: a solid border of so many pixels, and nothing for a value that is no number.</summary>
        private static void TranslateImageBorder(StyleCarrier box, string value)
        {
            if (!HtmlIntegerParser.TryParseNonNegative(value, out var width)) return;

            box.BorderLeftWidth = box.BorderTopWidth = box.BorderRightWidth = box.BorderBottomWidth = Pixels(width);
            if (width > 0) box.BorderLeftStyle = box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = SolidBorderStyle;
        }

        /// <summary>
        /// Translates the legacy <c>face</c> attribute (e.g. <c>&lt;font face="Arial, sans-serif"&gt;</c>)
        /// into the same <see cref="StyleCarrier.FontFamily"/>/<see cref="StyleCarrier.FontFamilyList"/> multi-field
        /// write the CSS <c>font-family</c> property's own custom setter performs, resolving against
        /// installed fonts via <see cref="CssValueParser.GetFontFamilyByName"/>.
        /// </summary>
        private static void TranslateFace(StyleCarrier box, CssValueParser valueParser, string value)
        {
            box.FontFamily = valueParser.GetFontFamilyByName(value);
            box.FontFamilyList = value;
        }

        /// <summary>
        /// Translates <c>&lt;hr size&gt;</c>. The attribute is the rule's <i>total</i> height, and the rule
        /// already has a 1px border top and bottom, so a size above 1 is <c>height: size - 2px</c>; at 1 or
        /// below it drops the bottom border instead (<c>border-bottom-width: 0</c>), leaving the single 1px
        /// line that "hairline rule" legacy markup means by it.
        /// </summary>
        /// <remarks>
        /// Parsed the way Blink's <c>HTMLHRElement</c> does (a leading integer: optional whitespace, a sign,
        /// then digits, with trailing text ignored), so <c>"3px"</c>, <c>" 3"</c> and <c>"3.7"</c> are all 3.
        /// Anything with no leading integer is 0 and so behaves like <c>size=1</c> - measured in Chrome for
        /// <c>abc</c>, the empty string and a valueless attribute. The HTML Standard would treat an invalid
        /// value as "no hint"; a document authored against a browser sees the Chrome behaviour, which is what
        /// is reproduced here.
        /// </remarks>
        private static void TranslateHrSize(HtmlTag tag, StyleCarrier box, string value)
        {
            var size = ParseLeadingInteger(value);

            if (size > 1)
                box.Height = string.Format(NumberFormatInfo.InvariantInfo, "{0}px", size - 2);
            else
                box.BorderBottomWidth = "0";
        }

        /// <summary>
        /// The integer a string starts with: leading ASCII white space, an optional sign, then digits, with
        /// anything after them ignored; 0 when there are none. Saturates rather than overflowing.
        /// </summary>
        private static long ParseLeadingInteger(string value)
        {
            var i = 0;
            while (i < value.Length && value[i] is ' ' or '\t' or '\n' or '\f' or '\r') i++;

            var negative = false;
            if (i < value.Length && value[i] is '+' or '-')
            {
                negative = value[i] == '-';
                i++;
            }

            long result = 0;
            while (i < value.Length && value[i] is >= '0' and <= '9')
            {
                result = Math.Min(result * 10 + (value[i] - '0'), int.MaxValue);
                i++;
            }

            return negative ? -result : result;
        }

        /// <summary>The kinds of lines the <c>rules</c> attribute of a table asks for, or null when it is absent or none of them (HTML Standard section 15.3.8).</summary>
        private static string? RulesOf(HtmlTag table) =>
            table.TryGetAttribute("rules")?.ToLowerInvariant() is { } rules && rules is "none" or "groups" or "rows" or "cols" or "all" ? rules : null;

        private static bool HasFrame(HtmlTag table) =>
            table.TryGetAttribute("frame")?.ToLowerInvariant() is "void" or "above" or "below" or "hsides" or "lhs" or "rhs" or "vsides" or "box" or "border";

        /// <summary>
        /// The colour the attributes of a table give its lines: that of <c>bordercolor</c>, else black where <c>rules</c> or <c>frame</c> says which lines there are, else null, which leaves
        /// the grey of the user agent's own rule for tables.
        /// </summary>
        private static string? TableLineColor(HtmlTag table, CssValueParser valueParser) =>
            (table.TryGetAttribute(HtmlConstants.Bordercolor) is { } color ? LegacyColor(color, valueParser) : null) ?? (RulesOf(table) is not null || HasFrame(table) ? "black" : null);

        /// <summary>The width the <c>border</c> attribute states for the edge of a table, 1 where it is there without a number; zero when it is absent.</summary>
        private static uint TableBorderWidth(HtmlTag table) =>
            table.TryGetAttribute(HtmlConstants.Border) is not { } border ? 0 : HtmlIntegerParser.TryParseNonNegative(border, out var width) ? width : 1;

        /// <summary>
        /// The <c>border</c> attribute of a table: a border of that width around it. The lines around its cells come from each cell's own cascade
        /// (<see cref="TranslateTableCellAttributes"/>). <c>frame</c> says which of the sides are drawn.
        /// </summary>
        private static void TranslateTableBorder(HtmlTag tag, StyleCarrier box, string value)
        {
            var width = TableBorderWidth(tag);
            box.BorderLeftWidth = box.BorderTopWidth = box.BorderRightWidth = box.BorderBottomWidth = Pixels(width);
            if (width > 0 && !HasFrame(tag)) box.BorderLeftStyle = box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = SolidBorderStyle;
        }

        /// <summary>The <c>frame</c> attribute of a table: the sides that have a border, which is one pixel wide unless <c>border</c> states a width.</summary>
        private static void TranslateTableFrame(HtmlTag tag, StyleCarrier box, string value)
        {
            if (!HasFrame(tag)) return;

            var frame = value.ToLowerInvariant();
            box.BorderTopStyle = Side(frame is "above" or "hsides" or "box" or "border");
            box.BorderBottomStyle = Side(frame is "below" or "hsides" or "box" or "border");
            box.BorderLeftStyle = Side(frame is "lhs" or "vsides" or "box" or "border");
            box.BorderRightStyle = Side(frame is "rhs" or "vsides" or "box" or "border");
            if (!tag.HasAttribute(HtmlConstants.Border)) box.BorderLeftWidth = box.BorderTopWidth = box.BorderRightWidth = box.BorderBottomWidth = Pixels(1);

            static CssProperty<LineStyle> Side(bool isDrawn) => isDrawn ? SolidBorderStyle : HiddenBorderStyle;
        }

        /// <summary>
        /// The <c>rules</c> attribute of a table: the collapsing border model, in which the lines between its groups, rows or columns are those of the groups and cells
        /// (<see cref="TranslateTableRulesOfParts"/>, <see cref="TranslateTableCellAttributes"/>), and no border around it unless <c>border</c> or <c>frame</c> states one.
        /// </summary>
        private static void TranslateTableRules(HtmlTag tag, StyleCarrier box, string value)
        {
            if (RulesOf(tag) is null) return;

            box.BorderCollapse = CssProperty<BorderCollapseMode>.FromValue(Keywords.Collapse, BorderCollapseMode.Collapse);
            if (TableBorderWidth(tag) == 0 && !HasFrame(tag)) box.BorderLeftStyle = box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = HiddenBorderStyle;
        }

        /// <summary>
        /// The lines <c>rules="groups"</c> draws: above and below every row group, and beside every group of columns. The nearest table is asked from the part's own cascade, as for the cells,
        /// so an author rule on the part still wins (wpt css-tables/rules-groups, whose own rules target the logical properties).
        /// </summary>
        private static void TranslateTableRulesOfParts(HtmlTag tag, StyleCarrier box)
        {
            var isColumnGroup = Is(tag, "colgroup");
            if (!isColumnGroup && !Is(tag, HtmlConstants.Thead) && !Is(tag, HtmlConstants.Tbody) && !Is(tag, HtmlConstants.Tfoot)) return;
            if (TableAround(box) is not { } table || RulesOf(table) is not "groups") return;

            if (isColumnGroup)
            {
                box.BorderLeftWidth = box.BorderRightWidth = Pixels(1);
                box.BorderLeftStyle = box.BorderRightStyle = SolidBorderStyle;
                return;
            }

            box.BorderBlockStartWidth = box.BorderBlockEndWidth = Pixels(1);
            box.BorderBlockStartStyle = box.BorderBlockEndStyle = Keywords.Solid;
        }

        private static HtmlTag? TableAround(StyleCarrier part)
        {
            for (var ancestor = part.ParentCarrier; ancestor is not null; ancestor = ancestor.ParentCarrier)
            {
                if (ancestor.ElementTag is { } tag && Is(tag, HtmlConstants.Table)) return tag;
            }

            return null;
        }

        /// <summary>
        /// Translates the table-level <c>border</c>, <c>rules</c>, <c>bordercolor</c> and <c>cellpadding</c> attributes onto a <c>td</c>/<c>th</c> box, the
        /// way the HTML Standard maps them: as presentational hints of the cell, from the nearest ancestor <c>table</c>.
        /// </summary>
        /// <remarks>
        /// Runs from the cell's own cascade, at the step where every other presentational hint is applied (after the UA
        /// sheet, before the author rules), so any author declaration on the cell - a stylesheet rule or its own
        /// <c>style</c> - beats the hint, as it does in a browser: <c>&lt;table cellpadding="0"&gt;</c> with
        /// <c>&lt;td style="padding: 30px 25px"&gt;</c> keeps its 30px and 25px, which is what an HTML email relies on.
        /// It could not run from the table's own cascade (the cell's own, still-pending, cascade would reset
        /// what was written - issue #636); from the cell's own cascade the defaulting step has already run.
        /// </remarks>
        private static void TranslateTableCellAttributes(StyleCarrier cell, CssValueParser valueParser)
        {
            if (cell.ElementTag is not { } tag || !IsCell(tag) || TableAround(cell) is not { } table) return;

            var rules = RulesOf(table);
            var isBordered = rules is null && TableBorderWidth(table) > 0;
            if (isBordered || rules is "rows" or "all")
            {
                cell.BorderTopStyle = cell.BorderBottomStyle = SolidBorderStyle;
                cell.BorderTopWidth = cell.BorderBottomWidth = Pixels(1);
            }

            if (isBordered || rules is "cols" or "all")
            {
                cell.BorderLeftStyle = cell.BorderRightStyle = SolidBorderStyle;
                cell.BorderLeftWidth = cell.BorderRightWidth = Pixels(1);
            }

            if ((TableLineColor(table, valueParser) ?? (isBordered ? cell.ParentCarrier?.BorderTopColor : null)) is { } color)
                cell.BorderLeftColor = cell.BorderTopColor = cell.BorderRightColor = cell.BorderBottomColor = color;

            if (HtmlIntegerParser.TryParseNonNegative(table.TryGetAttribute(HtmlConstants.Cellpadding), out var padding))
                cell.PaddingLeft = cell.PaddingTop = cell.PaddingRight = cell.PaddingBottom = Pixels(padding);
        }

        /// <summary>
        /// A table that is a child of a <c>&lt;center&gt;</c>, or of an element whose <c>align</c> attribute is <c>center</c>, is centred as a box
        /// (the HTML Standard's rendering section maps these to <c>-webkit-center</c>, which centres a block-level table, not only the text in it).
        /// It is a presentational hint: a table's own <c>align</c> or any author margin wins over it.
        /// </summary>
        private static void CenterTableInLegacyCenteredParent(HtmlTag tag, StyleCarrier box)
        {
            if (!tag.Name.Equals(HtmlConstants.Table, StringComparison.OrdinalIgnoreCase)
                || box.ParentCarrier?.ElementTag is not { } parent
                || (tag.HasAttributes() && tag.Attributes!.ContainsKey(HtmlConstants.Align)))
                return;

            var centered = parent.Name.Equals("center", StringComparison.OrdinalIgnoreCase)
                || (parent.HasAttributes() && parent.Attributes!.TryGetValue(HtmlConstants.Align, out var align)
                    && align.Trim().Equals(HtmlConstants.Center, StringComparison.OrdinalIgnoreCase));

            if (centered) SetHorizontalMargins(box, Keywords.Auto, Keywords.Auto);
        }

        /// <summary>
        /// Translates <c>&lt;br clear&gt;</c>: the HTML Standard's rendering section maps the obsolete attribute to the <c>clear</c> property of the
        /// element, <c>all</c> being <c>both</c>. Any other value maps to nothing.
        /// </summary>
        private static void TranslateBrClear(StyleCarrier box, CssValueParser valueParser, string value)
        {
            var keyword = value.Trim().ToLowerInvariant() switch
            {
                "left" => Keywords.Left,
                "right" => Keywords.Right,
                "all" or "both" => Keywords.Both,
                _ => null
            };

            if (keyword is not null) CssUtils.SetPropertyValue(valueParser, box, "clear", keyword);
        }

        /// <summary>
        /// A table does not inherit the alignment of a <c>&lt;center&gt;</c> or of an <c>align</c> attribute around it: a browser maps those to
        /// <c>-webkit-center</c> and the like, and resets such a value to <c>start</c> on a table (Blink and WebKit <c>StyleAdjuster</c>), so the text in the
        /// table's cells stays at the start edge. A <c>text-align</c> from a style rule is still inherited: the nearest ancestor that gives the value is
        /// looked for, and only one that is such an element resets it.
        /// </summary>
        private static void StopTableInheritingLegacyTextAlign(HtmlTag tag, StyleCarrier box)
        {
            if (!tag.Name.Equals(HtmlConstants.Table, StringComparison.OrdinalIgnoreCase)) return;

            for (var ancestor = box.ParentCarrier; ancestor is not null; ancestor = ancestor.ParentCarrier)
            {
                if (ancestor.ElementTag is { } source
                    && (source.Name.Equals("center", StringComparison.OrdinalIgnoreCase)
                        || (!source.Name.Equals(HtmlConstants.Table, StringComparison.OrdinalIgnoreCase)
                            && source.HasAttributes() && source.Attributes!.ContainsKey(HtmlConstants.Align))))
                {
                    box.TextAlignAll = CssProperty<HorizontalAlignment>.FromCssText(Keywords.Start, Map.HorizontalAlignments, HorizontalAlignment.Start);
                    return;
                }

                // The ancestor that sets the value differently from its own parent is where it comes from; if that is not a legacy element, it is inherited.
                if (ancestor.ParentCarrier is { } up && !Equals(ancestor.TextAlignAll.Value, up.TextAlignAll.Value)) return;
            }
        }

        /// <summary>
        /// Whether <paramref name="tag"/> is a <c>td</c> or <c>th</c> of a document in quirks mode whose <c>width</c> attribute parses (HTML Standard
        /// 2.3.4.4, "rules for parsing dimension values") to a length rather than a percentage or an error.
        /// </summary>
        private static bool IsQuirksCellWithLengthWidth(HtmlTag tag, StyleCarrier box)
        {
            if (!(tag.Name.Equals("td", StringComparison.OrdinalIgnoreCase) || tag.Name.Equals("th", StringComparison.OrdinalIgnoreCase))
                || box.HtmlContainer?.DocumentMode != DocumentMode.Quirks)
                return false;

            var digits = (tag.TryGetAttribute("width") ?? "").AsSpan().Trim();
            if (digits.IsEmpty || !char.IsAsciiDigit(digits[0])) return false;

            // The number, then anything but a percent sign: a percentage is not a length.
            var end = 0;
            while (end < digits.Length && (char.IsAsciiDigit(digits[end]) || digits[end] == '.')) end++;
            return end >= digits.Length || digits[end] != '%';
        }

        /// <summary>
        /// Whether <paramref name="box"/> is foreign content of a formula. Inline SVG is foreign content too, and its elements take part in the sharing: what a rule can tell of
        /// an element is the same for them (the rules that matched are part of what a shared style is found by, and the signature compares names exactly), and what
        /// is read of an SVG box's style afterwards is read from the style itself. A formula's elements are laid out from attributes (and text) the style does not hold.
        /// </summary>
        private static bool IsInsideMath(StyleCarrier box)
        {
            for (var ancestor = box; ancestor is not null; ancestor = ancestor.ParentCarrier)
            {
                if (ancestor.IsFormulaBox) return true;
            }

            return false;
        }

        /// <summary>
        /// MathML Core 2.1.5, "Legacy MathML style attributes": <c>mathcolor</c> and <c>mathbackground</c> (a CSS colour) are presentational hints for
        /// <c>color</c> and <c>background-color</c>, and <c>mathsize</c> (a length or percentage) for <c>font-size</c>. A value that is not valid maps to
        /// nothing. (Core 2.1.4: <c>dir</c> reaches <c>direction</c> through the user-agent sheet.)
        /// </summary>
        private static void TranslateMathAttributes(HtmlTag tag, StyleCarrier box, CssValueParser valueParser)
        {
            foreach (var (name, raw) in tag.Attributes!)
            {
                var value = raw.Trim();
                switch (name)
                {
                    case "mathcolor" when valueParser.IsColorValid(value):
                        box.Color = value.ToLowerInvariant();
                        break;
                    case "mathbackground" when valueParser.IsColorValid(value):
                        box.BackgroundColor = value.ToLowerInvariant();
                        break;
                    // Core 3.2.2: mathvariant="normal" on an mi is the one value with a mapping, text-transform: none (an mi otherwise takes math-auto).
                    case "mathvariant" when tag.Name == "mi" && value.Equals("normal", StringComparison.OrdinalIgnoreCase):
                        box.TextTransform = CssProperty<TextTransform>.FromValue(Keywords.None, TextTransform.None);
                        break;
                    case "mathsize" when !Map.FontSizeKeywords.ContainsKey(value) && CssValueParser.TryParseLengthOrCalc(value, out _):
                        // Through the property's own setter, which resolves a percentage or em against the parent's size as a declaration would.
                        CssUtils.SetPropertyValue(valueParser, box, "font-size", value);
                        break;
                }
            }
        }

        /// <summary>The <c>width</c> or <c>height</c> of an element of inline SVG, a CSS length or a number of units; null for one that cannot be read, which leaves the size to the drawing.</summary>
        private static string? SvgLength(string text)
        {
            var value = text.Trim();
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) value = string.Create(CultureInfo.InvariantCulture, $"{number}px");

            return value.StartsWith('-') || !CssValueParser.TryParseLengthOrCalc(value, out _) ? null : value;
        }
    }
}
