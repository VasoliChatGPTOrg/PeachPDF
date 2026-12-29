# A medium font size for paper, and `xxx-large`

The paper keywords are one to four points from a medium of 11pt, by decision. A host that prints books, which readers know from a reading system, needs the browsers'
proportions: a title of `xx-large` is twice the text there and was 15pt here. `HtmlDocumentOptions.MediumFontSizePoints` states the medium and with it the
browsers' table and the 1.2 ratio of `smaller` and `larger` apply on paper; null changes nothing. The margin boxes have no document around them and keep the
paper scale.

`font-size: xxx-large` was dropped as invalid, since the resolver had no case for it. It has one now: 48px on screen, 3 times a stated medium, and one point above `xx-large` on
the paper scale. `CssUtilsTests` used it as its invalid value and now uses `xxxx-large`.
