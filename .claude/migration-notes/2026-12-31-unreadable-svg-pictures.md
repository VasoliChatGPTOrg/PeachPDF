# An SVG picture that cannot be read

**Before:** a picture whose SVG is not well-formed XML ended the render with an `HtmlRenderException`. An XML document that is not SVG took an empty place of 300 by 150 pixels.

**Now:** both are broken images, like a raster that cannot be decoded: an `<img>` shows its `alt` text, `content`, `list-style-image` and backgrounds show nothing, and the document is rendered.

**Checked:** `BackgroundImageSvgIntegrationTests.SvgThatCannotBeRead_IsNothing`.
