using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// How wide a flex row is that is sized to its content, where its items state a <c>flex-basis</c> (css-flexbox-1 section 9.9.1).
    /// </summary>
    public class WidthOfAFlexRowFromItsBasesTests
    {
        // It counted with the width of its content only, and the row was too narrow for its items.
        [Theory]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 30px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 37.5,9.4; e 55.3,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 100px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 90,9.4; e 152.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:1 0 100px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 90,9.4; e 152.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 100px;max-width:60px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 60,9.4; e 92.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 100px;width:50px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 90,9.4; e 152.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 30px;padding:0 5px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 9.3,9.4; bb 9.3,29.4; cccccc 48.7,9.4; e 70.3,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 60px;box-sizing:border-box;padding:0 5px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 9.3,9.4; bb 23.2,9.4; cccccc 63.7,9.4; e 92.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 calc(40px + 1em)}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 55,9.4; e 82.8,9.4")]
        public Task AnItemThatDoesNotShrink_IsAsWideAsItsBasis(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // It counted with the width of its content, and left the room beside it empty.
        [Theory]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 30px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 37.5,9.4; e 55.3,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 10px;min-width:0}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 22.5,9.4; e 17.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 30px;min-width:0}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 37.5,9.4; e 47.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 10px}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 26.1,9.4; e 43.9,9.4")]
        public Task AnItemThatDoesNotGrow_IsNoWiderThanItsBasis(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // A percentage has nothing to refer to there, zero percent as little as any other.
        [Theory]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 0%}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 26.1,9.4; e 57.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 20%}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 5.6,29.4; cccccc 26.1,9.4; e 57.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:1 0 calc(20% + 20px)}</style><div style='float:left'><div class=r><p>aa bb</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; bb 19.5,9.4; cccccc 41,9.4; e 57.8,9.4")]
        public Task ABasisInPercent_IsTheWidthOfTheContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // Its narrowest width does not follow the basis.
        [Theory]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 10px;min-width:0}</style><div style='float:left'><div class=r style='flex-wrap:wrap'><p>aa</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; cccccc 22.5,9.4; e 32.8,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 0 30px}</style><div style='float:left'><div class=r style='flex-wrap:wrap'><p>aa</p><p>cccccc</p></div></div><span>e</span>", "aa 5.6,9.4; cccccc 37.5,9.4; e 55.3,9.4")]
        public Task AWrappingRow_IsAsWideAsItsWidestWord(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // They gave up a hundredth of a point for want of room, and the last word of the widest wrapped.
        [Theory]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:1 1 auto}</style><div style='float:left'><div class=r><p>aa</p><p>cccccc dd</p><p>f</p></div></div><span>e</span>", "aa 5.6,9.4; cccccc 26.1,9.4; dd 49.4,9.4; f 56.4,9.4; e 60.6,9.4")]
        [InlineData("<style>p{margin:0}.r{display:flex}.r>p{flex:0 1 auto}</style><div style='float:left'><div class=r><p>aa</p><p>cccccc dd</p><p>f</p><p>g</p></div></div><span>e</span>", "aa 5.6,9.4; cccccc 26.1,9.4; dd 49.4,9.4; f 56.4,9.4; g 60.6,9.4; e 66.1,9.4")]
        public Task ItemsThatFillTheRowExactly_KeepTheirTextOnOneLine(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}
