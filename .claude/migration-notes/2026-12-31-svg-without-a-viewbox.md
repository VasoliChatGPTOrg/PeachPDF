# SVG without a viewBox

**Before:** an SVG image with `width` and `height` but no `viewBox` was fitted into a box of another shape and centered. An inline `<svg>` without a `viewBox` was scaled to its CSS size, and an SVG with no size was drawn a third too large.

**Now:** the image is stretched to its box unless `object-fit` or `background-size` keeps its proportion. An inline `<svg>` and an `<object>` are not scaled, and neither is an image that states no size: a user unit is one CSS px. Add a `viewBox` to artwork that should scale.

**Checked:** `LayoutScaleSvgGeometryTests.ArtworkWithoutAViewBox_IsScaledOnlyAsAnImageThatStatesItsSize`.
