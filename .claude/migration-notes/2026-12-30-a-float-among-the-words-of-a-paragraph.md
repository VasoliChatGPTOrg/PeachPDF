# Floated pictures among text

Before: a floated picture ended the line it stood in, the space beside a float was lost, the first line beside a left float had no indent, and a floated picture before the first paragraph of a box stood above that paragraph's margin.

Now: the text goes on beside the picture on the same line, with its spaces and its indent, and the picture begins level with the text. Two floats whose margins overlap stand side by side. Paragraphs with floated pictures can take other lines than before.

Checked: `FloatAmongTextTests`, and 60 generated documents against the places of the words in Chromium.
