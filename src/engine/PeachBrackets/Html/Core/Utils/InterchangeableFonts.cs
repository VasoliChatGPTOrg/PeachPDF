using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Utils
{
    /// <summary>
    /// Font families drawn to the same widths, so that a text set in one of them breaks its lines as in any other: the fonts of Windows and of
    /// PostScript, and what Linux distributions install in their place. The names are those of fontconfig's <c>30-metric-aliases.conf</c>.
    /// </summary>
    internal static class InterchangeableFonts
    {
        // The originals come first: a name is replaced by the first other one of its line that is installed.
        private static readonly string[][] Families =
        [
            ["Arial", "Helvetica", "Arimo", "Liberation Sans", "Albany", "Nimbus Sans", "Nimbus Sans L", "TeX Gyre Heros"],
            ["Arial Narrow", "Helvetica Narrow", "Liberation Sans Narrow", "Nimbus Sans Narrow", "TeX Gyre Heros Cn"],
            ["Times New Roman", "Times", "Tinos", "Liberation Serif", "Thorndale", "Nimbus Roman", "Nimbus Roman No9 L", "TeX Gyre Termes"],
            ["Courier New", "Courier", "Cousine", "Liberation Mono", "Cumberland", "Nimbus Mono PS", "Nimbus Mono", "Nimbus Mono L", "TeX Gyre Cursor"],
            ["Georgia", "Gelasio"],
            ["Cambria", "Caladea"],
            ["Calibri", "Carlito"],
            ["Palatino", "Palatino Linotype", "P052", "URW Palladio L", "TeX Gyre Pagella"],
            ["ITC Bookman", "Bookman", "Bookman Old Style", "URW Bookman", "URW Bookman L", "TeX Gyre Bonum"],
            ["New Century Schoolbook", "Century Schoolbook", "C059", "Century Schoolbook L", "TeX Gyre Schola"],
            ["ITC Avant Garde Gothic", "Avant Garde", "URW Gothic", "URW Gothic L", "TeX Gyre Adventor"],
            ["ITC Zapf Chancery", "Zapf Chancery", "Z003", "URW Chancery L", "TeX Gyre Chorus"],
        ];

        /// <summary>Every family that is not there but has one of the same widths that is, with that one.</summary>
        internal static IEnumerable<(string Missing, string Replacement)> ReplacementsAmong(Func<string, bool> isInstalled)
        {
            foreach (var families in Families)
            {
                if (families.FirstOrDefault(isInstalled) is not { } replacement) continue;

                foreach (var missing in families.Where(family => !isInstalled(family)))
                {
                    yield return (missing, replacement);
                }
            }
        }
    }
}
