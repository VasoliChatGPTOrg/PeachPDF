# A table caption is laid out whole, and goes with the row it is next to

A caption was laid out in the page being filled, and a line of it over the foot stopped the flow there. The record of an unfinished table names rows only, so
nothing went on with that caption and its text was on no page. `LayoutUndivided` lays it out without a fragmentainer. A caption above the rows is part of the
height `MoveTheTableOffAFootWithoutRoomForItsFirstRow` looks at before the first row is placed: the table is moved whole, and takes along the headings kept with
it. In a column the row loop does this itself. (The method replaces two checks that moved the rows alone or the table without its caption.) A caption below the rows goes to the next page alone; this is a break
of the table, so the table is not moved as one that did not break.

A caption was also not a containing block: its content was measured against the table, which has no width while the caption is laid out. An inline-block in a
caption was as narrow as its longest word, and a ruby base stood over the letters beside it.
