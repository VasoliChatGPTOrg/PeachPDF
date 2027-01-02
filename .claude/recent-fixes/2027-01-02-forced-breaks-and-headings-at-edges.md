# Forced breaks and headings at the edge of a container

- `BreakPropagation` read forced breaks through first and last *block* children only. `ItemsWhoseBreaksAreTheContainers` names what begins or ends a flexbox, a grid,
  a table and a row (all its cells), and `ForcedBreakBeforeAt`/`ForcedBreakAfterAt` recurse into those. They are the container's only where nothing of it stands
  above or below: not with `order`, not with a reversed direction, and behind a caption the break divides the table (`BeginsBelowACaption`).
- The break behind the last block of a box that holds its floats is not the box's when a float follows that block: what comes after the box was placed below the
  block and printed over the float. Propagation stops there (`EndsWithAFloat`), and `ItemContentCommit` counts all floats of the item.
- `EarlyBreak` asked whether the heading *and the whole box below it* fit the next page, and left the heading behind when they did not. It asks for the beginning of a
  box that is divided anyway (`BottomOfWhatHasToFit`), and `BottomOfTheFirstContent` ignores an `avoid` that no page can satisfy.
- A table that gives up its `avoid` is moved once, unless nothing stands above it on its page. What counts as "nothing" is the head of everything that travels
  (`HeadOfWhatTravelsWith`): a heading that *begins* a box has the break point of that box before it, so the climb alternates between the run and its container. Asking
  one level only moved such a table down a page for ever.
- A box taken back to an earlier page from a later pass has to be laid out by the pass that placed it. `TryRestartAt` started it in the running one, whose page is
  further down, and its lines ran over the repeated footer.
- Where a divided box is drawn on the next page is stated by the pass that divides it (`RecordFragmentDisplacement`). When only the next pass runs again, for a
  footnote, that statement was discarded and nobody made it again; it carries its pass now.
- A block of a stated height over the foot leaves no text to break at, so the cell went on beside the repeated header. `TheRestGoesOnUnderTheRepeatedHeader` ends the
  pass behind the block and draws its rest below the header.
- Of 700 random documents measured against Chromium 435 agree in every word (410 before this change). The rest are mostly the choices named in the notes before this
  one: paragraphs of three lines go on whole, tables that fit a page are not divided.
