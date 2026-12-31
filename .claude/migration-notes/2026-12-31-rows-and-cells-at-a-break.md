# Rows and cells of a table at the foot of a page or a column

**Before:** a table row was divided at the foot of a page also where one of its cells had no room for what it begins with, and that cell stood empty there. In a column the boxes of such a row ended with
their text, and a table that goes on in a further column with `border-spacing` began below that spacing.

**Now:** the row goes to the next page or column whole. The boxes of a divided row reach down to the foot of the column, with the repeated footer there, and the table goes on at the top of the next.

**Checked:** 160 random tables over pages and columns against Chromium, as pictures.
