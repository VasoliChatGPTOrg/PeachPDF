# Words in a simulated italic or bold are drawn where they were laid out

A family without an italic face gets one by slanting the text matrix. `PdfGraphicsRenderer.DrawString` had four branches for that,
and only the one for "upright now, upright before" looked at the GPOS deltas of the run. A kerned word in a simulated italic, and
the first upright word after one, went out as a single `Tj` at the font's plain advances, while layout had counted the kerned ones:
"AVATAR To" ended a third of a letter too far right and closed the gap after it. BookProof found it in a book that embeds only the
regular face of its font. Marks placed by GPOS stood at the pen instead of over their letter, for the same reason.

All glyph placement now goes through `MoveTextTo(position, skewSinus)`: a `Td` while the matrix has the slant the text needs, a
`Tm` when it does not. The state holds the realized slant (`PdfGraphicsState.RealizedSkewSinus`), not only whether there is one.
Three more defects went with the branches:

- **Two obliques of different angles.** The second one kept the slant of the first, because "slanted" was already on.
- **Glyphs placed one by one** (`DrawGlyphsAtPositions`: the parts of a stretched MathML operator, `DrawInvisibleGlyph`: the text
  layer of a color glyph) never looked at the state, so they were slanted after a simulated italic in the same text object.
- **A kerned word in a simulated bold.** Layout adds `BoldEmphasis` for each letter and an ordinary run gets it from `Tc`, but a
  `Tc` does not move a glyph that has a `Td` of its own. `DrawPositionedGlyphs` now advances by the character spacing as realized,
  which is that width plus the letter-spacing, instead of taking the letter-spacing alone.

**Traps.** A `Td` under a slanted matrix is measured along it, so a move to the next line has a sideways part. A new way to show
glyphs has to call `MoveTextTo`; writing a `Td` itself brings the second defect back.

**Evidence.** "italic text" in a simulated italic and then "AVATAR To." in 11 pt, set with the one face each family came with. The gap
after "AVATAR" was 0.85 pt in Source Sans 3, -2.16 pt in Liberation Serif and -0.49 pt in Inter; it is now 2.20, 2.76 and 2.94 pt,
the width of each font's space, and "AVATAR" is as wide as HarfBuzz makes it (34.42 pt in Source Sans 3). poppler and PDFium draw
the same line.

Tests: `SimulatedStyleTextPlacementTests` (all six fail without the change).
