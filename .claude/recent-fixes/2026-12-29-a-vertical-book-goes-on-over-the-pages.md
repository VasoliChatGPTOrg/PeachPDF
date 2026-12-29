# A vertical book goes on over the pages

A document with `html { writing-mode: vertical-rl }` printed its first page only: a vertical box was one unit to the page breaker, and what did not fit was cut off.

**Pages.** `CssBox.VerticalPages.cs` lays such a flow out once, along an endless block axis, and `VerticalColumnFlow` (which already filled the strips of a vertical
multi-column box) cuts it into pages or into the columns of the pages. The cost grows with the length of the book and not with its square. `VerticalColumnFlow.Tables.cs` cuts
a table between its rows and repeats its groups; `VerticalColumnFlow.Columns.cs` goes on in the columns of the next page; `VerticalFootnotePlan` reserves the
block-end side of a page for its notes and carries the rest of a long note on.

**Extents.** `CssBox.VerticalExtent.cs` answers how long the lines of a box are. A block fills its container along its lines, so tables, flex rows, pictures and
empty blocks no longer take the horizontal page's width for it. `text-indent` works in vertical lines.

**Default margins.** `StyleCarrier.TurnDefaultMargins` moves the user-agent margins to the block and inline sides of the inherited writing mode, before the author's
declarations. Logical declarations in the user-agent sheet are no way to do this: they would win over an author's physical margin.

**Marks and fonts.** A list mark was measured and painted with the first font only, so a number in letters that font lacks was invisible, in horizontal text too. The text
of page margin boxes had the same defect. Parts of one line from different fonts stood on baselines that differed by the rounding of each font's height.

**Collapsed borders** are kept beside the boxes, and did not follow a table that was moved after its layout (`text-align`, auto margins, a page break).

The first margin of the first paragraph in columns was counted twice, in horizontal text too.

`VerticalBookTests` checks for a set of documents that every word is printed once, inside its page and over no other. Six hundred random documents were checked the same way.
What is left is in [the accepted gap](../accepted-gaps/no-vertical-writing-mode-layout.md).
