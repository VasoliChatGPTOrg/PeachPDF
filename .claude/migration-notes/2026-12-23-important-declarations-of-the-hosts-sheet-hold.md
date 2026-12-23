# `!important` in the style sheet a host passes holds over the document

- An `!important` declaration in `UserStyleSheet`, `StyleSheet`, the `cssData` of `GeneratePdf` or `--style` now wins over every declaration of the document: its later and more specific `!important` rules, the ones
  in a layer, and `style="… !important"`. It used to be one of an author style sheet before the document's first, which any of those could override. A host that wrote `!important` only to get past a more specific
  normal rule, and meant the document's `!important` to win, has to raise the specificity of its selector instead.
- `TextSpacing` therefore also applies to a document that fixes its spacing with `!important`.
- Normal declarations of that sheet are unchanged: the document's rules override them where they are at least as specific.
- The style sheet of a page made with the document builder, and the one given to an HTML fragment in it, are the page's own, as before.
