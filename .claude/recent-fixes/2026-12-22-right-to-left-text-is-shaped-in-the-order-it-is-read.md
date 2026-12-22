# Right-to-left text is shaped in the order it is read

The words of a script without joining letters, which is Hebrew above all, were reversed before they were shaped and set as if they were written from left to right. Arabic was not. The rules of a font name
the letters of both in the order they are read, so in Hebrew nothing of a font applied as it was drawn:

- **Vowel points stood under the wrong letter.** The reversal took a point to the front of its letter, and a mark belongs to what is before it. In fonts without anchors for them the points were 13 to 14 pt
  too far left at 32 px.
- **Kerning pairs were looked up the wrong way round**, and no ligature of the letters could match.

`CssRectWord.DisplayOrderReversed` is now true for every word at an odd level that has a letter written from right to left; `CssLayoutEngine.MirrorWordTextIfNeeded` leaves the text of such a word alone.
What it still reverses is a word of another script in an override, and brackets and spaces on their own. A letter keeps its marks then (`Bidi.Mirror` goes by grapheme clusters).

Everything that took a piece of a word went by the end of the text that is at the left, which was the wrong one for Arabic already:

- **An ellipsis kept the wrong end** of an Arabic word: `FragmentPainter.TextOverflow` now takes the start of the text when the direction of the line is that of the word. The letter at the cut keeps the
  joining form it has in the whole word (`WordTruncation.KeptFeatures`), as in browsers.
- **Emphasis marks** are counted from the right end of a word whose glyphs are reversed.
- **`::first-line` with a `text-transform` of its own** drew the text of a word before its reversal ([#553](https://github.com/jhaygood86/PeachPDF/issues/553)). It is mirrored like the word's own text.
- **A column with one direction** (`vertical-rl` with `direction: rtl`) never came to the code that mirrors words, because that was called only where a line has several directions: every word ran
  backwards. Upright letters are now stacked from the last one, where the column begins.
- **Kerning with the word after a break opportunity** compares the two letters that meet in the text, not in the display.

SVG text had the same defects one letter at a time (`SvgRenderer.ResolveLetterDirections`): each batch of letters is built in the order it is read and drawn with `ReverseForDisplay`, also in an override
that sets Hebrew from left to right. A batch never has letters of two directions.

**Traps.** `Text` of a word is in reading order when `DisplayOrderReversed` is set, and in display order when an override reversed it; take `PreMirrorText` for what the document says. A tool that measures
a part of a word has to know which end it takes. `IsShapedInReadingOrder` does not look at the level, and `DisplayOrderReversed` does.

**Evidence.** 80 cases of Hebrew, Arabic and mixed text in FreeSerif and Liberation Sans, printed and compared letter by letter with Chromium 158. Where both draw the same glyphs, every letter stands within 0.1 pt of
its place there, except in the cases of `an-override-of-right-to-left-letters-in-html-is-shaped-as-it-looks.md`, in upright columns, where the boxes of the letters differ, and for the height of emphasis marks (0.8 and
1.3 pt). Liberation Sans has no Arabic, for which Chromium takes another font; text with a stroke is drawn differently. Five texts with vowels, a shadda and lam-alefs were read back from the PDF with `pdftotext`: every
character of the document is there once.

Tests: `RightToLeftWordTests`, `SvgTextBidiTests`, `BidiMirrorResolverTests`, `TextGeometryTests.TheFirstLetterOfARightToLeftWord_TakesItsOwnWidthFromTheRightEdge`,
`AccessibilityTreeTests.ANameIsReadInTheOrderOfTheText_WhicheverWayTheTextIsDisplayed`. `CssLayoutEngineBidiTests`, `ShapingLayoutCharacterizationTests`, `RelaidOutRtlWordsTests`, `SvgTextWrappingTests` and
`SvgTextTransformTests` expected the reversed text of Hebrew words and now expect their own text with `ReverseForDisplay`.
