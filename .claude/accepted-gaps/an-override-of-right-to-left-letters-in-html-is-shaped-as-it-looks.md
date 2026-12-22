# An override of right-to-left letters in HTML is shaped as it looks

`<bdo dir="ltr">שָׁלוֹם</bdo>` shows the letters of a Hebrew word from left to right. The rules of a font still name them in the order they are read, so a text engine reverses such a run by grapheme
clusters, shapes it in the direction of its script and draws the glyphs from the right (HarfBuzz does this for every run whose direction is not the one of its script). In HTML, `CssRectWord` keeps the
text of the word and shapes it from left to right instead, because `ShapeSettings` has no way to ask for text that is reversed for shaping only, and the word's text is also what line breaking,
the selection and the text of the PDF go by. What that costs:

- a kerning pair is looked up the wrong way round, and Arabic letters keep the joining forms they have when they are read from the right;
- a vowel point of a font that draws it before the width of its letter, without an anchor (FreeSerif), stands beside the letter, up to 13 pt off at 32 px;
- in a word that has both kinds of letters inside a `<bdo dir="rtl">`, the pairs of the Latin ones are looked up the wrong way round (1.4 pt in a word of twelve letters), because the word is shaped as a
  whole in the direction of its right-to-left letters.

[UAX #9](https://www.unicode.org/reports/tr9/#Reordering_Resolved_Levels) leaves the shaping to the implementation, so the order of the letters is right and only their fit is not. SVG text has no such
gap: `SvgRenderer.PaintGlyphs` builds every batch in the order its letters are read.

Overriding the direction of a script against itself is done to show a text in the order it is stored, which is rare in a document, so the word model was not changed for it.
