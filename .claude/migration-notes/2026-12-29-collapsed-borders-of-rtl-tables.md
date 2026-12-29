# Collapsed borders of `direction: rtl` tables

**Before:** a `border-collapse: collapse` table with `direction: rtl` was drawn without its row lines and its right outer line, and a border
of one cell could be on the opposite side.

**Now:** its borders are those of the same table in `ltr`, mirrored. A table that goes on in the next column of a multi-column box has its
lines in both columns.

**Checked:** `TableRtlColumnsTests`, `MulticolLayoutIntegrationTests`, and Chromium's rendering of the same tables.
