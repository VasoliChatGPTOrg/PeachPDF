using System;
using System.Collections.Generic;
using System.Linq;
using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Parse
{
    internal sealed partial class DomParser
    {
        /// <summary>
        /// Gives every pair of a base and its annotation in a <c>ruby</c> element a box of its own (css-ruby-1 section 2.3, a ruby column): an atomic inline-level box that holds the base
        /// and, after it as in the source, the <c>rt</c>. <c>CssLayoutEngine.ArrangeRubyColumn</c> puts the one over the other. A base with no annotation stays text of the line.
        /// </summary>
        /// <param name="box">the box to correct the subtree of</param>
        private static void WrapRubyColumns(CssBox box)
        {
            if (box is CssBoxSvg or CssBoxMath) return;

            // The innermost first, so that a ruby element inside a base is a part of that base.
            foreach (var child in box.Boxes.ToList())
                WrapRubyColumns(child);

            if (!IsElement(box, "ruby") || box.Boxes.Any(b => b.IsRubyColumn)) return;

            var bases = new List<List<CssBox>>();
            var annotations = new List<CssBox>();
            var open = false;
            CssBox? space = null;

            foreach (var child in box.Boxes.ToList())
            {
                // An rp is not displayed; an rt that is not leaves its base without an annotation.
                if (child.DerivedStyle.ActualDisplay == Keywords.None) continue;

                if (IsElement(child, "rt"))
                {
                    annotations.Add(child);
                    open = false;
                    space = null;
                    continue;
                }

                var isBlank = child.Text is { } text && HtmlUtils.IsNullOrCollapsibleWhitespace(text);

                if (isBlank && !open)
                {
                    // Between the pairs, a space of the line if another base follows; elsewhere the layout of the source (css-ruby-1 section 2.5).
                    space = child;
                    continue;
                }

                if (annotations.Count > 0)
                {
                    Close(bases, annotations);
                    if (space is null && child.Text is { Length: > 0 } next && HtmlUtils.IsNullOrCollapsibleWhitespace(next[..1]))
                        SpaceBefore(box, child);
                }

                if (IsElement(child, "rb"))
                {
                    bases.Add([child]);
                    open = false;
                }
                else
                {
                    if (!open) bases.Add([]);
                    bases[^1].Add(child);
                    open = true;
                }

                space = null;
            }

            if (annotations.Count > 0) Close(bases, annotations);
        }

        private static bool IsElement(CssBox box, string name) => box.HtmlTag is { } tag && tag.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

        /// <summary>Makes the columns of the bases and annotations gathered, and empties both lists.</summary>
        private static void Close(List<List<CssBox>> bases, List<CssBox> annotations)
        {
            // One annotation is that of everything before it, however it is marked up; otherwise they go by pairs.
            var groups = annotations.Count == 1 && bases.Count > 1 ? [bases.SelectMany(b => b).ToList()] : bases;
            for (var i = 0; i < Math.Max(groups.Count, annotations.Count); i++)
            {
                var content = i < groups.Count ? groups[i] : [];
                var annotation = i < annotations.Count ? annotations[i] : null;
                if (annotation is not null) MakeColumn(content, annotation);
            }

            bases.Clear();
            annotations.Clear();
        }

        private static void MakeColumn(List<CssBox> content, CssBox annotation)
        {
            var column = CssBox.CreateBox(annotation.ParentBox!, null, content.Count > 0 ? content[0] : annotation);
            column.IsRubyColumn = true;
            if (column.HtmlContainer is { } container) container.HasRuby = true;

            column.Display = CssProperty<DisplayMode>.FromValue(Keywords.InlineBlock, DisplayMode.InlineBlock);
            column.TextIndent = "0";
            column.TextAlignAll = CssProperty<HorizontalAlignment>.FromValue(Keywords.Center, HorizontalAlignment.Center);
            column.TextAlignLast = CssProperty<TextAlignLast>.FromValue(Keywords.Auto, TextAlignLast.Auto);

            var baseBox = CssBox.CreateBlock(column);
            foreach (var child in content) child.ParentBox = baseBox;

            annotation.ParentBox = column;
            annotation.SetGeneratedDisplay(CssProperty<DisplayMode>.FromValue(Keywords.Block, DisplayMode.Block));
        }

        private static void SpaceBefore(CssBox ruby, CssBox before)
        {
            var space = CssBox.CreateBox(ruby, null, before);
            space.Text = " ";
            CssBidiParagraphResolver.ResolveOwnTextAsParagraph(space);
        }
    }
}
