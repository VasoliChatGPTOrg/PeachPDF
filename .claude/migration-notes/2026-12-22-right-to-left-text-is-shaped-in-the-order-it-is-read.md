# Hebrew and the other right-to-left scripts are shaped like Arabic

The letters of every right-to-left script now go to the font in the order they are read. Vowel points stand under their own letters, and a font's kerning pairs and ligatures apply, so a Hebrew line can be a little narrower or wider, and line breaks and page breaks can come elsewhere. A word that is cut with an ellipsis keeps the letters at the start of the line. The words of a `vertical-rl` paragraph with `direction: rtl` no longer run backwards.

The marks of a letter look the same in whichever canonically equivalent order the document has them.

`PeachDrawing.Text`: `Bidi.Mirror` keeps a grapheme cluster whole, where it used to reverse single characters. To shape a run of a right-to-left script, pass its text as it is and set `ShapeSettings.ReverseForDisplay`. The clusters of the glyphs of a run are not always in ascending order, and a mark that a ligature passes over has an empty cluster.
