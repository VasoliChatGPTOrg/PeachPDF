# Generated content is a bidi paragraph of its own

Tracking issue: [#551](https://github.com/jhaygood86/PeachPDF/issues/551).

The text of a `::before` or `::after` is inline content like any other, so [UAX #9](https://www.unicode.org/reports/tr9/) resolves it together with the text beside it. Here it gets its levels alone,
from the `direction` of its own box (`CssBidiParagraphResolver.ResolveOwnTextAsParagraph`), and the paragraph around it is resolved as if it were not there. The two answers are the same where the
generated text has the direction of the paragraph or is a number, a quotation mark or a bracket in it, which is nearly always. They differ where it continues a phrase of the other direction:

- `p { direction: rtl } p::before { content: "Fig. " }` before the Latin word `abc`: `Fig. abc` is one phrase and reads from the left, but it is shown as `abc .Fig`;
- `.n::after { content: " 17" }` on a Hebrew word in a left-to-right paragraph: the number belongs to the left of the word, and it is shown on its right;
- `.n::after { content: " 17" }` on a `<span dir="ltr">` in a right-to-left paragraph: the text is resolved at level 0 instead of level 2, so it stands outside the phrase of its element.

The text is only known when `CssContentEngine.ApplyContent` has run, which is after `CssBidiParagraphResolver.AssignBidiLevels` and in the same walk that cuts the text boxes into words; and a
`target-counter()` or `string()` changes it after layout. Doing it right means resolving the whole paragraph again at each of these places, and cutting the words of its other boxes again.
