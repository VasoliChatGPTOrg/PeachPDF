# A float that has no room at the foot of a page begins on the next one

A floated picture that did not fit was drawn at the top of the next page over the text there, while the lines of the page before stood indented beside
nothing. Its line went to the next page (`PushLineBelowThePageFoot`, or a break record), but the float kept the place it was given, and that place is
what the text goes round.

A float among text is placed again at the top of the page its first line went to (`PageThatHoldsAllOf` in `FlowFloatChild`); words moved aside for it go
back. A float among blocks whose record stops before any of its content (`BreaksBeforeAnyContent`) is laid out from the start on the next page instead of
being resumed there. The record is asked, because a box that was never reached holds words that do not say they are waiting.

A float that keeps a line on the page, a caption above its picture for example, stays and goes on across the break.
