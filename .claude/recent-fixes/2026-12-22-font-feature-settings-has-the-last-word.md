# `font-feature-settings` has the last word on a feature

CSS Fonts 4 §7.2 lists what decides about a font's features in the order it is applied: the defaults, `font-variant-*` and
`font-kerning`, properties such as `letter-spacing`, and `font-feature-settings` at the end. The engine had it the other way round. It
kept a list of the tags some `font-variant-*` longhand controls and ignored an explicit setting for any of them, and that list held most
tags an author writes: `"onum"`, `"smcp"`, `"sups"`, `"tnum"` and `"frac"` did nothing by themselves, and `"liga" 0` left the ligatures.
`"kern" 0` did nothing either, because positioning never looked at the explicit settings. BookProof found it by printing a word with each
of these declarations in turn.

`GsubShaper` and `GposPositioner` now collect the features of a run as before and apply the explicit settings to the result: `0` removes
a tag, `1` adds it, a higher number adds it with that alternate, and the last entry for a tag counts. Five more things go with that order:

- **`font-variant-alternates` loses to an explicit setting** for the same tag (`DerivedStyle.MergeExplicitFeatures`); it won before.
- **Letter spacing turns the optional ligatures off** (CSS Text 3 §7.2, `TextShapingFeatureResolver.ApplyLetterSpacing`), whatever
  `font-variant-ligatures` says, and `"liga"` turns them on again. Before, "ff" stayed one glyph between spaced letters. `calt` goes with
  them, as in Chromium: Inter builds ligatures there.
- **The `font-variant` shorthand leaves `font-feature-settings` alone** (§6.11). It had it as a longhand, so `font-variant: small-caps` on
  a word dropped an inherited `"onum"`. The exception is `-prince-opentype()`, whose arguments are feature settings: they are written to
  `font-feature-settings` when they are there.
- **The `font` shorthand resets it**, with `font-language-override` and `font-size-adjust` (§2.7, "Reset Implicitly"), which it left as
  they were.
- **A tag in single quotes in an SVG presentation attribute** was not recognized: `font-feature-settings="'ss01'"`. A style sheet writes
  the value back with double quotes, an attribute is taken as it stands.

A longhand that a shorthand resets and cannot state is registered with `PropertyFactory.AddOnlyReset`. `ShorthandProperty.Stringify`
gives up when such a longhand has another value than its initial one, because `font: 16px serif` would lose it: the block is then
written longhand by longhand, as CSSOM asks. `font-kerning` and the `font-variant-*` longhands were lost that way before.

The two shorthands also wrote back texts that are not CSS. `font: 16px serif` came out as `font: 16px / initial serif`, because the block holds
an initial line height, and `font-variant: oldstyle-nums` could not be written at all, because its first alternative, the keyword `none`,
took the initial ligatures for its own value. Both now leave out what is initial.

**Traps.** `ShorthandProperty.Expand` is the only way from a shorthand to its longhands; creating them from `PropertyFactory` and
exporting the value misses what a subclass adds, as `font-variant` does. A joining, USE or Khmer run applies `ccmp` and `locl` in a stage
of its own, before the general pass, which has to skip an explicit setting of the two there: applied again, they work on letters that are
joined already. In a test, `font:` after the declaration under test, or on an element that should inherit it, now resets it.

**Evidence.** "officer AVATAR 0123" with 21 different declarations in Source Sans 3, read back from the PDF: the glyphs are the ones
Chromium draws in all cases but one. The exception is `font-variant-position: super; font-feature-settings: "sups" 0`, where the text has
no superscripts, as §7.2 says, and Chromium keeps them. In Inter, `letter-spacing` and `"calt" 0` drop the contextual forms, and
`"cpsp"` widens a word of capitals by the same amount as in Chromium.

Tests: `ExplicitFeatureSettingsTests` (shaper), `FontFeatureSettingsPrecedenceTests` (declarations, inheritance, letter spacing, the
`font` shorthand written back), `SvgTextFontVariantTests`. Four older tests stated the opposite order and state this one now:
`FontVariantCapsIntegrationTests`, `FontVariantAlternatesIntegrationTests`, `SvgTextFontPaletteAlternatesTests` and the number of
longhands in `CssSheetTests`.
