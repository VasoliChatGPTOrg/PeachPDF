# Damaged and senseless values

Found by printing documents with random damage (characters and tags removed, doubled, exchanged) and a set of extreme ones. Each of these stopped the print of the whole document or did not end.

- `data:` address with a bad media type: the comparison of the type (`CommonUtils.IsServedAs`) reads it without throwing; the resource is missing.
- An empty value of `align-*`, `justify-*` and `place-*` (an `attr()` of a missing attribute), a table row without cells at a page foot under collapsed borders.
- A declaration that swallows the stylesheet after it: the combinators that try a value at every length look at no more than 64 tokens (`UnorderedOptionsConverter.MostTokens`), and the last part of an
  ordered value takes the rest at once (`TakeTheRest`), so a long list of font families is still read. 700 tokens in `font` took 22 s.
- `:has()` inside `:has()` is not valid (Selectors 4 section 4.5); every level multiplied the matching.
- `var()` that grows past 8M characters is invalid; rules nested deeper than 128 apply to nothing; an item outside 1000 grid tracks stands in the last one (css-grid-2 section 7.6).
- Lengths are cut at 2^25 pixels where they are read (`CssValueParser.WithinTheLargest`), as browsers do.
- A background tile that repeats in both directions is drawn at least half a unit large; the radius of `feMorphology` ends at the surface.

Not covered: ten and more grids or multi-column containers inside each other take time that doubles with every level, and a relative `:has()` with five sibling combinators over hundreds of siblings.

Two more, found later: a `text-indent` in `em` too small to be read, and a table with a border, a `col` and no row (valid HTML), whose collapsed lines were asked for the place of the first row.
