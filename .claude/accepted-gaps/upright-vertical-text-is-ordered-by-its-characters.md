# `text-orientation: upright` orders text by its characters, not as left-to-right text

[CSS Writing Modes 4 §5.1](https://www.w3.org/TR/css-writing-modes-4/#text-orientation) makes every character of an `upright` vertical run strong left-to-right for the bidirectional algorithm, and the
used `direction` `ltr`, so Hebrew letters that stand upright under each other are read from the top. Here they are ordered as in any other text, by their own `Bidi_Class` and the `direction` of the
element, so they are read from the bottom, in HTML (`CssBidiParagraphResolver` does not look at `text-orientation`) and in SVG.

Chromium 158 does the same, so a page looks as it does in a browser. Upright Hebrew or Arabic is hardly ever set, and an author who wants it from the top can write `unicode-bidi: bidi-override` with
`direction: ltr`.
