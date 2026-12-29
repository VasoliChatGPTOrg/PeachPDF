# Text that ends at the foot of a page is on that page

A word stays on a page when the word fits, and the leading below it may reach past the foot. The box around it then ended in the next slot, so a forced
break behind it went one slot too far. The slot between held nothing and was left out of the output, and its page number was missing.

`CssBox.SlotItsTextEndsIn` asks the last line for the bottom of its text, both for the target of a forced break and for the slot the pass is filling after
the box. Because of the second, a paragraph behind such text begins at the top of the next page instead of below the leading that hung over.

It answers with the bottom of the box where there is padding, a border or a relative offset below the text, as those may be painted on the next page.
