# Tables share the room by what their columns need

**Before:** a table without a width that had less room than its text needs gave each column the same part of it, a caption with a long word ran out of a narrow table, the top margin of a caption was counted twice, and a table with margins stood that much further from a float.

**Now:** a column with more text gets more of the room (css-tables-3 section 4.4.3), a table is at least as wide as its caption needs, and the margins are those of a browser. Most tables without a stated width have other column widths and fewer lines.

**Checked:** `SmallBoxesAmongWordsTests.TheColumnsOfATableShareTheRoomByWhatTheyLack`, `PictureAndSmallBoxGeometryTests.TableCaptions`, `.TablesBesideFloats`.
