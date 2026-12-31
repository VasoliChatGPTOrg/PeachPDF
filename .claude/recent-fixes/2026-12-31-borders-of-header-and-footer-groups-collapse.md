# The borders of `thead` and `tfoot` in the collapsing model

`TableGrid` knew only boxes with `display: table-row-group` as row groups, so the borders of a header or footer group were no candidates for the lines of the table. `ResolveRepeatedGroupBoundary` did
count them for the line between the group and the body, which is why that line was there; the outer ones were not, and nothing made room for any. The line under the header was also too low by the
group's two borders: the source box had given up its border widths for the collapsed ones, the proxies that stand for it had not, and `ActualBottom` is the content's height plus the borders.

Two smaller things on the way. On a further page a repeated header began with its outer line centred on the top of the page, and the half above was cut away (`KeepOnThePageOf`); the header now goes down
by that half (`LineOverARepeatedHeader`, counted by `RepeatedHeaderRoom`), as in Chromium. Not in a further column, where the table's border stands over the header already. And in the separated model a
border on a header or footer group added its width to the group's height, though only a table and its cells have borders there (CSS 2.1 section 17.6.1).

Checked against Chromium: 20 combinations of borders on the parts of a table, on one page and over two, 8 with 6px lines, 16 in columns, vertical and right-to-left text and the separated model.
