# A vertical document goes on over the pages

**Before:** vertical text (`writing-mode` on `html`, `body` or a block) stood on one page, and what did not fit on it was cut off. Default margins were above and below each
element, `text-indent` did nothing in vertical text, and `-epub-writing-mode` was ignored.

**Now:** the text goes on over as many pages as it needs, with repeated table groups, columns, and notes at the block-end side of the page. Default margins of
headings, paragraphs, lists and quotations are before and behind their lines. `text-indent` moves the first line. The `-epub-` spellings are read as the standard properties, so an EPUB
that sets only those is now vertical. To keep such a book horizontal: `html, body { writing-mode: horizontal-tb !important }`.

In horizontal text: `cjk-decimal`, the `hiragana` and `katakana` styles, `cjk-earthly-branch` and `cjk-heavenly-stem` write `、` after the number of a list item, and `ethiopic-numeric` a slash; a
marker or a page margin box takes letters its font lacks from another font; the first margin in columns counts once.

**Checked:** `VerticalBookTests`, `VerticalBookPartsTests`, `VendorPrefixedAliasTests`, `EastAsianCounterStylesTests`, and printed pages compared with a browser's.
