# Serbian Cyrillic keeps two letters before a hyphen

Before, automatic hyphenation of Serbo-Croatian Cyrillic text (`sr`, `sr-Cyrl`, `sh-Cyrl`, `bs-Cyrl`, `cnr-Cyrl`) could break a word after its first letter (`о-бич-но`), because the pattern file's minimums had been generated as left=1. Now it keeps at least two letters on each side, as `hyph-sh-cyrl.tex` states for typesetting and as the Latin patterns already did (`обич-но`).
