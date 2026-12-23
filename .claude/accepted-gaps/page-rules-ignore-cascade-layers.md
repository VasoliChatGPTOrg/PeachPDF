# `@page` rules ignore the order of cascade layers

CSS Cascade 5 §6.4 puts the layer of a declaration before the specificity of its selector, for page rules as for style rules: an unlayered `@page { margin-left: 30mm }` outranks a layered one that comes later, and
of two layers the one declared last is the stronger (with `!important` the other way round). `PageRuleResolver.CascadeOf` does not know the layers. A page rule inside `@layer` is collected at the place of its
layer and then competes by specificity and order alone, so the later or the more specific one wins. Chromium 158 follows the layers for normal declarations, and does not turn them round for `!important` ones.

Left because page rules in layers are rare, and the rules would have to carry a rank that belongs to the document rather than to the rule (the same parsed sheet serves many documents). If a use appears:
`CssData` already ranks the layers for `@keyframes`; put that rank next to each of `HtmlContainerInt.PageRules` and compare it before the specificity in `PageRuleResolver.InCascadeOrder`, for normal declarations
in the order of the layers and for important ones against it.
