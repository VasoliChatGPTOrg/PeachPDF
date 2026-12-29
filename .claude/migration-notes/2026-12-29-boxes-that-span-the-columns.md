# Boxes that span the columns

**Before:** a `column-span: all` box had no space around it, whatever its margins; a forced page break before or after it was ignored; a
heading could end a page with the columns it heads on the next one.

**Now:** its margins count and do not collapse with those of the text in the columns, a forced page break beside it is taken, and a
heading (`break-after: avoid`) goes to the next page with its text. Documents with such boxes become longer.

**Checked:** the `ColumnSpanAll_` tests of `MulticolLayoutIntegrationTests`, and the places Chromium gives the same boxes.
