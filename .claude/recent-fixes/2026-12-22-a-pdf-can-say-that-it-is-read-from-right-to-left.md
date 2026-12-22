# A PDF can say that it is read from right to left

`PdfViewerOptions.ReadsRightToLeft` (in `PeachDrawing.PDF` and in `PeachPDF`) writes `/Direction /R2L` into the catalog's viewer preferences. A viewer
that shows two pages beside each other then puts the earlier one on the right, as in a Hebrew or Arabic book, and the first page of a book with a
cover on the left of its spread. Nothing else in the file changes: neither the order of the pages nor their numbers nor the margins.

- It is a flag, not an enum: left to right is what a file without the entry says, so a second value would only write the default.
- The options of `PeachPDF` are mapped to the writer's in two places, `EngineOptions.ToEngine` and `PdfGenerator.MergeViewerOptions` (which adds what
  a script asked for). A property left out of either is lost without an error; `EngineOptionsParityTests.ViewerOptions_MapsEveryProperty` covers the
  first.
- The generator does not set it from the direction of the root element: the pages of a right-to-left document may still be bound on the left, and
  `@page :left`/`:right` take the first page as a right-hand one.
