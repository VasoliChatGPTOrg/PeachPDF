# The legend is in the fieldset's border

`DomParser.SetLegendsIntoBorders` gives the fieldset the two boxes the HTML Standard describes (section 15.3.13): one for the legend and one for the rest. The legend's is an anonymous flex container with a
negative top margin of the border and the padding and a `min-height` of the border, so shrink-to-fit width, `auto` margins, `align` and the centring in a thick border are those of flex layout and need no
layout code of their own. The content's is a `flow-root` with the fieldset's top padding; the padding stays on the fieldset as well, beneath the legend, because a declared `height` does not include it.

The painter lowers the decoration rectangle by half of what the legend is higher than the border and clips the border out behind the legend. Only the fragment that has the top border does.

An anonymous box that holds nothing but a float was not counted in its parent's height (`UnwrapSoleFloatChild` and the last-child walk). A `flow-root` one contains the float, and is counted now.

Checked against Chromium: ten pages of fieldsets (thick and rounded borders, right to left, tables, columns, page breaks). `FieldsetLegendTests`.
