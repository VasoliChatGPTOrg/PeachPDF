using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A block inside inline elements breaks every one of them around it: what comes before and after it stays in boxes of the same elements, in lines of its own (CSS 2.1 section 9.2.1.1).
    /// The order and the places were measured in Chromium. Protects documents in which the text after such a block was not printed, was printed in the style of another element, or a link
    /// around a block lost its box.
    /// </summary>
    public class BlockInsideNestedInlinesTests
    {
        private static async Task<CssBox> LayOut(string body) =>
            (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 400, pageHeight: 600, margin: 30)).Root;

        // Each line's text, from the top of the page.
        private static string Lines(CssBox root)
        {
            var lines = LayoutHarness.Descendants(root).Append(root).SelectMany(box => box.LineBoxes).Where(line => line.Words.Exists(word => !string.IsNullOrWhiteSpace(word.Text)));
            return string.Join("/", lines.OrderBy(line => line.Words[0].Top).Select(line => string.Join(" ", line.Words.Where(word => !string.IsNullOrWhiteSpace(word.Text)).Select(word => word.Text))));
        }

        private static CssRect Word(CssBox root, string text) => LayoutHarness.Descendants(root).SelectMany(box => box.Words).Single(word => word.Text == text);

        private static List<string> ElementsAround(CssBox root, string word)
        {
            List<string> ids = [];
            for (var box = Word(root, word).OwnerBox; box is not null; box = box.ParentBox)
            {
                if (box.HtmlTag?.TryGetAttribute("id", "") is { Length: > 0 } id && !ids.Contains(id)) ids.Add(id);
            }

            return ids;
        }

        public static TheoryData<string, string> Nestings => new()
        {
            { "x <span>a <span>b <div>BL</div></span> c</span> y", "x a b/BL/c y" },
            { "x <span>a <span>b <div>BL</div> d</span> c</span> y", "x a b/BL/d c y" },
            { "x <span><span><div>BL</div></span> c</span> y", "x/BL/c y" },
            { "<span>a <span>b <span>e <div>BL</div> f</span> g</span> c</span>", "a b e/BL/f g c" },
            { "x <span>a <span>b <div>B1</div> d <div>B2</div> e</span> c</span> y", "x a b/B1/d/B2/e c y" },
            { "x <span>a <div>B1</div><div>B2</div> c</span> y", "x a/B1/B2/c y" },
            { "x <span>a <span>b <div><span>u <div>BL</div> v</span> w</div></span> c</span> y", "x a b/u/BL/v w/c y" },
        };

        [Theory]
        [MemberData(nameof(Nestings))]
        public async Task EveryWordIsInItsPlace(string body, string lines) => Assert.Equal(lines, Lines(await LayOut(body)));

        [Fact]
        public async Task TheTextAfterTheBlockKeepsTheElementsItIsIn()
        {
            var root = await LayOut("x <span id='a' style='color:rgb(255,0,0)'>a <span id='b' style='color:rgb(0,0,255)'>b <div id='d'>BL</div> e</span> c</span> y");

            Assert.Equal(["b", "a"], ElementsAround(root, "e"));
            Assert.Equal(["a"], ElementsAround(root, "c"));
            Assert.Equal(["d", "b", "a"], ElementsAround(root, "BL"));
            Assert.Empty(ElementsAround(root, "y"));
            Assert.Equal(PaintColor.FromArgb(255, 0, 0, 255), Word(root, "e").OwnerBox.ActualColor);
            Assert.Equal(PaintColor.FromArgb(255, 255, 0, 0), Word(root, "c").OwnerBox.ActualColor);
        }

        // The start edge is on the piece before the block and the end edge on the one after it, and the block is not narrowed or coloured by either.
        [Fact]
        public async Task TheEdgesOfTheElementAreAtItsTwoEnds()
        {
            var root = await LayOut("<div id='c'>x<span id='a' style='padding:0 10pt;border:2pt solid;background:#eee'>a<div id='d'>BL</div>c</span>y</div>");
            var (container, block) = (LayoutHarness.FindById(root, "c")!, LayoutHarness.FindById(root, "d")!);

            Assert.Equal(12, Word(root, "a").Left - Word(root, "x").Right, 1);
            Assert.Equal(container.Location.X, Word(root, "c").Left, 1);
            Assert.Equal(12, Word(root, "y").Left - Word(root, "c").Right, 1);
            Assert.Equal(container.Location.X, block.Location.X, 1);
            Assert.Equal(container.ActualRight, block.ActualRight, 1);
        }

        [Fact]
        public async Task AClonedEdgeIsOnBothSidesOfEveryPiece()
        {
            var root = await LayOut("<div>x<span style='padding:0 10pt;box-decoration-break:clone'>a<div>BL</div>c</span>y</div>");

            Assert.Equal(Word(root, "x").Left + 10, Word(root, "c").Left, 1);
        }

        // An edge is content of a line: the start of the element stands alone in the line above the block.
        [Theory]
        [InlineData("padding-left:10pt", true)]
        [InlineData("color:red", false)]
        public async Task AnEdgeBeforeTheBlockHasALineOfItsOwn(string style, bool hasLine)
        {
            var root = await LayOut($"<div id='c'><span style='{style}'><div id='d'>BL</div>c</span></div>");
            var above = LayoutHarness.FindById(root, "d")!.Location.Y - LayoutHarness.FindById(root, "c")!.Location.Y;

            if (hasLine) Assert.InRange(above, 8, 40);
            else Assert.Equal(0, above, 1);
        }

        [Fact]
        public async Task WhatMovesTheElementMovesTheBlock()
        {
            const string Body = "<div>x <span style='position:relative;left:{0}'>a <div id='d'>BL</div> c</span></div>";
            var (still, moved) = (await LayOut(string.Format(Body, "0")), await LayOut(string.Format(Body, "20pt")));

            Assert.Equal(20, Word(moved, "BL").Left - Word(still, "BL").Left, 1);
            Assert.Equal(20, Word(moved, "c").Left - Word(still, "c").Left, 1);
        }

        // A float does not break the element it is in.
        [Fact]
        public async Task AFloatBesideTheBlockStaysInTheLine()
        {
            var root = await LayOut("<div>x <span>a <span id='f' style='float:right;width:30pt'>F</span> b <div>BL</div> c</span></div>");

            Assert.Equal(Word(root, "a").Top, Word(root, "b").Top, 1);
            Assert.True(Word(root, "BL").Top > Word(root, "b").Top + 5);
        }
    }
}
