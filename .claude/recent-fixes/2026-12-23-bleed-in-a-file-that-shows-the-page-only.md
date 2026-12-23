# Bleed in a file that shows the page only

`SetPrintBoxes(..., showPageOnly: true)` writes `/CropBox` = the page box beside the grown `/MediaBox`. Every reader measures and shows a page by its
crop box (`PdfPagePainter.Geometry` here, PDFium, MuPDF), so page sizes, link rectangles, text positions and rasters of such a file are those of the
same file without a bleed, and only `/BleedBox` and `/MediaBox` tell the print shop there is more.

The price is that `PdfPageSource.Paint` clips to the crop box and so drops the bleed. `PaintWithBleed` keeps the origin at the page's corner and only
widens the clip to `/BleedBox` ∩ `/MediaBox`; it does not move the page, so an imposition that translates to the trim corner works with either method.
