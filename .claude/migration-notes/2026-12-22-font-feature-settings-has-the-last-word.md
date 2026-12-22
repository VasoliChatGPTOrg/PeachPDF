# `font-feature-settings` wins over `font-variant-*` and `font-kerning`

A feature that `font-feature-settings` names is now on or off as it says, whatever `font-variant-*`, `font-kerning` or `font-variant-alternates` ask for: `"onum"`, `"smcp"`, `"sups"`, `"tnum"` and `"frac"` take effect by themselves, and `"liga" 0`, `"calt" 0` and `"kern" 0` turn those features off. Before, a setting for a tag that one of those properties controls was ignored. `font-variant` no longer resets `font-feature-settings`, and `font` now does, together with `font-language-override` and `font-size-adjust`.

Text with `letter-spacing` is drawn without the optional ligatures of its font, as in browsers; `font-feature-settings: "liga"` brings them back. Lines with such text can come out wider, so line breaks can change.

In `PeachDrawing.Text`, `ShapeSettings.ExplicitFeatures` has the same precedence: a setting there decides about its tag whatever the typed groups and the defaults say, and `new FeatureSetting("kern", 0)` turns kerning off.
