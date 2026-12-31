# Page margins without room, and sheets of no size

Margins that together are as large as the sheet gave a document without a page. `HtmlDocument.PlacePageArea` is now the one place that works out the page area for all three ways of printing, and it drops
the margins of a direction that leave less than `PageGeometryTable.SmallestPageArea`. The per-page table did the same already for pages of their own, and now also moves the content back to the left edge.
A `size` below that limit is an invalid declaration: a sheet 0.0001pt high gave a page for each such strip.
