using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>
/// A vertical box's auto width is its content's block-axis extent. Its auto horizontal margins are resolved against that final width, not the
/// width it had before its content shrank it, so <c>margin: 0 auto</c> keeps centering it in the containing block (CSS 2.1 section 10.3.3).
/// </summary>
public class VerticalAutoWidthRecentreTests
{
    private static async Task<(CssBox Parent, CssBox Child)> LayoutAsync(string writingMode, string childStyle)
    {
        var html = LayoutHarness.Wrap(
            $"<div id='parent' style='width:400pt'><div id='child' style='writing-mode:{writingMode};height:120pt;font-size:16pt;{childStyle}'>ab cd</div></div>");
        var (root, _) = await LayoutHarness.LayoutAsync(html, margin: 0);

        return (LayoutHarness.FindById(root, "parent")!, LayoutHarness.FindById(root, "child")!);
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public async Task AMaxWidthClampedBox_ThatShrinksToItsContent_StaysCentred(string writingMode)
    {
        var (parent, child) = await LayoutAsync(writingMode, "max-width:300pt;margin:0 auto");

        var width = child.ActualRight - child.Location.X;
        Assert.True(width < 100, $"the box should have shrunk to its content, but is {width} wide");
        Assert.Equal(parent.ClientLeft + (400 - width) / 2, child.Location.X, 2);
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public async Task APlainAutoWidthBox_WithAutoMargins_IsCentredAtItsFinalWidth(string writingMode)
    {
        var (parent, child) = await LayoutAsync(writingMode, "margin:0 auto");

        var width = child.ActualRight - child.Location.X;
        Assert.Equal(parent.ClientLeft + (400 - width) / 2, child.Location.X, 2);
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public async Task AnAutoLeftMargin_PushesTheShrunkBoxToTheContainingBlocksRightEdge(string writingMode)
    {
        var (parent, child) = await LayoutAsync(writingMode, "margin-left:auto;margin-right:10pt");

        Assert.Equal(parent.ClientLeft + 400 - 10, child.ActualRight, 2);
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public async Task TheBoxesWordsMoveWithIt(string writingMode)
    {
        var (_, child) = await LayoutAsync(writingMode, "margin:0 auto");

        foreach (var word in child.LineBoxes.SelectMany(l => l.Words))
        {
            Assert.InRange(word.Left, child.Location.X - 1, child.ActualRight + 1);
            Assert.InRange(word.Right, child.Location.X - 1, child.ActualRight + 1);
        }
    }

    /// <summary>
    /// No auto margin to resolve: with every value given, the margin at the end of the containing block's lines is the one that is not kept (CSS 2.1 section 10.3.3, which
    /// CSS Writing Modes 4 section 7.1 has for the box of an orthogonal flow too), so the box stands at their start, whichever side its own lines begin at.
    /// Browsers place both boxes there; the vertical-rl one stood at the end edge before.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public async Task AFixedMarginBox_StandsAtTheStartOfItsContainer(string writingMode)
    {
        var (parent, child) = await LayoutAsync(writingMode, "margin-left:7pt");
        Assert.Equal(parent.ClientLeft + 7, child.Location.X, 2);
    }
}
