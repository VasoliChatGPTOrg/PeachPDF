# A ruby base is not divided between lines, and `rtc` is not a second level

[css-ruby-1 section 2.3](https://www.w3.org/TR/css-ruby-1/#line-breaks) allows a line to break within a base and its annotation together where both have a break opportunity. Here the two are one
box that a line never divides: a long phrase with one annotation goes to the next line whole, and one longer than the line reaches out of it. Books annotate single words, where the rule forbids the break anyway.

`rtc` (removed from HTML, kept in css-ruby-1) would hold a second level of annotations, on the other side of the base with `ruby-position`. Its content is ordinary text here. Two levels can be written as a
`ruby` within a `ruby`, which works.

`ruby-position: alternate` and `inter-character` (bopomofo beside each character) and `ruby-merge` are not supported.
