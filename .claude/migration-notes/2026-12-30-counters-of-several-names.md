# Documents with counters of several names

**Before:** resolving one counter also applied the others on the way, so numbered headings together with numbered lists (or figures, tables) printed wrong numbers, mostly the last value everywhere.
`counter-increment: k 5` without a reset gave 1.

**Now:** every counter is counted by itself; `k` starts at 5.

**Checked:** eight documents with chapters, sections, figures, tables, lists and `counters()` against Chromium.
