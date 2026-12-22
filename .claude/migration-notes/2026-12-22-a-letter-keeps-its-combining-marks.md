# Accents that are written as separate characters are drawn on their letters

A letter with combining marks after it (`s` and U+030C for `š`, or `а` and U+0301 for a stressed Cyrillic letter) is now drawn like the accented letter that is one character. Before, the accent was missing in a font that has no glyph for the mark, and was drawn as an empty box in SVG text. A letter and its marks are always taken from one font, so a letter whose accent the first font of a `font-family` list cannot draw goes to the next font together with it, and such lines can be wider or narrower than before.

`letter-spacing`, the widening of a simulated bold, `::first-letter`, `text-overflow: ellipsis`, `text-orientation: upright` and the `x`, `y`, `dx`, `dy` and `rotate` lists of SVG text now treat a letter with its marks as one character.

In `PeachDrawing.Text`, `PlacedGlyph` has a new last parameter, `EndsUnit`, and `GlyphRun` has `UnitCount`: code that adds letter spacing to the glyphs of a run should add it after those for which `EndsUnit` is true. `Canvas.CountShapedGlyphs` returns the number of characters that spacing goes after, no longer that of the glyphs. The new `CombiningSequences` says whether a font can draw a letter with its marks. `RunStyle.Fallback` can be asked several times for one character.
