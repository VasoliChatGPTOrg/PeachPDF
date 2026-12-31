# A right float stays inside an earlier one, and a table inside its block

Two right floats stood beside each other and the outer one ended first. A third right float went to the edge, into the room the outer one had left, so the second one was between it and the text. CSS 2.1 section 9.5.1 rule 2 allows that on neither side: a float goes to the inner side of an earlier one that is beside it, or below it. The search for left floats said so already; the one for right floats only looked for an overlap. `DomUtils.IsFloatIntersecting` now has the same test for both sides.

A table without a width kept its greatest width when the room was up to its own border and padding plus two pixels smaller. The rule was made for boxes sized to a table with collapsed borders, whose width is measured too small as long as the borders are not settled. They are settled before the measurement now, so the rule only does harm: a table was wider than its block, and beside a float it went below it instead of breaking a line. It is gone; what is left is the tolerance for rounding that floats have.

Found by comparing random books with Chromium as pictures. Tests: `FloatsBesideEarlierFloatsTests`.
