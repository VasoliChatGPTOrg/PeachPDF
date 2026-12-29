# A legend stays in the content of a flex, grid, multi-column or vertical fieldset

The HTML Standard moves `display`, the columns and the overflow of a `fieldset` to its anonymous content box, and the legend is in the border whatever they are. `SetLegendsIntoBorders` moves only the
overflow, and leaves a fieldset with a flex, grid or multi-column layout, or with vertical text, as it was: the legend is the first item.

A percentage `padding-top` of a fieldset with a legend is taken from the width of its content for the place of the legend, which then stands a few points too low.
