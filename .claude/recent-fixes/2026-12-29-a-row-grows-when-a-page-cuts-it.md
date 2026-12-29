# A grid row or flex line grows when a page boundary cuts it

An item's height is pinned before its content is laid out for real, and what is below it is placed from that height. A boundary in the item leaves room unused
above it, so the content ended up to a line lower than the item did, and its last line stood over the next row.

Once the items of a cut row are finished, `ItemContentCommit.BottomWithBreaks` says where each ends. The row grows by the difference
(`CssLayoutEngineGrid.GrowCutRow`, `CssLayoutEngineFlex.GrowCutLine` and `GrowCutItem`). The new height is pinned again, because the height pass of every
ancestor puts the pinned value back.

`LineRelocation.MoveBelow` moves the rows below. A row that was already moved to the top of the next page has room above it, so what the last walk added is
taken back first and the walk is run again. `ShiftLinesBelow` of the per-page flex reflow uses the same and had the same defect.

The height of an item with one of its own, a `max-height`, a shrunk flex size or a row of a fixed size stays. So does everything in a column, where the
coordinates of the pieces do not follow one another.
