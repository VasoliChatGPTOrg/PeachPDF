# Floats in multi-column text

**Before:** a float longer than its column overflowed it. A picture floated in a paragraph that had no room in its column went to the next page. A flex or grid box over the columns of more than one page could add pages with an empty frame.

**Now:** a float goes on in the next column with the text beside it. Columns with a float in them work in a table cell, too. A picture without room goes to the next column, and the text after it fills the one it left. The frame of a flex or grid box ends with its content. A document can have fewer pages.

**Checked:** `FloatsOverColumnsTests`; the same pages printed by Chromium; 600 random documents in two columns (blank pages in 40 of them before, in none now).
