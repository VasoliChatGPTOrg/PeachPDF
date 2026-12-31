# Attributes that mean a style, and the borders of header groups

**Before:** `width`, `height`, `bgcolor`, `background`, `border`, `bordercolor`, `color`, `hspace`, `vspace`, `valign` and `nowrap` applied to any element. `<font size>` took CSS keywords and lengths.
The lines of `border` on a table were `#dfdfdf`. `rules` drew the lines of groups only, `frame` nothing. The outer borders of `thead` and `tfoot` in a collapsed table were not drawn.

**Now:** each attribute applies to the elements the HTML Standard names; put the size or colour of a `p` or a `div` into CSS. `<font size>` is a step from 1 to 7, or relative to 3. The lines of `border`
are gray, those of a cell without a colour have the colour of its text. `rules` and `frame` draw what they state. The borders of `thead` and `tfoot` are drawn, and take their room.

**Checked:** computed styles of 45 elements with every attribute, and the pages of the samples, against Chromium.
