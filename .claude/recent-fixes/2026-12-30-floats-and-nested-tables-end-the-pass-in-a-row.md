# Floats and nested tables end the pass in a row

A row under a repeated header is either continued by the next pass, which reserves the room of the header, or laid out in one go and cut into strips that are
moved down. A float and a nested table with a header of its own were placed at page edges in the second way, but nothing moves them with the strips.

They now use the first way. A cell that is done but for a float ends with a token past its last child. A nested table stops before the row that has no room
(`EndsThePassAtTheFootOfAPage`, `TableRowCursor.StopBefore`), also before its first row; the cell then breaks before the table, with the heading above it.

A box whose content had taken the pass to the next page was not recognised as one that begins there: `FragmentainerContext.OpenedAtSlot` tells a pass that
stepped on from one that opened with that page. Without it a table that already stands under the header is sent on once more, and the header is drawn twice.

A table that stops before its first row has no proxy of its header. `RestoreStructureFromAnyPreviousRun` found detached groups by their proxies only, so the
header was lost for the rest of the document; it now also reads what the run before settled (`TableSetup`).

A float on a line that keeps fewer than `orphans` lines is sent on by the line (`BelongsOnTheNextPage`): the block mover moved it below the line's own place.
