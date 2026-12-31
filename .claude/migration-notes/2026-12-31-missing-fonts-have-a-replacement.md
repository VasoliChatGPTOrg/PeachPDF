# Missing fonts have a replacement of the same widths

**Before:** a well-known family that is not installed was passed over, and the default family was used when no other of the list was there; only Arial and Helvetica were replaced.

**Now:** an installed family of the same widths takes its place (Liberation Serif for Times New Roman, Liberation Mono for Courier New, Carlito for Calibri). `IsFontExists` is true for such a name.
A mapping set with `AddFontFamilyMapping` replaces this one.

**Checked:** the fonts of eleven documents against Chromium on Linux.
