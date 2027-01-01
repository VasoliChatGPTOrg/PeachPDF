# Low columns at the foot of a page

- The rules that move a child to the next column ask for something above it in this one (`i > start`): a box that begins a column has nowhere better to be. At the foot of a page it has, the
  higher columns of the next page. `FillColumns` therefore takes a whole column back when it holds only the beginning of something that stays in one piece
  (`HoldsOnlyWhatGoesOnWhole`), and the container goes on from where that column began. Only a run that begins on this page does so, so it happens once.
- The same place asks for a higher column when it holds nothing but headings (`HeightForWhatItsHeadingsAreOf`). The height is added up from the measurement pass; where that is not enough
  half a line more is tried, as for `orphans`.
- Columns in an item that is measured, a float or an `inline-block` are not on the page they are laid out at. `pageBudget` said so already, but each question about the page grid inside the
  fill (lines, edges, tables, paragraphs moved whole) still met the foot of the page that runs through them. `HtmlContainerInt.UndividedPage` answers all of them at once: while such
  columns are filled there is one page without an end.
- The marker of a list item is an out-of-flow child at index 0. Comparing `ResumeChildIndex` with the index of the first child that is not out of flow missed it where the marker is outside;
  `BreakPropagation.FirstInFlowChild` is the one to ask.
- A resumed container begins where its columns do (`ResumeTopOverride`): below a repeated header that is not the top of the page, and a spanning heading placed above it was not painted.
- Found with 7700 random documents on pages of ten lines (words lost, doubled or over each other: none left). Not changed: a heading stays with what follows it in columns, where Chromium
  reads `break-after: avoid` of a heading only if the document states it.
