# A long word is hyphenated on every line it takes

A word was hyphenated once: the rest got no hyphenation points, and nothing asked again after the word had opened a line of its own. "Donau&shy;dampf&shy;schifffahrts&shy;gesellschaft" in a narrow table column or margin column ran past its box. The rest now carries the points after the break, and both flows (`FlowBox` and the vertical one) try again after the wrap, before `overflow-wrap` cuts between letters.

Three things follow. A line with nothing on it has no better line after it, so a word none of whose parts fits ends at its first point, as in Chromium. The rest is not a word of its own for `hyphenate-limit-chars`: only the letters after the break count. And the narrowest width of a box counts the widest part with its hyphen (`MeasureHyphenatedParts`), which is what lets a table column be narrow enough for the word to be broken at all.

Splits are undone from right to left at the start of a full layout (`RestoreWordSplits`), for both kinds of split: a chain can only be merged from its end. `hyphenate-limit-last` undoes the split of the rest on the discarded line before the one on the kept line.
