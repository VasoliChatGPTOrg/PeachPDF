# In-flow content is painted in document order where nothing overlaps

`<p>a</p><div><p>b</p></div><p>c</p>` wrote "b a c" into the page. `PaintLayer` paints a participant whole, text included, so its block pass put the text of every
list, table and quotation ahead of the plain paragraphs before it. The page looked right; extraction, search and copying read it in that order.

`FlowPaintsInDocumentOrder` now paints the in-flow participants of a layer in tree order when the order cannot be seen: no float is among them, and nothing a block
paints besides text (background, border, outline, shadow, image) reaches inline content that comes before it. Otherwise the block, float and inline passes stay.

Still open: with a float in the layer, or with such an overlap, the text of the blocks still comes first. The full Appendix E order needs the backgrounds of
blocks and their text in separate walks.
