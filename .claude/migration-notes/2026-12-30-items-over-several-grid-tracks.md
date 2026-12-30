# Grid columns and rows under items that go over several of them

**Before:** an item over several content-sized columns widened all of them equally, flexible or not; an item over several rows gave its extra height to the last row; `fit-content(L)` never got
wider than `L`; a row of `minmax(20pt, 40pt)` stayed as low as its content.

**Now:** with a flexible column among them only the flexible ones grow, stated maximums are kept while another track has none, and otherwise the shares are equal, for rows too. `fit-content(L)` is as wide as
what cannot wrap in it, and a row with a stated maximum takes it where there is room.

**Checked:** 44 column and 36 row layouts have Chromium's places.
