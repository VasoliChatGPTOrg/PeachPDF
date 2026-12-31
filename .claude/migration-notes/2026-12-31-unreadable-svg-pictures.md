# An SVG picture that cannot be read

**Before:** a picture whose SVG is not well-formed XML ended the render with an `HtmlRenderException`. An XML document that is not SVG took an empty place of 300 by 150 pixels.

**Now:** both are broken images, like a raster that cannot be decoded: an `<img>` shows its `alt` text, `content` and backgrounds show nothing, and the document is rendered. A list item whose `list-style-image` cannot be read, a
missing file included, has the mark of its `list-style-type`; it had none.

**Checked:** `BackgroundImageSvgIntegrationTests.SvgThatCannotBeRead_IsNothing`, `ListStyleImageIntegrationTests.ListStyleImage_ThatCannotBeRead_LeavesTheMarkOfTheType`.
