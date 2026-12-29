# The looks of text elements, quotation marks by language, and content in the left margin

Three differences from Chromium's print of the same pages.

`mark`, `dfn`, `abbr[title]`, `listing` and `xmp` had no rules in `CssDefaults`, and `fieldset` had no border although the documentation said so. They now have those of the
HTML Standard's rendering section. The keyword font sizes on paper stay as they are: their steps are decided and have tests of their own.

`quotes` had one pair, « », as its initial value in every language. It is now `auto` (css-content-3) and `LanguageQuotes` holds the CLDR marks by language, looked up by the
longest prefix of the tag. `auto` stays the computed value, so the language is that of the element the mark is generated for, not of the one the value was inherited
from. Every recorded style dump changed with it: with the old initial value put back and nothing else, all of the old records match.

The page clip begins at the left edge of the page area and ends at the right edge of the sheet, so whatever hangs in the left margin was cut off; outside list markers
had an exception of their own. `PagePainter` now gives the painter the left edge of the sheet (`PageSheetLeft`) and the clip begins there. Top and bottom keep the page area, since
what lies there belongs to another page. The region of a partial paint still narrows both sides.
