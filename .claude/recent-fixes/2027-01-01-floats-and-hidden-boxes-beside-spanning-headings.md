# Floats and hidden boxes beside spanning headings, and cards that hide their overflow

- `CssLayoutEngineColumns` cuts the children of a container into runs and spanning boxes, and `CssBox.LayoutBlockChildren` ends a run where it meets a spanning box. The two counted
  different children: a `display: none` element, a float or an absolutely placed box beside a spanner made a run for one and not for the other, and the index ran past the segments. Both ask
  `IsInTheFlowOfColumns` and `HasColumnContentBetween` now. 108 of 176 combinations threw.
- Floats with nothing else between two spanners are a run of their own (`AddFloatsThatStandAlone`). A run knows only its own floats (`FloatsOfTheRunOf`): rolling back the floats of the whole
  container wiped those of an earlier run.
- A run ends at its spanner only after the floats it left to the next column (`StopsForTheFloatsAlone` before the handoff), and the column that holds nothing but those floats has to hand over
  to the spanner itself (`StopsBeforeTheSpanBehind`). A record that owes only floats names a child behind them, so the segment to go on in is the one before a spanner it names.
- The height of a run includes its floats only where a spanner follows. At the end of the container they are in its own height already.
- A float higher than what is left of the page goes to the next one (`FreshPageBandHeight`), not in nested columns: there the next column is on the same page and the float was carried on
  until it was lost (`NestedWideFloatClaimTests` found that).
- The margin behind a forced break was lost in columns because the top of the next page was put over the place the record stated. The record says itself whether the break was forced
  (`EscapesNestedFragmentainer`). `BeginsOnTheNextPage` looked only at the value of the box itself and took a break forced by its first child for a lack of room.
- `ApplyHeight` let a flex or grid item that is a scroll container grow with its broken content. Since `GrowCutLine`, `GrowCutItem` and `GrowCutRow` do that and move what is below by the
  difference, the item had already grown when they measured it, and the next row was printed over it. The arm stays for items in columns, which those methods leave alone.
- Not changed: a float of a stated height is not divided between columns as Chromium does.
