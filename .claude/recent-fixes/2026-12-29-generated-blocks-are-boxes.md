# Generated content that is a block has the box of a block

A `::before` or `::after` holds its words itself, where an element has a child box for its text. An inline one is right that way. One that is a box of its own (a
block, a float, an absolutely positioned or inline-block one) was measured and painted as if it were inline: the background and border were drawn round the text of
each line, an auto width was the length of the text on one line, the start and end edges were counted a second time on the first line, an inline-block did not
align or wrap its text, and one with `display: flex` or `grid` showed no text, since those lay out the boxes inside them. The round badge with a step number that
books use (`li::before { position: absolute; width: 18pt; height: 18pt; line-height: 18pt; border-radius: 50% }`) showed all of it.

`CssBox.IsGeneratedBlockOfText` names such a box, and the places that asked only whether a box has words now ask that too. For a flex or grid container
`CssContentEngine.ApplyContent` puts the text into a box inside it. `GeneratedBlockBoxTests` compares each shape with an element that has the same style.

Not covered: `display: table` on generated content.
