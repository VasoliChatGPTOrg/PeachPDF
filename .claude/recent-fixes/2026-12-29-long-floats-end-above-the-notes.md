# A float that goes over a page ends above the notes of each

The text of a float longer than a page ran through the footnotes. Two causes:

A float is laid out whole by the pass of its first page. The notes of the pages behind are decided when those pages are filled, and running that page's own pass
again does not move the float. The driver now notes the floats that go over a page (`RecordFloatOverPages`) and goes back to the pass that placed one when it
reaches into notes that need room (`PassOfTheFloatsInTheNotesOf`). The room decided so far is kept, as for any pass that is run again.

A float among inline content, and one that is alone in its block, is laid out unbroken with no fragmentainer. Its lines were pushed over the foot of the page
only (`PushLineBelowThePageFoot`), and a table in it had the whole page. `HtmlContainerInt.UnbrokenIn` names the page pass around such content, so both can
ask for the room at the foot. It is null in a note.

An inline-block longer than a page is still sliced where it is, notes or not.
