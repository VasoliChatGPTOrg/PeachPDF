# Attribute selectors with a namespace prefix match

`[epub|type~='footnote']`, the usual way an EPUB stylesheet styles or hides notes, was parsed but never matched: the selector looked the attribute up as
`epub|type`, and the document has it as `epub:type`. `AttrSelectorBase.Attribute` is now the document's form of the name, while the selector's text stays as written.

The prefixes are compared, not the namespaces. The parser keeps no `@namespace` table for matching and the HTML parser keeps no attribute namespaces (see
`accepted-gaps/attr-function-namespaced-attribute-names.md`), so a stylesheet that binds another prefix to the same namespace does not match.
