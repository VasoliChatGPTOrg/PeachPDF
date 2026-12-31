# Counter styles outside their ranges, page margins without room

**Before:** `lower-roman` wrote 4000 as `m(v)` and threw from 10000 on; `georgian` wrote 20 with the letter of 80; `hiragana` had small letters for some numbers. Page margins as large as the sheet gave a PDF
without pages.

**Now:** a number outside the range of a style is decimal, and the letters are those of CSS Counter Styles 3. Page margins that leave no room in a direction are dropped in that direction. A `size` below one
point is dropped. `:has()` inside `:has()` makes the selector invalid. Lengths end at 2^25 pixels.

**Checked:** `PredefinedCounterStyleTests`, `PageMarginsWithoutRoomTests`, `DamagedStylesAndAddressesTests`; the counters against Chromium.
