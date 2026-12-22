using System.Linq;
using System.Text;
using PeachDrawing.Text.Unicode;
using PeachDrawing.Core;

namespace PeachBrackets.Html.Utils
{
    /// <summary>
    /// Resolves a (possibly comma-separated) CSS font-family list to a real <see cref="Font"/>, trying
    /// each candidate family in order via <see cref="RenderContext.GetFont"/> until one resolves. Shared by
    /// <c>CssBox.GetCachedFont</c> (in-flow content) and <c>MarginBoxRenderer.BuildFont</c> (@page margin
    /// boxes) so the font-stack-fallback algorithm exists in exactly one place.
    /// </summary>
    internal static class FontFamilyResolver
    {
        internal static Font? Resolve(RenderContext renderContext, string fontFamilyList, double fsize, PaintFontStyle style, double? weight = null, double? stretch = null, double? obliqueSkewSinus = null, string? variations = null)
        {
            Font? selectedFont = null;

            foreach (var family in FontFamilyList.Parse(fontFamilyList))
            {
                // A quoted "serif" names a family called serif, not the generic: it matches only a family registered
                // under exactly that name (CSS Fonts 4 §2.1).
                if (family.IsQuotedGenericSpelling && !renderContext.IsRegisteredFontFamily(family.Name))
                    continue;

                selectedFont = renderContext.GetFont(family.Name, fsize, style, weight, stretch, obliqueSkewSinus, variations);

                if (selectedFont is not null)
                {
                    break;
                }
            }

            return selectedFont;
        }

        /// <summary>
        /// Codepoint-aware resolution: walks the <c>font-family</c> stack and returns the first family
        /// whose face both covers <paramref name="codepoint"/> (its <c>unicode-range</c>/cmap coverage)
        /// and actually contains a glyph for it - the browser "first available font that can render this
        /// character" rule. When nothing in the declared stack covers it, falls through to a last-resort
        /// system-fallback search (CSS Fonts 4 §5's final step) across every OTHER font this adapter
        /// knows about - see <see cref="RenderContext.GetSystemFallbackFontForCodepoint"/>. Returns null only
        /// when that also finds nothing (the caller then falls back to the box's own default font, which
        /// ultimately renders <c>.notdef</c>). The coverage filter on each candidate is a fast pre-narrow;
        /// the <see cref="Font.HasGlyph"/> check is authoritative (it guards the rare cmap over-report).
        /// <paramref name="presentation"/> is the emoji/text presentation the character was asked to be
        /// drawn in - see <see cref="Emoji.Resolve"/>.
        /// </summary>
        internal static Font? Resolve(RenderContext renderContext, string fontFamilyList, double fsize, PaintFontStyle style, System.Text.Rune codepoint, double? weight = null, double? stretch = null, double? obliqueSkewSinus = null, PeachDrawing.Text.Unicode.EmojiPresentation presentation = PeachDrawing.Text.Unicode.EmojiPresentation.NoPreference, string? variations = null) =>
            Resolve(renderContext, fontFamilyList, fsize, style, codepoint.ToString(), weight, stretch, obliqueSkewSinus, presentation, variations);

        /// <summary>
        /// The same for a letter with the combining marks after it, which are set in one font (CSS Fonts 4 §5.3, cluster matching): the first family wins whose face can draw all of
        /// <paramref name="sequence"/>, and it can when it has the marks as well as when it has the one character that the letter and its marks are canonically equivalent to
        /// (<see cref="CombiningSequences.IsSupported"/>). A family that has the letter only is passed over, and so the letter does not lose its accent. Returns null when no font at all draws
        /// the whole sequence.
        /// </summary>
        internal static Font? Resolve(RenderContext renderContext, string fontFamilyList, double fsize, PaintFontStyle style, string sequence, double? weight = null, double? stretch = null, double? obliqueSkewSinus = null, EmojiPresentation presentation = EmojiPresentation.NoPreference, string? variations = null)
        {
            var letter = Rune.GetRuneAt(sequence, 0);
            var composite = CombiningSequences.Compose(sequence);

            // With a presentation request (CSS font-variant-emoji, or an explicit U+FE0E/U+FE0F), CSS Fonts 4
            // §5.3's cluster matching order applies: a family whose font supports the requested sequence
            // wins; failing that, system fallback is asked for a font that does; and only when no font
            // supports it is the variation selector ignored and the first font that merely covers the
            // character used. A covering font that does not match is therefore remembered, not returned.
            Font? firstCoveringFont = null;

            foreach (var family in FontFamilyList.Parse(fontFamilyList))
            {
                if (family.IsQuotedGenericSpelling && !renderContext.IsRegisteredFontFamily(family.Name))
                    continue;

                var font = InFamily(family.Name);

                if (font is null)
                    continue;

                if (presentation == EmojiPresentation.NoPreference || font.MatchesEmojiPresentation(letter, presentation))
                    return font;

                firstCoveringFont ??= font;
            }

            if (presentation != EmojiPresentation.NoPreference)
            {
                if (InSystem(presentation) is { } matchingFallback)
                    return matchingFallback;

                if (firstCoveringFont is not null)
                    return firstCoveringFont;
            }

            return InSystem(EmojiPresentation.NoPreference);

            // The face of a family that draws the whole sequence. The files of a family may share the characters out among them by unicode-range, the letters of English in one and those of
            // Central Europe in another, and what a file has but is not declared for is not in the family. So the file that the family gives for every character of the sequence comes first,
            // or for the accented letter; then the file of the letter, if it has marks for which the family gives another one, because they are declared for several.
            Font? InFamily(string family)
            {
                var ofLetter = FontFor(letter);
                if (sequence.Length == letter.Utf16SequenceLength)
                    return ofLetter?.HasGlyph(letter) == true ? ofLetter : null;

                return new[] { ofLetter, composite != letter ? FontFor(composite) : null }.FirstOrDefault(font => Draws(font, rune => FontFor(rune)?.FaceKey == font!.FaceKey))
                    ?? (Draws(ofLetter, rune => FontFor(rune) is not null) ? ofLetter : null);

                bool Draws(Font? font, System.Func<Rune, bool> isDeclared) => font is not null && CombiningSequences.IsSupported(sequence, rune => font.HasGlyph(rune) && isDeclared(rune));

                Font? FontFor(Rune rune) => renderContext.GetFontForCodepoint(family, fsize, style, rune, weight, stretch, obliqueSkewSinus, variations);
            }

            // The registered fonts can be asked for one character only. The composed letter comes first, so that a text looks the same however its accents are written; then the letter, whose other
            // occurrences are set in that font; then the marks, because a font that has them is likely to have the letter too.
            Font? InSystem(EmojiPresentation wanted) =>
                sequence.EnumerateRunes().Where(rune => !DefaultIgnorables.Contains(rune.Value) || rune == letter).Prepend(composite).Distinct()
                    .Select(asked => renderContext.GetSystemFallbackFontForCodepoint(fsize, style, asked, weight, stretch, obliqueSkewSinus, wanted, variations))
                    .FirstOrDefault(font => font is not null && CombiningSequences.IsSupported(sequence, font.HasGlyph));
        }
    }
}
