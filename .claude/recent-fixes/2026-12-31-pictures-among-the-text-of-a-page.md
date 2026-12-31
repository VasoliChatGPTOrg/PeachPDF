# Pictures among the text of a page

Random documents like the pages of a book (headings, paragraphs, figures with captions, quotes and lists over several pages) were compared word by word with Chromium. What differed came from a few places, all of them about a line or a heading beside a float:

- **A line reads its room twice.** The left limit of a line has to be asked for at the start of the line, not at the current word, and the right limit at the foot of the line as well as at its top: a line that reaches into a float beginning lower was printed half under it. A word beside a left float, with a right float in the same line, was printed under the left one.
- **A float that cannot stand at the top of the line it is in goes below the line** (CSS 2.1 section 9.5.1 rules 5 and 6). That the words so far would fit beside it does not matter. The indent of the first line belongs to the line and is not given up for a float (css-text-3 section 7.1).
- **The widows rule could be applied once for a paragraph.** Beside a float the lines given up are wider on the next page, so there may be fewer of them than were counted, and then the paragraph went to the next page whole. The rule may now ask again, each time for fewer lines on this page (`_linesLeftForWidows`), so it still ends.
- **The bottom margin inside a float reached over the foot of the page** and made the first lines of the next page narrow. A margin beside a break is cut off (css-break-3 section 5.2); `EndFloatAtThePageFootWhereOnlyMarginsGoOver`. A margin of the float itself is not looked at.
- **A heading that travels with what follows it** was moved by an offset, so it kept the width and indent it had beside a float on the page it left. Where a document has floats, the break is now requested before the head of the run and the run is laid out again (`IsLaidOutAgainWithTheRunAboveIt`).
- **An anonymous block holding only floats** between a heading and its paragraph does not part them (`GetPrecedingKeepWithNextRun`).
- `text-indent` belongs to the first line of a block, not to the first line of a pass: a grid item that begins exactly at the top of a page is laid out by a pass that resumes.

Still different from Chromium by choice: it counts the top margin of a float twice at the foot of a page, keeps the top margin of a float at the top of one, and moves a float whose own bottom margin is over the foot.
