# What goes to the next page together

- `EarlyBreak` names one box to break before (`BeforeBox`) and the run of headings that goes along. The box that *begins* with the run has to be the one that is
  moved, otherwise its background leaves an empty strip at the foot. `BreakPropagation` answers that in both directions now: `AnchorForBreakBefore` for a box whose
  first child goes on, `HeadAtTheEndOf` for a heading that is the last child of the box *before* (`<div><h2></div><p>`), which is most headings in EPUB files.
- A pass is laid out again from its entry (`RequestPassRewind`) when a later box needs more of the page. What had been moved in that pass was forgotten with it: the
  words of a table that had gone on were lost, or printed under others. `_movedInAPass` records each move, and `RepeatTheMovesOfPass` applies those of the entry
  again. A box that gave up its `break-inside: avoid` has to give it up again too (`NoteThatItGaveUpItsAvoid`), else the passes alternate for ever.
- `ResumeAt(null, top)` is used up by the first layout of the box, and in a table or flex item that is a measurement. `BeginAtInThePassRunAgain` holds the place until
  a layout that fragments.
- A box laid out again at a later top needs the cursor to step *back* too (`StepBackTo` in `DriveBlockChildPass`), or a table in it takes the page for already begun
  and does not repeat its header.
- Columns end below their lines and not below the letters on them: `LineBottom` is the ink, half a leading short. It showed only where the first column is the
  longest, because the share of an even division hid it otherwise. At the foot of the page that half leading is cut, so the value is limited by the page and not by
  the balanced height of the column.
- `Length.ToString` wrote `0%` as `0`. In `flex: 1 0 0%` that made a percentage basis a length, which the content width of a row may use (a percentage may not).
- Found by 20000 random documents on a page of ten lines, counting words that are lost, doubled or over each other (none left), and by places against Chromium. Not
  changed: a paragraph of three lines goes on whole with `orphans` and `widows` of 2, in flex and grid items too, where Chromium ignores `widows`.
