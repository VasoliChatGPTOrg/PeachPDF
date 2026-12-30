# An svg without a viewBox

`SvgRenderer.RenderInto` treated the `width` and `height` of a document without a `viewBox` as one, fitted and centered by `preserveAspectRatio`. An image of 100 x 50 in a box of another shape
was letterboxed where browsers stretch it, and an inline `<svg>` whose CSS size differs from its attributes was scaled. A document with no size at all was drawn with a user unit of one point.

`ViewBoxOf` and `ViewportTransformOf` decide it now, for painting and for links alike. The callers say whether the document is an image or a viewport of the page itself
(`viewportPx`, the size of the box in CSS px); only the first is scaled. A document that states no size is built again for its place (`SvgDocument.ForViewport`) for `<img>`, `<object>` and
`border-image` too, not only for backgrounds, so percentages in it resolve. For an inline `<svg>` they resolve against the CSS size before the attributes.
