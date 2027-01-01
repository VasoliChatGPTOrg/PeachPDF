# A percentage margin above a first child was lost

The margins of a box and of its first children are collapsed before the box is placed, and that is before any of those children has a width, so a percentage of the width of the box around them was of 0. `CssBox.SizeTheBoxesItsStartMarginComesFrom` gives the chain its widths first, only where one of them states a percentage, and only from the outermost box of the chain: the inner ones are told their margin has been counted (`_groupBlockStartMarginOverride`), and without that test the walk was repeated at every level.

The chain also passes an empty block now, and goes on to its next sibling. Its margins are then above the parent, which `IsInTheMarginAboveItsParent` remembers: the sibling after it, a float and the foot of the parent each fold the same margins again from the inside, and have to leave out what is already there.

A percentage has a different basis per kind of box, held by the box that knows it: `CellPercentageBasis` on the table and `GridAreaInlineSize` on the grid item, both 0 while the columns are measured. A repeated header group is detached from its table while rows are laid out, so the cell looks for its table through `DomParentBox`.
