# A block pulled above the top of its column is not painted

`<div style="columns: 2"><p>text</p><div style="margin-top: -200pt">...</div></div>`: the second block begins above the multi-column container, on the same page.
Content that extends outside a column box overflows visibly and is not clipped to it (css-multicol-1 §8.1), and Chromium paints the block there. This engine
paints only the part of it that lies inside the column.

The geometry of a column is handed to the emitter with the region the column fills (`FragmentEmitter.RecordCapturedInstance`), and what does not overlap the region
belongs to no fragment. The region's end is extended to content that overflows the column's foot. Extending its start the same way is not a matter of one
minimum: a block that continues from the column before can still state a place above this column, and would be painted in both.

A block pulled up to an *earlier page* is painted: the page is opened again for it and read from the boxes themselves.

Left out because negative margins that reach beyond the start of a multi-column container are rare in documents made for paged output, and nothing in the flow
around the block depends on it.
