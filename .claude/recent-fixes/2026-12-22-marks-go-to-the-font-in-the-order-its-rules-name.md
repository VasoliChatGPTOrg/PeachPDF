# Marks go to the font in the order its rules name

A letter with several marks can be written in several orders that are canonically equivalent and have to look the same. A rule of a font names one of them, and it matched only when the text happened to have
that one: in NFC, which is what an editor or a browser's DOM often has, the vowel of a Hebrew letter comes before the dot of its shin, and the vowel of an Arabic letter before its shadda.

`MarkOrder` sorts the marks of every letter before the substitutions, by the places HarfBuzz gives them: the canonical combining class, but the letter's own dots before the vowels in Hebrew, the shadda before
the vowels in Arabic, and the Arabic signs that make another letter (hamza) before both (UTR #53). A grapheme joiner between two marks still keeps their order. The scripts whose syllables have an order of
their own (Khmer, the Universal Shaping Engine) are left to it.

- **Clusters.** The glyphs keep the places of their characters, so the clusters of a run no longer ascend everywhere. A ligature takes in the text from its first character to its last one, and a glyph that
  stands for a character in the middle of it (the vowel of the lam in a lam-alef) has an empty cluster. Before, the vowel was in both, and text copied from the PDF had it twice.
- **ToUnicode.** `CharacterMapInfo` can now say of one glyph that it stands for a character in one word and for no text in another, each with a code of its own. Before, the first of the two decided for both.
- **A mark on a mark over a ligature.** The vowels of two letters in one ligature were put on each other (`GposPositioner.AreOverOneLetter` keeps them apart): the tanwin of the alef in a lam-alef stood on the
  shadda of the lam.

**Traps.** `PlacedGlyph.ClusterStart` of the next glyph is not the end of this one's text; use `ClusterLength`, and `CharacterUnits.UnitsOf` for what belongs together.

**Evidence.** Against HarfBuzz 15: 938 texts of Hebrew and Thaana in the fonts of the test machine and 774 of marks in all their orders in Hebrew, Arabic, Latin and Cyrillic. All agree but those in fonts
without any OpenType table for them (Unifont), where HarfBuzz composes presentation forms and places the marks by their outlines, and those with two accents on one letter in Liberation Sans, whose `GDEF` table
calls the accents letters: HarfBuzz puts nothing on such a glyph, and the second accent stays at the pen, while here it stands on the first one, as before. No text in nine older sets that agreed before differs now.

Tests: `MarkOrderTests`, `MarkPlacementTests.TheMarksOfTwoLettersInALigature_DoNotStandOnEachOther`, `CharacterMapInfoLogicalTextTests.AddShapedText_AGlyphThatStandsForTextInOneWordOnly_HasACodeForEach`.
