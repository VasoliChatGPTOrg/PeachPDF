# Long words are hyphenated on every line

Before: a word with several hyphenation points (`&shy;` or `hyphens: auto`) was hyphenated once, and the rest stayed whole even where it was wider than the box. The narrowest width of a box was that of the whole word.

Now: the rest is hyphenated again on every line, and the narrowest width is that of the widest part with its hyphen. Table columns and `min-content` boxes with such words are narrower, and their text takes more lines.

Checked: `LongWordHyphenationTests`, and pages in Chromium with the same words in blocks, tables, columns, floats and vertical text.
