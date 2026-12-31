# Predefined counter styles

Checked against Chromium for 185 numbers in each of 48 styles. Wrong were: Roman from 4000 (`M(V)`) and from 10000 on or below zero (an exception), Georgian 20 to 29 and from 1000 on, small kana among the
hiragana, kana and Greek above two letters, the Hebrew and Armenian numbers outside their ranges, the fallback of the two `cjk-` cycles, the space between groups in Korean, and `disc`, `circle` and
`square` in `counter()`. `CommonUtils` has one alphabetic and one additive writer for all of them (CSS Counter Styles 3 section 3.1). Where Chromium goes past the ranges of the specification, the specification holds.
