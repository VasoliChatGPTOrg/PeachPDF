# `<legend>` is set into the border of its `fieldset`

**Before:** a block at the top of the content, as wide as the fieldset, below its padding.

**Now:** in the top border, as wide as its text, as in browsers. A fieldset with a legend is lower by the padding and the border. A style sheet that raised the legend with a negative margin has no effect now (the top margin of such a legend is ignored); `legend { float: left }` still makes it content.

**Checked:** `FieldsetLegendTests`.
