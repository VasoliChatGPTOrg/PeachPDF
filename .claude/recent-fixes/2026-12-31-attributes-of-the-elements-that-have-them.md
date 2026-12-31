# The attributes that mean a style belong to certain elements

`DomParser.TranslateAttributes` looked at the name of an attribute and not at the element. A book converted from Mobipocket has `<p height="1em" width="0">` on every paragraph; each was laid out as
wide and as high as stated, so all its lines lay over each other. The converse failed as well: `<font size="5">` was compared with the CSS keywords and meant nothing.

The method now stands in `DomParser.PresentationalHints.cs`, one set of elements per attribute, from the HTML Standard's section 15 and from the computed styles of 45 elements with every attribute in
Chromium. The standard's own parsers replace the CSS ones: dimension values (the number a text begins with; `1em` is `1px`, `2*` nothing), legacy colours (`ffcc00`, `chucknorris`), legacy font sizes.
They are lenient where CSS is strict and strict where CSS is not, so a CSS parser is the wrong one in both directions. Elements of SVG keep their own reading: `width` there is a CSS length.

Differences from Chromium kept: the `border` of a table is drawn solid (tests state it), `cellpadding="5%"` is 5px, as the standard has it.

`rules` and `frame` are complete now. The cells take their lines from the nearest table in their own cascade, as `border` and `cellpadding` already did; `rules="none"` collapses the borders too, which
the standard and Chromium say and one test had the other way round. The user agent sheet had `#dfdfdf` for the borders of tables and cells. It showed in no browser; tables are `gray` and a cell's
border without a colour is `currentcolor`.
