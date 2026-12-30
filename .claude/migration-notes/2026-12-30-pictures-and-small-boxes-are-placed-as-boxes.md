# Pictures and small boxes are placed as boxes

**Before:** the line around an `inline-block` was as high as its text, not as its margin box. An absolutely positioned picture with a height in percent, a picture with `width: 100%` in a float, a cell or an inline-block, and a picture with `flex: 1` in a column without a height were not drawn or far too large. Automatic margins, `right` and `bottom` margins of positioned boxes were left out. `box-sizing: border-box` had no effect on a picture. Flex items with minimums and maximums shared the room differently from browsers. An inline table stood on its last row.

**Now:** all of these are laid out as in Chromium. Lines with inline-blocks can be higher or lower than before, and pages can break at other places.

**Checked:** `PictureAndSmallBoxGeometryTests`, `SmallBoxesAmongWordsTests`, `FlexColumnReplacedMinimumTests`.
