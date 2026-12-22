# Lines of mixed direction are ordered as in browsers

In a line with text of both directions, numbers, Latin phrases, isolated names (`<bdi>`, `dir`), images, formulas and inline blocks now stand where a browser has them, and every space is beside the word it belongs to. Documents in Hebrew or Arabic can look different in many lines; their text did not change.

- The page number after a `leader()` in a right-to-left table of contents is no longer printed backwards.
- An image or an inline block in a justified line moves with the words around it, in left-to-right text too.
- The items of an `inline-flex` box with `direction: rtl` or `flex-direction: row-reverse` stay in the box.
- In vertical text the space after an inline element is kept, and a column holds a word that fits without the space after it, so columns can break elsewhere.
- Arabic letters no longer join across the edge of an element that isolates its text (`<bdi>`, `dir`).

`PeachDrawing.Text`: `Bidi.Analyze` gives an `EmbeddingSpan` exactly the levels its control characters would have. That changes the levels beside an isolate at the beginning or the end of the text and between two isolates that touch. Of two spans with the same range the first one in the list is the outer one.
