# A block inside an inline is not split

`CorrectBlockSplitBadBox` splits an inline at the block inside it. Where that block had an inline around a block of its own, it was split too, although
only inlines are: `<span><section>one <i><div>two</div></i></section></span>` left "one" in a border of its own and "two" outside it. A block goes to
the parent whole now, and the walk of `CorrectBlockInsideInline` over the children of the parent corrects what is inside it.

It showed with footnotes made of paragraphs: the pieces of the note were no longer the element with `float: footnote`, and the note stayed in the text.
