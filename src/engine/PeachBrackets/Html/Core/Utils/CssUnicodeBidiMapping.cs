using PeachDrawing.Text.Unicode;
using PeachBrackets.Css;
using System.Collections.Generic;

namespace PeachBrackets.Html.Utils
{
    /// <summary>
    /// The CSS <c>unicode-bidi</c>/<c>direction</c> integration into UAX#9 (CSS Writing Modes Level 4
    /// §2.2): maps a box/run's own resolved <c>unicode-bidi</c> value to the Unicode control character(s)
    /// <c>unicode-bidi</c> is defined in terms of. Shared by every consumer that maps CSS onto
    /// <see cref="Bidi"/>, so the mapping table is written down exactly once: SVG text
    /// (<c>SvgRenderer</c>), whose text is a list of glyphs, names them as an <see cref="EmbeddingSpan"/>
    /// over the run's own range, and the HTML box tree (<c>CssBidiParagraphResolver</c>) writes them into
    /// the text of the paragraph, since the place of a word depends on their levels too.
    /// </summary>
    internal static class CssUnicodeBidiMapping
    {
        private static readonly IReadOnlyList<ExplicitPush> NoPushes = [];

        public static IReadOnlyList<ExplicitPush> MapToPushes(UnicodeMode mode, DirectionMode direction)
        {
            var rtl = direction == DirectionMode.Rtl;

            return mode switch
            {
                UnicodeMode.Embed => [rtl ? ExplicitPush.Rle : ExplicitPush.Lre],
                UnicodeMode.BidirectionalOverride => [rtl ? ExplicitPush.Rlo : ExplicitPush.Lro],
                UnicodeMode.Isolate => [rtl ? ExplicitPush.Rli : ExplicitPush.Lri],
                UnicodeMode.IsolateOverride =>
                [
                    rtl ? ExplicitPush.Rli : ExplicitPush.Lri,
                    rtl ? ExplicitPush.Rlo : ExplicitPush.Lro
                ],
                UnicodeMode.Plaintext => [ExplicitPush.Fsi],
                _ => NoPushes
            };
        }

        /// <summary>The control characters that open <paramref name="pushes"/>, the first one outermost, and those that close them again.</summary>
        public static (string Opening, string Closing) ControlCharactersOf(IReadOnlyList<ExplicitPush> pushes)
        {
            var (opening, closing) = ("", "");
            foreach (var push in pushes)
            {
                opening += push switch
                {
                    ExplicitPush.Lre => '\u202A',
                    ExplicitPush.Rle => '\u202B',
                    ExplicitPush.Lro => '\u202D',
                    ExplicitPush.Rlo => '\u202E',
                    ExplicitPush.Lri => '\u2066',
                    ExplicitPush.Rli => '\u2067',
                    _ => '\u2068'
                };
                closing = (push is ExplicitPush.Lri or ExplicitPush.Rli or ExplicitPush.Fsi ? PopDirectionalIsolate : PopDirectionalFormatting) + closing;
            }

            return (opening, closing);
        }

        /// <summary>Whether a character is one of those that open and close an isolate: to the text around it the isolate is one neutral character, and these have its level.</summary>
        public static bool IsIsolateControl(char c) => c is >= '\u2066' and <= PopDirectionalIsolate;

        /// <summary>Whether a character is one of those that open and close an embedding or an override, which rule X9 of UAX#9 takes out of the text.</summary>
        public static bool IsEmbeddingControl(char c) => c is >= '\u202A' and <= '\u202E';

        private const char PopDirectionalFormatting = '\u202C';
        private const char PopDirectionalIsolate = '\u2069';
    }
}
