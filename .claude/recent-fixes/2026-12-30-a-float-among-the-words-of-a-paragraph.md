# A float among the words of a paragraph

Found by comparing the place of every word of 60 generated documents with floated pictures against Chromium. Six separate causes:

- A floated `<img>`/`<svg>` among text got the block wrapper every blockified picture gets (`DomParser.CorrectReplacedElementBoxes`), which cut the paragraph in two. Among blocks the wrapper stays.
- `CorrectTextBoxes` judged white space by its direct siblings, so the space beside a float (or an absolute box, or a `<script>`) was dropped as if it stood beside a block. It now looks at the nearest boxes of the flow, and `DomUtils.GetPreviousContainingBlockSibling` does the same for the space a text box begins with.
- The line start beside a left float left out `text-indent` (`StepBesideLeftFloat`, `ShiftLineBesideFloat`, `ShiftEmptyLineBelowCrowdingFloats`): the line box begins at the float, so the indent is added to the edge of the float.
- What is written together counts the floats inside it that the line has room for (`WidthGluedAfterBox`).
- Two floats were compared by the border box top of the second, which put it into the bottom margin of the first (`CssFloatCoordinates.OuterTop`, `InnerTop`).
- The block around a floated picture ended the chain of adjoining top margins, and a second one took the place of the first one's empty line (`IsBlockAroundAnOutOfFlowBox`).

What still differs in those documents is rounding in Chromium, a picture with margins that ends within a few pixels of the page foot (Chromium sends it to the next page although it fits), and the margin of a float at the top of a page, which is cut off here on purpose.
