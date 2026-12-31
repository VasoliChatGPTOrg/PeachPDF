# Floated pictures among the text of a page

**Before:** a paragraph beside a floated picture could go to the next page whole when one line of it would have been alone there. The first lines on a page were narrow when only the margin of a caption reached over the page before. A heading that went to the next page with its list or table kept the width it had beside a picture. A heading before a floated picture could stay alone at the foot of a page. A line could be printed partly under a picture that begins lower, and an indented line lost its indent beside a picture on the right.

**Now:** the paragraph is divided so that `orphans` and `widows` hold on both pages. The margin ends at the foot of the page. The heading has the width of its new page, and goes there with the picture and the paragraph. The line goes round the picture and keeps its indent; a picture without room at the top of its line goes below it. Balanced columns are as high as the tallest picture in them. Pages can break at other lines than before.

**Checked:** `PagesWithPicturesInTheTextTests`; 500 random documents like the pages of a book: 475 have every word where Chromium has it, and most of the others differ by a choice described in the recent-fixes note.
