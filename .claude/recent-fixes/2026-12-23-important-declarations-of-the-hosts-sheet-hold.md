# What the host's style sheet declares `!important` holds over the document

The sheet a host passes (`UserStyleSheet`, `StyleSheet`, the `cssData` of `GeneratePdf`, `--style`) was one more author sheet before the document's first, its `!important` declarations included. So
`p { line-height: 14pt !important }` in it lost to any later or more specific `!important` rule of the document, to every `style="… !important"`, and to an `!important` rule in a later layer. A host had no way
to state a value that holds, and `TextSpacing`, which is a set of `!important` rules in that sheet, did nothing in a document that fixes its own spacing with `!important`.

An important declaration of a user style sheet outranks the author's (CSS Cascade 4 §6.1), and that is what the host's are now, in every place that applies important declarations: elements, pseudo-elements with a
box and without one, the inline boxes of a `::first-line`, shadow trees (each has the host's sheet, and its `:host`, `::slotted()` and `::part()` rules are the document's), the properties the SVG builder reads
itself, and the step that puts important declarations ahead of an animation.

**Its normal declarations stay author declarations** before the document's first. That is what the documentation says of `cssData`, hosts use it for their defaults with selectors as specific as they like, and
making those yield to a bare `*` rule or to `<font color>` would change every such host. The `@page` rules of the sheet are the user's in both halves (see
`2026-12-22-page-rules-cascade-declaration-by-declaration.md`), since page rules have next to no specificity to order a host's defaults by.

**Whose a rule is follows from the use of the sheet, not from the sheet.** The same parsed `StyleSheet` is the host's for an HTML document and the page's own for one made with the builder. `CssData.AsDocumentStart`
makes the copy a document starts from, with `_startingSheetCount` saying how many of its sheets are not the document's; a clone keeps the count, so the rules added later are the document's. The copy is kept with
the sheet and its index is built before it is handed out, so many documents share it as they shared the sheet. A seed index is only taken over when it says the same of every sheet (`CanSeedFromBase`).

**One list, not two.** `GetAuthorStyleRulesForCascade` already returned the rules in the order of the important declarations; the host's are sorted to its end, and `DocumentRuleCount` says where they begin,
because the `style` attribute's important declarations go between. `AddShadowRulesOfElement` joins the lists of several trees and moves the host's behind the rest again. `::first-line`, `::selection` and
`::highlight()` now get both orders too (`GetPseudoSubjectRules`), which also gives their important declarations the reversed order of the layers, and so does the SVG builder.

**`revert` in an important declaration of the host's** goes back to the user agent's value: the snapshot taken after the user agent's normal declarations, not the state before the phase, which would be the
document's value. `revert-layer` is read as `revert` there.

Chromium has no user style sheet to compare with, so the expected values are the specification's.

Tests: `HostStyleSheetCascadeTests` (26 of its 40 cases fail without the change, the rest pin what stays), `UserPreferencesTests.TextSpacingWinsOverWhatTheDocumentDeclaresImportant`.
