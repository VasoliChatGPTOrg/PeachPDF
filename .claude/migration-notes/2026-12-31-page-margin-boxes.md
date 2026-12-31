# Text of page margin boxes

**Before:** every box of a side without a width had a third of it. The text was one line, which ran over the box beside it or was cut; of the properties of text only the color and the font (family, size, weight, style) had an effect,
and the font of the root element had none. In tagged documents the text had no mark.

**Now:** boxes share their side by what they hold, and a box alone has the whole side. Text breaks its lines, `\A` breaks a line where white space is kept, and all properties of text that a block has work, the ones the root element
states included. `text-align` without a value follows the box's place for corners and sides too, and `vertical-align` for the boxes at the sides. Vertical text is possible. A running head is an artifact of a tagged document.

A running head can therefore stand elsewhere than before: a font stated for `html` applies to it, and a background or border of a box without a width reaches over another part of the side. State `width: 33.33%` to have thirds.

**Checked:** `MarginBoxTextLayoutTests`, 40 samples with the places of the words in Chromium.
