# An inline element around a block is broken in one pass

`DomParser.CorrectBlockInsideInline` used to hoist one block at a time out of the innermost inline and run again over what it had made. With nested inlines the pieces of the outer elements were made from boxes the earlier rounds had already emptied or moved, so words ended up in a bare inline beside blocks, which nothing measures.

`DomParser.BlockInInline.cs` walks the inline content once instead, keeping the chain of inline elements that are open. A block closes the line that is being filled and every open element in it; the next thing that belongs in a line opens them again. The element's own box is its first piece (its bookmark, counters and named strings exist once), and the run around its blocks is a box of the element with `HoldsTheBlocksOfAnInline` set, whose edges, background and size are the initial ones. `InteractionRestyler` takes them off again after it has applied a change of state, also after the single text properties, since those include colors that follow `currentcolor`.

## Empty inlines are words

An empty inline with edges has a `CssRectWord` with `StandsForAnEmptyInline` and no text, so that wrapping, alignment, bidi and the rectangles of inline boxes work without a case for it. What asks for the previous word of a line, for the text at its end or for the start of a line has to look past it: `HoldsNoContentYet`, `LastContentWordOf`. Painters, decorations and text extraction skip it.

## The width of a vertical box is known after its layout

`MeasureWords`, which every intrinsic width starts with, lays a box of vertical text with an automatic width out once per layout generation (`CssBox.VerticalFlowWidth`) and the measures use that. While it runs the property holds the room there is, because a float asks for its own fit-content width during its layout.
