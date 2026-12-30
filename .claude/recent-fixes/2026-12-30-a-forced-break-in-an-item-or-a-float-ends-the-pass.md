# A forced break in an item or a float ends the pass

A forced page break was carried out by placement: the box is put at the top of the next page and the pass goes on there. In a flex or grid item that left no
record of the break, so the line or row was not made higher (`GrowCutLine` runs for a line that was resumed), and what followed the container stayed on the page
the break had left. The items beside it were laid out by a pass that had already stepped on.

The arm in `ResolveBlockChildOffset` that states the break as a record for columns now also does so in an item, in a float and in a row under a repeated header.
Not in the main pass: the placement of notes that go on past a `break-before: right` counts on it.
