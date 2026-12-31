# Missing fonts have a replacement of the same widths

`font-family: "Courier New"` or `"Times New Roman"` on a machine without them was the default family, a sans serif: only Arial and Helvetica had a mapping. Browsers on Linux take the font fontconfig calls a
metric alias. `InterchangeableFonts` has those families, one row for each design, and a missing name is mapped to the first installed one of its row (`FontDefaults.ReplaceMissingFamilies`, public because every
host has a render context of its own). It runs after the generic families, because `FontsHandler` follows one mapping only: a generic family mapped to a replaced name would lead nowhere.

`IsFontExists` is true for a replaced name. A host that reports missing fonts asks `IsRegisteredFontFamily`.

fontconfig itself is not asked: it answers every name with something, and which answer is a metric alias cannot be told from the answer.
