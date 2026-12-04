# An unset creation date is left out of the file

Before, a `PdfComposer` whose `PdfComposerOptions.CreationDate` was `null` still wrote `/CreationDate` with the time the composer was made, although the option says null leaves the date out, and so did PeachPDF for a document with no `PdfDocumentMetadata.CreationDate` and no `<meta name="date">`. Now the document information has no `/CreationDate` in that case. Set `CreationDate` (or `--pdf-creation-date` on the command line) to keep a date; PDF/A, PDF/UA and XMP output already required one, so they are unchanged.
