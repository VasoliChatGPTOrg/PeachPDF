# Widows between columns that cannot be higher

`widows` was kept in columns only by making them higher, which balanced columns with room on the page can be. In full columns (`column-fill: auto`, or a container over several pages) one line stood alone at the top of the next column.

A fill now reports the paragraphs that ended with too few lines in a column, and the run is filled again with a limit of lines for them in the column before (`FragmentainerContext.MostLines`). It is the same answer the page grid gives with the rewind of a pass, but a fill is repeated whole anyway. A limit of zero sends the paragraph to the next column through the ordinary `orphans` rule, with its heading and the frames it begins. Where the column before is on the previous page, the pass is rewound as on the page grid; the record of that column is a snapshot, so the lines are taken out of it (`BoxGeometrySnapshot.ForgetLines`), and a ruby or an inline-block on them with its whole content.

Columns before a `column-span: all` box are balanced with `column-fill: auto` as well (css-multicol-1 section 6.1).
