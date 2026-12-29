# Text runs of vertical lines

**Before:** `HtmlDocument.TextRuns` had no run for a line of `writing-mode: vertical-rl`, `vertical-lr`, `sideways-rl` or `sideways-lr`. `HitTest`, `FindText`, `GetText`, the selection and
the highlights did not see that text, and `text-shadow` was not drawn in it.

**Now:** such a line is a run with `TextRun.IsVertical` set, and all of these work on it. In such a run `CharacterOffsets` are y coordinates and `Baseline` is an x coordinate,
so code that builds rectangles from them itself has to look at `IsVertical`; `GetSelectionRects` and `Bounds` need no change. Text that was found nowhere before is now in the
list, so run indices of a document that has vertical text differ. `text-shadow` is drawn in vertical text.

**Checked:** `VerticalTextGeometryTests` (each character against the pixels drawn, all modes, both orientations), `CanvasTextTests` for ranges.
