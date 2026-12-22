# A letter keeps the combining marks that are written after it

Text can write an accented letter as one character (`š`, U+0161) or as the letter and a combining mark (`s`, U+030C). Files that were made on macOS, and stressed Cyrillic (`а́`, which
has no character of its own), have the second form. Most text fonts have a glyph for `š` and none for U+030C. The engine looked each character up on its own, so in such a font the
mark had no glyph: "što žena" came out as "sto zena" in a PDF (the mark went into a fragment of its own, zero wide, and the painter skips what has no width), and as a letter and an
empty box in an SVG picture. Where the font did have the marks, they were counted as characters: letter spacing and the widening of a simulated bold came between a letter and its
accent and pushed the accent off, `::first-letter` left the accent to the small text after the drop cap, an ellipsis could cut an accent from its letter, and upright vertical text
gave an accent a cell of its own.

- **Composition while shaping.** `GsubShaper` composes a letter with its marks before any lookup runs, where the font has a glyph for the composite and the letter's cluster has room for
  both. It is the composing half of UAX #15 (`CanonicalComposition`, with a table that `assets/unicode/generate_composition_table.py` writes), over marks in their canonical order, as
  HarfBuzz's normalizer does it. Every `ccmp`, ligature and positioning lookup then sees what it would see for the precomposed text, and both forms of a text look the same.
- **One font for a letter and its marks.** CSS Fonts 4 §5.3 ("cluster matching") selects a font for the whole sequence, and it counts as supported when the font has the marks *or* the
  canonically equivalent character. `CombiningSequences` (public, in `PeachDrawing.Text.Unicode`) answers that; `FontFamilyResolver`, `CssBox.EmitPerCodepointFragments`,
  `NeedsPerCodepointFont`, the SVG renderer and `Paragraph`'s fallback all ask it. A family that is split over files by `unicode-range` gives the file that is declared for the accented
  letter, not the one that is declared for the plain letter and happens to have a glyph for the other.
- **A mark that no font has together with its letter** stays a fragment of its own, in a font that has the mark, and is painted: `FragmentPainter.IsClippedAway` no longer takes a glyph
  without an advance for one that was clipped away.
- **What goes between characters.** `PlacedGlyph.EndsUnit` says which glyph is the last of its typographic character unit (CSS Text 3 §1.4), and `GlyphRun.UnitCount` how many there
  are. Every canvas, `TextRunMeasure`, `PathText`, `InkCrossings` and the outline builder add letter spacing and the widening of a simulated bold there. In a PDF, `Tc` goes after every
  glyph the viewer shows, so a run in which some unit has several glyphs is placed glyph by glyph.
- **Whole characters elsewhere.** `::first-letter`, `string-set: … first-letter`, `target-text(…, first-letter)`, the synthesized small capitals, the ellipsis, upright vertical text and
  the per-character lists of SVG text take a letter with its marks. SVG 2 §11.5 passes over the `x`, `y` and `rotate` of a character that is not the first of its typographic
  character, and hands its `dx` and `dy` on to the next one.

**Traps.** `CombiningSequences.IsSupported` must be asked with the *declared* coverage of a family, not with `Font.HasGlyph` alone, or a file that is declared for Basic Latin only
supplies `š`. Measuring and painting must ask for the same sequence: `CssBox.ResolveWordFont` goes through `ActualFontAt`, with the marks. A `<text>` element of an SVG file cannot place an
accent that is a glyph of its own (a viewer gives it the position of its letter and ignores the `x` that the list has for it), so `SvgCanvas` writes such a run as outlines in text mode too.
The composing stops at a mark that stays (UAX #15 "blocked"), and it does not start at a mark, because two vowel signs of an Indic script have a composite of their own that shaping must not see.

**Evidence.** 95,717 texts (every letter that Unicode can compose, with its marks in every order) in 115 fonts, glyph by glyph against HarfBuzz 15: 79,479 texts that differed before are equal
now, none that was equal differs, and the 746 that still differ lie in twelve fonts (Unifont, Liberation Sans, FreeSans, Source Sans 3), in
what this change does not touch. Thirty lines (letter spacing, simulated bold, first
letter, first line, ellipsis, justification, vertical text, SVG lists, `rotate`, `textPath`, `textLength`, conjoining Hangul) in Liberation Serif, which has the marks, and in Bitstream Vera, which
has only accented letters: in the engine's PDF and in Chromium's every accent is on its letter, and along the line every glyph is within 0.25 pt of the same place. Where neither the letter with its
accent nor the accent is in the font (`q` and U+0301 in Vera), both take letter and accent from another font, though not from the same one. What differed before still does: the height of a cell
of upright vertical text, that of its spaces above all, and the width of the synthesized small capitals. Poppler and PDFium draw the pages alike.

Tests: `ComposedLettersTests`, `CharacterUnitsTests`, `CombiningSequencesTests`, `ParagraphFallbackTests`, `CombiningMarkLayoutTests`, `SvgTextCombiningMarkTests`, `SimulatedStyleTextPlacementTests`,
`TextMeasurementTests`, `TextRunLayoutTests`, `PathTextTests`, `InkCrossingsTests`, `SvgTextTests`, `TextTests` (Skia), `FirstLetterPseudoElementIntegrationTests`, `CssNamedStringEngineTests`,
`CssContentEngineTests`. Changed expectation: `SvgTextFontFallbackTests.CombiningMarkAndVariationSelector_StayWithTheirBase` had `Á`, written with a combining acute, in the first font, which has the
letter only, and wanted the accent to be drawn as its missing-glyph box. By the cluster matching of CSS Fonts 4 the letter and its accent go to the next font, which can draw both; that no
mark is ever sent to another font without its letter still holds and is still tested.
