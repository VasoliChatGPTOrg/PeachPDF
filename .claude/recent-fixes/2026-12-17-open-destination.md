# Opening a PDF at a page and point other than the first page

`PdfComposer.SetOpenDestination(pageIndex, topPoints)` writes the catalog's `/OpenAction` as a destination on the
named page (BookProof needed it for an EPUB's initial reading location). The point is in the canvas units of
`AddPage`, top down, and is flipped against the page height and scaled by the page's `ContentScale` exactly as
`AddBookmarks` does for an outline entry, so the two land on the same place.

- Without `OpenAction` the destination is `/XYZ null top null`: the viewer keeps its own left and zoom. With
  `FitWidth` it is `/FitH top`, with `FitPage` `/Fit` on that page. `Print` stays a named action: a print dialog is
  what the author asked to run, and `/OpenAction` holds one entry.
- A destination array is not an action, so a PDF/A or PDF/X file may carry it; `Configure`'s refusal of `Print`
  there is unchanged.
- An index past the pages added by the time the file is saved is ignored rather than throwing at save, since the
  caller sets it before or after adding pages; a negative one throws at once.

Tests: `PdfViewerSettingsTests` (the three `AnOpenDestination_*` cases).
