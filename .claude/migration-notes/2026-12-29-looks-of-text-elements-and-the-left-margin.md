# Text elements, quotation marks and the left margin

**Before:** `mark`, `dfn`, `abbr[title]`, `listing` and `xmp` looked like the text around them, `fieldset` had no border or padding, and `q` had « » in every language. Content
that reached out of the page area to the left was cut off there.

**Now:** they have the HTML Standard's looks. The initial value of `quotes` is `auto`: `q`, `open-quote` and `close-quote` take the marks of the element's language, and “ ” ‘ ’ without
one. Content that hangs in the left margin is drawn, up to the edge of the sheet, as it was in the right margin.

**Checked:** `TextElementDefaultStylesTests`, `ContentInThePageMarginTests`, and printed pages beside Chromium's. `CssContentEngineTests` and `RunningElementPageCounterTests` asked for the old
marks. `q { quotes: "«" "»" }` keeps them; `fieldset { border: 0; padding: 0; margin: 0 }` and `mark { background: none }` keep the old looks. A document that hid something just outside
the page area on the left has to move it further away or hide it.
