using System;
using System.Globalization;
using System.Linq;
using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Parse
{
    internal sealed partial class DomParser
    {
        /// <summary>
        /// Sets the first <c>legend</c> of a <c>fieldset</c> into its top border (HTML Standard section 15.3.13): it goes into a box of its own that begins where the border does and is at least as
        /// high, and everything else into the anonymous content box after it, whose top padding is that of the fieldset (which stays there for a declared height, under the legend). <c>FragmentPainter</c> draws the border at the middle of the legend and not behind it.
        /// </summary>
        /// <param name="box">the box to correct the subtree of</param>
        private static void SetLegendsIntoBorders(CssBox box)
        {
            if (box is CssBoxSvg or CssBoxMath) return;

            foreach (var child in box.Boxes.ToList())
                SetLegendsIntoBorders(child);

            if (!IsElement(box, "fieldset") || HasLegendInBorder(box) || box.EstablishesMultiColumnContext || box.WritingMode.Value.IsVertical()
                || box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.InlineBlock or Keywords.FlowRoot or Keywords.ListItem))
                return;

            var legend = box.Boxes.FirstOrDefault(b => IsElement(b, "legend") && !b.IsFloated && !b.IsOutOfFlow && b.DerivedStyle.ActualDisplay != Keywords.None);
            if (legend is null) return;

            var rest = box.Boxes.Where(b => !ReferenceEquals(b, legend) && !CssBox.IsOutsideMarker(b)).ToList();
            var unitsPerPoint = box.HtmlContainer?.RenderContext.LayoutUnitsPerPoint ?? 1;
            var border = string.Create(CultureInfo.InvariantCulture, $"{box.ActualBorderTopWidth / unitsPerPoint}pt");

            var top = CssBox.CreateBlock(box, null, box.Boxes[0]);
            top.IsLegendInBorder = true;
            top.Display = CssProperty<DisplayMode>.FromValue(Keywords.Flex, DisplayMode.Flex);
            top.AlignItems = CssProperty<AlignItem>.FromValue(Keywords.Center, AlignItem.Center);
            top.JustifyContent = legend.HtmlTag!.TryGetAttribute("align")?.Trim().ToLowerInvariant() switch
            {
                "center" => CssProperty<JustifyContent>.FromValue(Keywords.Center, JustifyContent.Center),
                "right" => CssProperty<JustifyContent>.FromValue(Keywords.Right, JustifyContent.Right),
                "left" => CssProperty<JustifyContent>.FromValue(Keywords.Left, JustifyContent.Left),
                _ => top.JustifyContent
            };
            top.MinHeight = border;
            var padding = box.PaddingTop is { Length: > 0 } declared && declared != "0" ? declared : "0pt";
            top.MarginTop = MarginFrom($"calc(-1 * ({border} + {padding}))");
            legend.ParentBox = top;
            legend.MarginTop = MarginFrom("0");

            var content = CssBox.CreateBlock(box);
            content.Display = CssProperty<DisplayMode>.FromValue(Keywords.FlowRoot, DisplayMode.FlowRoot);
            content.PaddingTop = padding;
            foreach (var child in rest) child.ParentBox = content;

            // The legend is not a part of what the fieldset clips.
            (content.OverflowX, content.OverflowY) = (box.OverflowX, box.OverflowY);
            box.OverflowX = box.OverflowY = CssProperty<Overflow>.FromValue(Keywords.Visible, Overflow.Visible);
        }

        private static CssProperty<CssKeywordOrValue<AutoKeyword, LengthOrCalc>> MarginFrom(string length) =>
            CssKeywordOrValueParser.FromCssText<AutoKeyword, LengthOrCalc>(length, Map.AutoKeywords, CssValueParser.TryParseLengthOrCalc, AutoKeyword.Auto);

        private static bool HasLegendInBorder(CssBox fieldset) => fieldset.Boxes.Any(b => b.IsLegendInBorder);
    }
}
