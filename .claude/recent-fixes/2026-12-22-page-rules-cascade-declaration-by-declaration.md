# `@page` rules cascade declaration by declaration, with importance and origin

A page's `margin` and `size` came from **one** rule, the most specific one that applied, while its margin boxes, background, border and font were merged per declaration. `!important` had no effect in any of
them, `:first` won over a page name, of several rules without a selector only the last took part, and the rules of the sheet the host passes counted as the document's first ones. So a host could not state a
page size or margins that hold: `@page { size: A5 !important }` in `UserStyleSheet` lost to the document's `@page { size: A4 }`, and to every `:first`, `:left` or named rule.

css-page-3 §4.4 has page rules cascade as style rules do. `PageRuleResolver.CascadeOf` now states the order once, as steps of a rule's normal or important declarations: normal ones of the sheets the document
starts from, the document's normal ones, its important ones, important ones of the starting sheets (CSS Cascade 4 §6.1), and within each by specificity (page name, then `:first`/`:blank`, then
`:left`/`:right`) and order. Everything a page has is read from that: `HtmlContainerInt.PageStyleOf` and `MarginRulesOf`, the base margins and size in `CascadeApplyPageStyles`, and the merge with a document
builder's page in `BuildDeclarativePageRules`. The single winner (`SelectPageRule`) is gone.

**Whose a rule is follows from where it is used, not from the sheet.** The same parsed `StyleSheet` can be the host's sheet for an HTML document and the document's own for a page made with the builder, so
nothing is marked on the rules. `PrepareStyleSheetsAsync` counts the page rules of the sheets it starts from (`HostPageRuleCount`), which are always the first ones; a builder's page leaves the count at zero.

**`@media` around a page rule was not asked.** `EnumerateRulesRecursive()` without a media context enters every `@media` block, which is right for rules matched against an element later. A page rule never is, so
`@media screen { @page { margin: 40mm } }` applied to print. The rules are collected with the context now, once, and `CascadeApplyPageStyles` reads `PageRules` instead of enumerating the sheets again.

**An em is one of the page's own font size.** With margins from several rules this is the merged `font-size`, not that of the rule the margin is in.

**Evidence.** 41 documents printed with Chromium 158 and compared by the page size and the edges of the text of the first pages. Three are about cascade layers and still differ (see the accepted gap), and two use
`size: A6`, which is no page size keyword in Chromium. Of the other 36 the engine before this differed in 23, now in none. Chromium has no user style sheet, so the host's part follows the specification alone.

Tests: `PageRuleCascadeTests`. `PdfGeneratorSelectPageRuleTests` had two tests that let `:first` win over a page name whatever the order; css-page-3 §4.4 gives the opposite with an example
(`@page artsy` over `@page :first`), so they state that now.
