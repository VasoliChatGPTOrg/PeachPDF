# Words of two directions are not kerned together

A Latin word with a comma behind it, in a right-to-left line, ended 0.07 pt before the edge of the line (10 pt Source Sans, whose pair `t,` is opened by 7
units). The comma takes the direction of the line and stands at the left end of the word, so nothing follows the `t` on its right.

`CssBox.KerningWithNextWord` adds the kerning of two words that touch to the width of the first one. It asked for the same font, no space and no letter
spacing, but not for the same embedding level, although `ParseToWords` splits a text into words where the level changes. Text is shaped run by run, and a run
has one level (UAX #9, HarfBuzz and browsers do the same), so words of two levels now have no pair between them.

The test compares the width of `Kant,` in both directions with the widths of its parts. In a left-to-right line both have one level and are kerned as before.
