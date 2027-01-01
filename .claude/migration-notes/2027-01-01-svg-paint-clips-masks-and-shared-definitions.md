# SVG: gradients, clip paths, masks, blending and definitions in another graphic

## Before

- A gradient or a pattern that takes its stops or geometry from another one (`href`), as drawing programs write them, was painted without color.
- A radial gradient in a box that is not square was a circle, a `gradientTransform` in box units was applied outside the box, `fr` was ignored, and a repeated
  gradient (also the CSS ones) lost the order of stops at one place from about the tenth repetition on, which gave a smeared band.
- `url(#id)` and `<use href="#id">` found only what is in the same graphic, so icons kept in one hidden `<svg>` were not printed.
- A pattern painted no stroke; `patternContentUnits`, `maskContentUnits`, `mask-type: alpha`, a fallback color after `url()`, `mix-blend-mode` and `isolation`
  on SVG elements, `overflow: visible` and an `<ellipse>` with one radius had no effect.
- In a clip path text counted for nothing, overlapping shapes cut each other out, `clip-rule` was one for all, a clip on the clip was ignored, a hidden shape
  clipped, and an empty clip path left the element whole.
- The opacity of a masked or filtered group was applied to each of its parts.
- `currentColor` was the color of the HTML around the graphic, whatever `color` the elements stated. `:first-child`, `:nth-child()`, `+` and `~` did not match the
  direct children of `<svg>`.
- A gradient stop very near the start wrote a number with an exponent into the PDF, which viewers reject: the shape was missing.

## Now

- All of these follow SVG 2, CSS Masking 1 and Compositing 1, as in browsers.
- A gradient, clip path or mask in units of the box paints nothing on a shape whose box has no width or no height.
- An inline `<svg>` is no isolated group: its elements blend with the page behind it. `isolation: isolate` on it makes it one.

## Checked

Pixels of 60 pages measured in Chromium (`SvgGradientPaintTests`, `SvgClippingTests`, `SvgGroupCompositingTests`, `SvgReferencesInAPageTests`) and the gradients in the
PDF (`SvgPaintServersInThePdfTests`).
