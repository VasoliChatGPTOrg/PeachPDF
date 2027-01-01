# What a percentage height is of

`CssLayoutEngine.ResolveDefiniteHeightValue` returns the height of a border box, limits applied, because that is what the boxes around it need. A dozen callers asked it for the base of a percentage and used the number as it was, with `ContainingBlock.Size.Height` as the fallback. The two sides of that `??` are not the same thing: `Size.Height` is the content height under `content-box` and the border box height under `border-box`. Of 105 sample documents with a percentage height in a padded box, 72 differed from Chromium.

`DefiniteContentHeightOf` and `ContentHeightOf` now give the content height in both cases, and every percentage asks them. Widths had the same flaw only under `border-box`, as `Size.Width` is the content width otherwise; `AvailableWidth` is the content width in both.

A button laid out as a block takes its width through `fit-content`. The rule stands in `ResolveCalcSizes`, which runs again while the keyword is being resolved with the width set to `auto`, so it has to leave a width alone that is parked already; without that it never ends.

An `inline-block` is registered on its own first line with its border box. Whoever asks that line for its edges gets the edges of the box. Two such readers were found by samples whose only content is absolutely positioned.
