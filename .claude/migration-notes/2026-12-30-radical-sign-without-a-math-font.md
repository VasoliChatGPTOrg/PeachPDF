# Formulas in fonts that are not math fonts

**Before:** a root in a font without a MATH table had no radical sign, and one built from parts was in pieces. `math` without an installed math font was the platform's default font.

**Now:** the sign is always drawn, as tall as what is under it; `math` falls back to `serif`.

**Checked:** nested roots, fractions and indices in DejaVu Serif, Liberation Serif and Loma against Chromium.
