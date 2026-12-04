# Text in an anonymous block reports an element id

Before, a `TextRun` of text in an anonymous block box had a null `ElementId` - the text of a `<p id="x">` that also holds a block-level box, such as a footnote with `float: footnote; display: block`, or the text before a nested `<div>`. Now such a run reports the `id` of the nearest enclosing element that has one. A run of a block that is an element still reports that element's own `id`, or null.
