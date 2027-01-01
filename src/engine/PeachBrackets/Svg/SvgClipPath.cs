// "Therefore those skilled at the unorthodox
// are infinite as heaven and earth,
// inexhaustible as the great rivers.
// When they come to an end,
// they begin again,
// like the days and months;
// they die and are reborn,
// like the four seasons."
//
// - Sun Tsu,
// "The Art of War"

using PeachDrawing.Core;
using System.Collections.Generic;

namespace PeachBrackets.Svg
{
    /// <summary>
    /// A resolved <c>&lt;clipPath&gt;</c> definition - the shapes (or resolved <c>&lt;use&gt;</c>
    /// targets) that define the clip region. Lives only in <see cref="SvgDocument"/>'s clip-path
    /// registry, referenced by a <see cref="SvgElement.ClipPathRef"/>.
    /// </summary>
    internal sealed class SvgClipPath
    {
        public string? Id { get; init; }
        public List<SvgElement> Shapes { get; init; } = [];

        /// <summary>The document it is defined in, whose clip paths its shapes may name and whose text they may be.</summary>
        public required SvgDocument Document { get; init; }

        /// <summary>The <c>clip-path</c> of the <c>&lt;clipPath&gt;</c> element: the region is cut by that one too.</summary>
        public string? ClipPathRef { get; set; }

        /// <summary>
        /// The <c>clip-rule</c> read from the <c>&lt;clipPath&gt;</c> element itself (defaulting to
        /// <see cref="FillMode.Nonzero"/>), which its shapes inherit: each is filled under its own rule
        /// (<see cref="SvgElement.ClipRule"/>), and the region is what any of them covers.
        /// </summary>
        public FillMode ClipRule { get; init; } = FillMode.Nonzero;

        /// <summary>
        /// <c>clipPathUnits</c> ([SVG 1.1 §14.3.5](https://www.w3.org/TR/SVG11/masking.html#ClipPathElement)).
        /// <see langword="true"/> (the default, <c>userSpaceOnUse</c>): the child geometry is in the user
        /// coordinate system in place when the clipPath is referenced. <see langword="false"/>
        /// (<c>objectBoundingBox</c>): the geometry's coordinates are fractions of the referencing
        /// element's bounding box, so a <c>0..1</c> shape scales/translates to cover that element.
        /// </summary>
        public bool ClipPathUnitsUserSpaceOnUse { get; init; } = true;
    }
}
