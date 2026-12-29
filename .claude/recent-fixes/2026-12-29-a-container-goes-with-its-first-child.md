# A container goes to the next page with its first child

A forced break before the first child of a container has long been taken by the container (css-break-3 section 3.1), and so has a push by the epilogue. A first line
that simply did not fit, and an `orphans` minimum met forward in the child loop, were not: that arm asks for something above the child in the same container.
The container stayed on the page being left. Without decoration nobody saw it, because the emitter leaves out a box that holds nothing there. With an absolutely
positioned box in it (a step number, a badge) it did hold something, so the page got a strip of background and half a badge. A heading kept with what follows it
stayed behind too when that was the first line in a container.

`CssBox.BreakGoesWithAContainer` now lets the break of a first child pass outward when a container it begins has content above it on the page, link by link, as
`EarlyBreak.NamesAPropagatingBreakBefore` already reads it. On the page grid only: a column asks its own questions about its first child.
