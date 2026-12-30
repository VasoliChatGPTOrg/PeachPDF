# One counter at a time

A document with numbered headings (`h2 { counter-increment: ch }`) and a numbered list had every number wrong: "II. First", and the items 2 and 2. A counter is resolved by name, when
its value is asked for, over the box, its parents and the boxes before it. Each box visited applied all of its `counter-reset`, `counter-increment` and `counter-set` entries, not only
the ones for the name being resolved, so a box had already created and incremented the other counters, as if nothing before it had, when they were asked for later.

`CssCounterEngine` now applies only the entries of the name it resolves. An increment of a counter that nothing has reset starts from 0 (it always gave 1, whatever the step).
