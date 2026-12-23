# `@page` rules cascade as style rules do

- Each declaration counts on its own. A `margin` or `size` in a rule that used to be set aside because a more specific one applied to the same page is now used for what that one does not declare:
  `@page :first { margin-top: 50mm }` with `@page :right { margin-left: 40mm }` gives page 1 both.
- A page name is more specific than `:first`. A document that relied on `@page :first` overriding `@page cover` on page 1 has to say `@page cover:first`.
- `!important` works in `@page` rules and in their margin boxes.
- `@page` rules of the style sheet the host passes (`UserStyleSheet`, `StyleSheet`, the `cssData` of `GeneratePdf`, `--style`) are weaker than every one of the document's, whatever the selectors, and stronger when
  they are `!important`. A host's `@page :first { margin: 0 }` that is to hold against a document with an `@page { margin: … }` of its own needs `!important`.
- An `@page` rule inside an `@media` that does not match (`screen`, another width) no longer applies.
