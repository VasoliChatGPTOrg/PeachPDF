# A paragraph that held a block footnote is painted in its place

`<p>text<aside style="float: footnote">note</aside> text</p>`: the text of this paragraph stood in the content of the page ahead of all paragraphs before it
that hold only text. The page looked right; text extraction, search and copying read it in the wrong order.

The parser puts an anonymous block around the inline content beside a block-level child, and the call of the footnote joins it when the note is detached. The
paragraph then has one block-level child, so `StackingOrder.ActsAsInline` left it to the block pass of `PaintLayer`, before the pass that paints its siblings.
An anonymous block around an inline run (`IsInlineRunWrapper`) now counts as the inline content it holds, which is what CSS 2.1 Appendix E says about its text.

Still open: a real block between plain paragraphs (`<p>a</p><div><p>b</p></div><p>c</p>`) is painted first, with its text. Appendix E paints only the
backgrounds of blocks in that step.
