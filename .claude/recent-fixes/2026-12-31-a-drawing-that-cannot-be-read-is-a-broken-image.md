# A drawing that cannot be read is a broken image

`ImageLoadHandler.LoadSvgFromStream` threw for an SVG that is not well-formed XML, and the whole render with it: one `xlink:href` without its namespace declaration, or one `&nbsp;`, in one picture of a book left no PDF at all.
A raster of unknown bytes was a broken image all along. The drawing is one now too, and so is an XML document whose root is no `<svg>` (an error page kept under the picture's name), which had taken an empty 300 by 150 pixels.
