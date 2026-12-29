#nullable enable

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace PeachBrackets.Css
{
    /// <summary>
    /// The keywords that a prefixed property had and the standard one has under another name: the deprecated values of the <c>-epub-</c> properties (EPUB 3.3, appendix E) and
    /// the ones WebKit used in Japanese books. They are values of the prefixed spelling only.
    /// </summary>
    internal static class LegacyPropertyValues
    {
        private static readonly FrozenDictionary<string, FrozenDictionary<string, string>> Table =
            new Dictionary<string, FrozenDictionary<string, string>>
            {
                [PropertyNames.TextOrientation] = Of(
                    ("vertical-right", Keywords.Mixed), ("sideways-right", Keywords.Sideways),
                    ("rotate-right", Keywords.Sideways), ("rotate-normal", Keywords.Sideways)),
                [PropertyNames.TextCombineUpright] = Of(("horizontal", Keywords.All)),
                [PropertyNames.TextUnderlinePosition] = Of(("alphabetic", Keywords.Auto)),
                [PropertyNames.RubyPosition] = Of(("before", Keywords.Over), ("after", Keywords.Under)),
            }.ToFrozenDictionary();

        /// <summary>The standard value for what a declaration of <paramref name="name"/> has, or null when that is not such a property or keyword.</summary>
        internal static TokenValue? Rewrite(string name, TokenValue value)
        {
            if (value.Count != 1 || value[0].Type != TokenType.Ident || !name.StartsWith('-')) return null;

            return Table.TryGetValue(VendorPropertyAliases.Canonicalize(name), out var keywords) && keywords.TryGetValue(value[0].Data.ToString(), out var standard)
                ? TokenValue.FromString(standard)
                : null;
        }

        private static FrozenDictionary<string, string> Of(params (string Legacy, string Standard)[] keywords)
        {
            var map = new Dictionary<string, string>();
            foreach (var (legacy, standard) in keywords) map[legacy] = standard;
            return map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        }
    }
}
