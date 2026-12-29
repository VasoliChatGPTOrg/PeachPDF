# A page is not made for the leading of the last line before it

A document whose last line stood at the very foot of a page had an empty page after it. Layout keeps a line that passes the foot by less than
`PageBoundaryEpsilon`, and its words are drawn on that page alone, but the rectangles boxes have on the line were still taken for part of the next page.
`FragmentEmitter.EndsAtTheFootBefore` applies the same tolerance to them.

The leading below such a line reaches further, so a paragraph with a background had a strip across the top of the next page.
`CssBox.OnlyLeadingReachesInto` leaves that part out. Padding and a border below the text are still on the next page, as something is painted there.

Two things had leaned on the empty page. A forced break behind a paragraph with a relative offset went past it, so its number was skipped; `SlotItsTextEndsIn`
now looks at where the offset put the text. The documents of `BandMembershipToleranceTests` had their second page from it and hold more text now.

The same rule covers a box that ends less than the tolerance past the foot, which was a hairline across the top of the next page. A box with a border at its
end is left as it is, since the border can be all of it that is there.
