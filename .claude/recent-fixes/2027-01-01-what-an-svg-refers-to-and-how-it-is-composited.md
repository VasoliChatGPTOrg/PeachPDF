# What an SVG refers to, and how its elements are composited

`SvgElementRegistry` is the page's list of elements with an `id` inside inline graphics. It is filled before the first graphic is built, because building one empties
its box subtree: after that the raw tree of a graphic that defines something for another one would be gone. A reference looks in its own document first and then there.

`SvgGradientGeometry` turns a gradient into a brush in user space. Brushes take two radii along the axes, or one circle and a matrix, so an ellipse along the axes needs
no matrix. The line of a linear gradient is not simply mapped: under a matrix that is not a similarity the lines of one color no longer stand at right angles to it, and
a brush draws them so. A repeated gradient is unrolled into one list of stops; `List.Sort` is not stable, so that list is never sorted.

`RenderGroup` is the one place where an element becomes a layer. The order is filter, clip, mask, then opacity and blend mode on the finished picture. A layer without
bounds is as large as the clip of the canvas, which for an SVG is in the space outside its `viewBox`, so the layer is given `VisibleRegion`; on a tile that region is the
tile's own, which `OnTile` states.

`BuildClipPath` unites the shapes geometrically. Adding them to one path is right only while they do not overlap, and depends on the direction they are drawn in.
