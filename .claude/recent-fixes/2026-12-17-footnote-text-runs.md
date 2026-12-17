# Footnote text is reported in the text runs

`TextRunCollector.Collect` walked only `FragmentainerFragment.Root`, so the text of a page's footnote area was drawn but
never reported: `HtmlDocument.TextRuns` had no footnotes, and a host could not select, copy, find or locate them
(BookProof's print checked footnote text in the PDF only, for want of it).

The footnote bodies (`FootnoteAreaFragment.Bodies`) are laid out in the same fragmentainer-local space as the page's
content and painted inside the page's content transform (`PagePainter`), so the collector walks them with the page's
own `Frame` after its content: a page's notes follow its content in reading order, where they are drawn.

Not changed: margin boxes and vertical text are still left out. Tests: `TextGeometryTests`
(`AFootnote_IsReportedOnThePageOfItsCall_AfterThatPagesContent_WhereItIsDrawn`); PeachBrackets.Tests 2627 and
PeachBrackets.Engine.Tests 20909 pass.
