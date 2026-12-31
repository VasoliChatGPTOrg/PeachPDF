using System.Linq;
using PeachBrackets.Html.Utils;
using PeachPDF.Rendering;

namespace PeachBrackets.Engine.Tests.Html.Core.Utils
{
    /// <summary>A family that is not installed is replaced by one of the same widths: a book that names Courier New had its code set in a sans serif on Linux.</summary>
    public class InterchangeableFontsTests
    {
        private static string? ReplacementOf(string family, params string[] installed) =>
            InterchangeableFonts.ReplacementsAmong(installed.Contains).SingleOrDefault(pair => pair.Missing == family).Replacement;

        [Theory]
        [InlineData("Times New Roman", "Liberation Serif")]
        [InlineData("Times", "Liberation Serif")]
        [InlineData("Courier New", "Liberation Mono")]
        [InlineData("Helvetica", "Liberation Sans")]
        [InlineData("Calibri", "Carlito")]
        [InlineData("Cambria", null)]
        [InlineData("Garamond", null)]
        public void OnLinux_AFamilyOfWindowsIsTheOneOfTheSameWidths(string family, string? expected) =>
            Assert.Equal(expected, ReplacementOf(family, "DejaVu Sans", "Liberation Sans", "Liberation Serif", "Liberation Mono", "Carlito"));

        [Theory]
        [InlineData("Helvetica", "Arial")]
        [InlineData("Liberation Serif", "Times New Roman")]
        [InlineData("Carlito", "Calibri")]
        [InlineData("Arial", null)]
        public void OnWindows_TheOriginalStandsForItsCopies(string family, string? expected) =>
            Assert.Equal(expected, ReplacementOf(family, "Arial", "Times New Roman", "Courier New", "Calibri", "Tinos"));

        // Whatever is installed here: only one mapping is followed, so every name must lead to a family that is really there, the generic ones too.
        [Fact]
        public void EveryReplacement_LeadsToAnInstalledFamily()
        {
            var context = new HtmlRenderContext();

            Assert.All(InterchangeableFonts.ReplacementsAmong(context.IsRegisteredFontFamily), pair => Assert.True(context.IsFontExists(pair.Missing), pair.Missing));
            Assert.All(FontDefaults.GenericFamilies, generic => Assert.True(context.IsFontExists(generic.Keyword), generic.Keyword));
        }
    }
}
