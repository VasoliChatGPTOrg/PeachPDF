# Text in a font that has only the old `kern` table is kerned

Before, a font was kerned only by its `GPOS` table. A font without one, or whose table has no kerning for the script of the text, is now kerned by its old `kern` table, as in browsers, so its lines can be narrower, and line breaks and page breaks can come elsewhere. `font-kerning: none` and `font-feature-settings: "kern" 0` turn this kerning off too.

Letters with an accent or an invisible character between them are kerned where the font's own lookup ignores marks. Accents, vowel signs and other marks are drawn over their letters in cases where they were not (a second mark of a letter, a font that gives its marks a width, a letter that is kerned after its marks were placed), and they no longer take room in the line.
