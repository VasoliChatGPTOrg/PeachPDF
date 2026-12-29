using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// The quotation marks <c>quotes: auto</c> stands for (css-content-3 section 3): those the language of the element is written with.
    /// </summary>
    /// <remarks>
    /// The marks are those the Unicode CLDR (release 44) records for a language. Serbian has the closing marks of its orthography, which browsers use too, where the CLDR has raised opening ones.
    /// </remarks>
    internal static class LanguageQuotes
    {
        /// <summary>The marks of a language that is not known, or that has none of its own here.</summary>
        private static readonly (string Open, string Close)[] English = [("“", "”"), ("‘", "’")];

        /// <summary>The marks by language, with a script or a region where that has its own.</summary>
        private static readonly Dictionary<string, (string Open, string Close)[]> ByLanguage = Build(
            ("cs de et hr is ksh lb luy mk nds sk sl dsb hsb bs-cyrl", "„ “ ‚ ‘"),
            ("sr sh cnr", "„ ” ’ ’"),
            ("bs", "„ ” ‘ ’"),
            ("bg lt prg", "„ “ „ “"),
            ("ka", "„ “ « »"),
            ("hu szl", "„ ” » «"),
            ("pl ro mo nmg", "„ ” « »"),
            ("agq ff", "„ ” ‚ ’"),
            ("fr hy oc yav", "« » « »"),
            ("fr-ca", "« » ” “"),
            ("am fa gsw jgo kkj mzn rm wae az-cyrl fr-ch", "« » ‹ ›"),
            ("ast blo bm br ca dyo el eu ewo ie it kab kk lij mg mua nnh sc sg sq ti", "« » “ ”"),
            ("pt-ao pt-ch pt-cv pt-gq pt-gw pt-lu pt-mo pt-mz pt-pt pt-st pt-tl", "« » “ ”"),
            ("bas be cv ky os ru sah uk", "« » „ “"),
            ("dua ksf nb nn no rw", "« » ‘ ’"),
            ("shi zgh", "« » „ ”"),
            ("ar syr ur", "” “ ’ ‘"),
            ("fi he lag rn se sn sv yi", "” ” ’ ’"),
            ("nl", "‘ ’ ‘ ’"),
            ("fur ia", "‘ ’ “ ”"),
            ("tk", "“ ” “ ”"),
            ("uz", "“ ” ’ ‘"),
            ("tg", "» « ‘ ’"),
            ("ug", "» « › ‹"),
            ("ja yue zh-hant zh-tw zh-hk zh-mo", "「 」 『 』"));

        /// <summary>The marks of <paramref name="language"/>, a BCP 47 tag, by its longest beginning that has marks here.</summary>
        internal static IReadOnlyList<(string Open, string Close)> Of(string? language)
        {
            for (var tag = language?.Trim().Replace('_', '-').ToLowerInvariant() ?? ""; tag.Length > 0; tag = tag[..Math.Max(0, tag.LastIndexOf('-'))])
            {
                if (ByLanguage.TryGetValue(tag, out var marks)) return marks;
            }

            return English;
        }

        private static Dictionary<string, (string Open, string Close)[]> Build(params ReadOnlySpan<(string Languages, string Marks)> rows)
        {
            Dictionary<string, (string Open, string Close)[]> marksByLanguage = [];
            foreach (var (languages, marks) in rows)
            {
                var mark = marks.Split(' ');
                (string Open, string Close)[] pairs = [(mark[0], mark[1]), (mark[2], mark[3])];
                foreach (var language in languages.Split(' ')) marksByLanguage.Add(language, pairs);
            }

            return marksByLanguage;
        }
    }
}
