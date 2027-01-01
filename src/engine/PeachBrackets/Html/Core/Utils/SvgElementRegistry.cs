using PeachBrackets.Html.Dom;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Utils
{
    /// <summary>
    /// The elements with an id in the inline <c>&lt;svg&gt;</c>s of an HTML document. An id is unique in the whole document and not in one <c>&lt;svg&gt;</c>, so a
    /// graphic may use a symbol, gradient, pattern or clip path that another one defines: pages keep the icons they repeat in one graphic that is never seen.
    /// Of two elements with one id the first in the document counts, as in a browser, after those of the graphic that asks.
    /// </summary>
    /// <remarks>
    /// A document with a single graphic has nothing to look for and nothing is kept. Otherwise the elements stay as long as the document does, where the rest of a
    /// graphic is let go once it is built (<see cref="CssBoxSvg.EnsureDocument"/>).
    /// </remarks>
    internal sealed class SvgElementRegistry
    {
        private readonly Dictionary<string, (CssBox Element, CssBoxSvg Svg)> _elements = [with(StringComparer.Ordinal)];

        internal SvgElementRegistry(CssBox? root)
        {
            List<CssBoxSvg> graphics = [];
            if (root is not null) FindGraphics(root, graphics);
            if (graphics.Count < 2) return;

            foreach (var graphic in graphics)
                FindElements(graphic, graphic);
        }

        /// <summary>The element with <paramref name="id"/> and the graphic it is in, or null.</summary>
        internal (CssBox Element, CssBoxSvg Svg)? Find(string id) => _elements.TryGetValue(id, out var found) ? found : null;

        private static void FindGraphics(CssBox box, List<CssBoxSvg> graphics)
        {
            if (box is CssBoxSvg graphic)
            {
                graphics.Add(graphic);
                return;
            }

            foreach (var child in box.Boxes)
                FindGraphics(child, graphics);
        }

        private void FindElements(CssBox box, CssBoxSvg graphic)
        {
            foreach (var child in box.Boxes)
            {
                // What a foreignObject holds is HTML, and not for a graphic to use.
                if (child.HtmlTag is null || child.HtmlTag.Name == "foreignObject") continue;

                if (child.GetAttribute("id", null) is { Length: > 0 } id) _elements.TryAdd(id, (child, graphic));
                FindElements(child, graphic);
            }
        }
    }
}
