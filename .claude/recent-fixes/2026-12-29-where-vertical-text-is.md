# Where vertical text is

`HtmlDocument.TextRuns` left out every line of a vertical writing mode, so a vertical book had no text to select, find or copy, and a consumer that reads the page
of a heading or of an index entry from the runs found none.

A run of a vertical line has the same members as any other, read along the line: `IsVertical` is set, `CharacterOffsets` are y coordinates, `Baseline` is the x of the middle
of the text and `Ascent`/`Descent` reach right and left of it. The middle was chosen and not the alphabetic baseline because upright characters have none, and
because with it `Baseline`, `Ascent` and `Descent` describe the strip the text takes whichever way it is turned.

`TextRunCollector` measures a word along its height: turned words by their shaped advances, upright ones by the step the painter stacks them with
(`UprightAdvances` must stay in step with `EnumerateUprightGlyphPlacements` and `NaturalWordSize`). `sideways-lr` reads upwards, so its offsets decrease.

Everything that asks the runs a question goes through the four edges `TextRun` gives (`LineStart`, `LineEnd`, `CrossStart`, `CrossEnd`) and `RectOf`. A page that has lines of both
kinds is asked for the nearest line of each kind and the point goes to the nearer one, since "level with a line" means nothing between the two.
`SelectionMovement` takes the text in stretches of lines that run the same way for the same reason.

`FragmentPainter` fills a highlight and clips its colours along y in a vertical line, and draws `text-shadow` there: a turned run is drawn in a turned space, so the
offsets, which are the page's, are turned back.
