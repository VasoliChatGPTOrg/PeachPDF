# An inline SVG inherits the text style of its HTML parent

Only the font size came from the page (see `2026-11-03-inline-svg-inherits-the-font-size-of-its-html-parent.md`); a figure in a book set in a serif had its labels in the engine's default font. The seed of
the tree is now made from the parent's computed values of every inherited property, read as those of an element around the svg (`ISvgSourceNode.InheritedStyle`, `InheritedStyleNode`), so no property
needs a rule of its own. White space, the shadow and the text stroke stay out, as Chromium has it.

With something to inherit, `initial` had to mean something: a `font` shorthand sets each part it does not name to `initial`, which text properties took for the inherited value.
`DeclaredText` and `SvgCssStyling` now ask the registry of the HTML properties too.

The text of a standalone SVG with no size is 16 units, as its `em` already was, not 11.
