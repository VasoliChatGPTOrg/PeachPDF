# The radical sign without a math font

`msqrt` and `mroot` drew only the line above the radicand in a font without a MATH table: the sign was made from the table's variants and there were none. `PlainRadicalSign` takes the
ordinary glyph of U+221A, from the formula's font or the fallback, at the size at which its ink is as tall as the radicand asks for. Its width is where the ink ends, so that the line begins there; a text
font leaves room after it.

A sign built from parts (DejaVu Serif has one, and STIX Two Math for a tall radicand) stood apart, its top above the line: `PositionStretchedGlyphs` puts the parts at their ink only when it is given the font,
and the radical did not give it.

Where no math font is installed the generic `math` is now the serif, not the platform's default font.
