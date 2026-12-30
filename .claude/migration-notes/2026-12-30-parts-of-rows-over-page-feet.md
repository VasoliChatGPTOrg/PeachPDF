# Parts of rows over page feet

**Before:** what follows a table, a flex container or a grid that goes on over a page could stand too low, or on another page after a blank rest, or over a float that went on. A line that only
an empty sized inline-block makes higher was left over the foot of the page. A margin at the head of a page inside a grid or flex item or a `flow-root` box was dropped. A
ruby annotation in the first line of a footnote's continued part was not drawn.

**Now:** each is where a browser has it; the margin is kept where it cannot leave its box.

**Checked:** `PartsOfARowGoOnTests`, against the places in Chromium's PDF, and 600 random nested documents of which none loses or doubles text.
