using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Where pictures and small boxes stand and how large they are, against the numbers Chromium has for the same documents: nothing in them depends on a font. Each expected
    /// box is the left and top edge, the width and the height in points of the element with that ID.
    /// </summary>
    public partial class PictureAndSmallBoxGeometryTests
    {
        /// <summary>Pictures in flex rows and columns (CSS Flexbox 1 sections 4.5, 9.2, 9.7 and 9.8.1): the size a line shares is that of the unlimited content, and what an item may not go below is what its ratio makes of a width or height it is given.</summary>
        [Theory]
        // A picture that is as wide as the row is the smaller of that and its own width, and gives way no further.
        [InlineData("<div style='width:150pt;display:flex;align-items:flex-start'><img id=a {600x300} style='width:100%'><img id=b {60x30} style='width:100%'></div>", "a 20 20 150 75; b 170 20 45 22.5")]
        // The same for one with a limit in percent beside a box.
        [InlineData("<div style='width:150pt;display:flex;align-items:flex-start'><img id=a {600x300} style='max-width:40%'><div id=b style='flex:1;height:10pt'></div></div>", "a 20 20 60 30; b 80 20 90 10")]
        // Pictures in figures.
        [InlineData("<div style='width:150pt;display:flex;align-items:flex-start'><figure id=a style='margin:0'><img id=b {600x300} style='display:block;max-width:100%'></figure><figure id=c style='margin:0'><img id=d {60x30} style='display:block;max-width:100%'></figure></div>", "a 20 20 136.4 68.2; b 20 20 136.4 68.2; c 156.4 20 13.6 6.8; d 156.4 20 13.6 6.8")]
        // A picture stretched by a row of a stated height is as wide as its ratio makes it.
        [InlineData("<div style='width:300pt;height:80pt;display:flex'><img id=a {60x30} style='max-width:100pt'><img id=b {60x30}></div>", "a 20 20 100 80; b 120 20 160 80")]
        // One stretched by a row that is as high as its items keeps its width.
        [InlineData("<div style='width:300pt;min-height:80pt;display:flex'><img id=a {96x48}><img id=b {96x48} style='align-self:flex-end'></div>", "a 20 20 72 80; b 92 64 72 36")]
        // A column shares its height, and the width follows.
        [InlineData("<div style='width:300pt;height:100pt;display:flex;flex-direction:column;align-items:center'><img id=a {96x48} style='flex:1'></div>", "a 70 20 200 100")]
        // A column as high as its items does not lose the picture that starts from nothing.
        [InlineData("<div style='width:160pt;display:flex;flex-direction:column;align-items:flex-start'><img id=a {40x80} style='flex:1'><div id=b style='height:10pt;width:50pt'></div></div>", "a 20 20 30 60; b 20 80 50 10")]
        // An item with a small basis is not lower than its content.
        [InlineData("<div style='width:160pt;display:flex;flex-direction:column'><div id=a style='flex:0 0 5pt'><div style='height:30pt'></div></div><div id=b style='height:10pt'></div></div>", "a 20 20 160 30; b 20 50 160 10")]
        // A small basis under border-box leaves the padding.
        [InlineData("<div style='width:200pt;height:60pt;display:flex'><div id=a style='flex:.4;min-width:0;padding:3pt;box-sizing:border-box'></div><div id=b style='flex:1;min-width:0'></div></div>", "a 20 20 61.4 60; b 81.4 20 138.6 60")]
        // An item held at its maximum leaves the rest to give way.
        [InlineData("<div style='width:150pt;display:flex'><div id=a style='flex:0 1 450pt;max-width:60pt;height:10pt'></div><div id=b style='flex:0 1 235pt;height:10pt'></div></div>", "a 20 20 60 10; b 80 20 90 10")]
        // An item gives way in proportion to its content, not to its padding.
        [InlineData("<div style='width:150pt;display:flex'><div id=a style='flex:0 1 100pt;padding:0 30pt;height:10pt'></div><div id=b style='flex:0 1 100pt;height:10pt'></div></div>", "a 20 20 105 10; b 125 20 45 10")]
        // A picture with a border and padding in a row, a column and stretched.
        [InlineData("<div style='width:200pt;display:flex'><img id=a {60x30} style='border:4px solid;padding:3pt'><img id=b {60x30} style='border:4px solid;padding:3pt;box-sizing:border-box;width:50pt;align-self:flex-start'><div style='display:flex;flex-direction:column;align-items:flex-start'><img id=c {60x30} style='border:4px solid;padding:3pt'><img id=d {60x30}></div></div>", "a 20 20 57 57; b 77 20 50 31; c 127 20 57 34.5; d 127 54.5 45 22.5")]
        // The minimum width of a picture with padding.
        [InlineData("<div style='width:120pt;display:flex;align-items:flex-start'><img id=a {60x30} style='min-width:40pt;padding:3pt'><div id=b style='flex:none;width:100pt;height:9pt'></div></div>", "a 20 20 46 26; b 66 20 100 9")]
        public Task FlexItemsWithPictures(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>A picture whose width or maximum width is a percentage of a box that is sized to its content counts there with the width it has by itself (css-sizing-3 section 5.2.1), and with nothing where the box asks for its smallest width (section 5.2.2). It counted with nothing for both, so such a float, cell or grid column was empty or as wide as the picture could be.</summary>
        [Theory]
        // A float is as wide as its picture, and the picture has the percentage of that.
        [InlineData("<div style='width:150pt'><div id=a style='float:left'><img id=b {60x30} style='display:block;width:50%'></div></div>", "a 20 20 45 11.3; b 20 20 22.5 11.3")]
        // A picture limited to the width of its float.
        [InlineData("<div style='width:150pt'><div id=a style='float:left'><img id=b {600x300} style='display:block;max-width:100%'></div></div>", "a 20 20 150 75; b 20 20 150 75")]
        // A small box.
        [InlineData("<div style='width:150pt;line-height:0;font-size:0'><div id=a style='display:inline-block'><img id=b {60x30} style='width:100%'></div></div>", "a 20 20 45 22.5; b 20 20 45 22.5")]
        // Table cells.
        [InlineData("<table id=a style='width:150pt;border-spacing:0'><tr><td id=b style='padding:0'><img id=c {600x300} style='display:block;width:100%'><td id=d style='padding:0'><div style='width:20pt;height:9pt'></div></table>", "a 20 20 150 65; b 20 20 130 65; c 20 20 130 65; d 150 20 20 65")]
        // Table cells share the room by what their pictures ask for.
        [InlineData("<div style='width:150pt'><table id=a style='border-spacing:0'><tr><td style='padding:0'><img id=b {600x300} style='display:block;width:100%'><td style='padding:0'><img id=c {60x30} style='display:block;width:100%'></table></div>", "a 20 20 150 68.2; b 20 20 136.4 68.2; c 156.4 50.7 13.6 6.8")]
        // Grid columns.
        [InlineData("<div style='width:150pt;display:grid;grid-template-columns:auto auto;align-items:start'><div id=a><img id=b {60x30} style='display:block;width:50%'></div><div id=c><div style='width:20pt;height:9pt'></div></div></div>", "a 20 20 87.5 21.9; b 20 20 43.7 21.9; c 107.5 20 62.5 9")]
        public Task PicturesInPercentOfTheirContainer(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Absolutely positioned pictures (CSS 2.1 sections 10.3.8 and 10.6.5). One with a height in percent was not drawn at all, one in a line of text parted the line, and automatic margins were left out.</summary>
        [Theory]
        // The height in percent of a page with a stated height.
        [InlineData("<div style='position:relative;width:200pt;height:120pt'><img id=a {60x30} style='position:absolute;height:100%'></div>", "a 20 20 240 120")]
        // The height in percent of a box that is as high as its content.
        [InlineData("<div style='position:relative;width:200pt'><img id=a {40x80} style='position:absolute;top:0;right:0;height:50%'><div style='height:90pt'></div></div>", "a 197.5 20 22.5 45")]
        // Centred by automatic margins.
        [InlineData("<div style='position:relative;width:200pt;height:120pt'><img id=a {60x30} style='position:absolute;left:0;right:0;margin:auto'><img id=b {60x30} style='position:absolute;top:0;bottom:0;left:0;right:0;margin:auto'></div>", "a 97.5 20 45 22.5; b 97.5 68.8 45 22.5")]
        // One automatic margin, and margins that push from the right and the bottom.
        [InlineData("<div style='position:relative;width:200pt;height:120pt'><img id=a {60x30} style='position:absolute;left:0;right:0;margin-left:auto'><div id=b style='position:absolute;right:10pt;bottom:10pt;width:30pt;height:20pt;margin:0 5pt 6pt 0'></div></div>", "a 175 20 45 22.5; b 175 104 30 20")]
        // Margins in percent of the containing block.
        [InlineData("<div style='position:relative;width:200pt;height:120pt'><img id=a {60x30} style='position:absolute;left:0;top:0;margin:10%'></div>", "a 40 40 45 22.5")]
        // Among the boxes of a line it takes no room.
        [InlineData("<div style='position:relative;width:200pt;line-height:0;font-size:0'><div id=a style='display:inline-block;width:20pt;height:30pt'></div><img id=b {60x30} style='position:absolute;left:100pt;top:0'><div id=c style='display:inline-block;width:20pt;height:30pt'></div></div>", "a 20 20 20 30; b 120 20 45 22.5; c 40 20 20 30")]
        // With a border and padding, inside and outside of its stated size.
        [InlineData("<div style='position:relative;width:200pt;height:120pt'><img id=a {60x30} style='position:absolute;left:5pt;top:5pt;width:60pt;border:4px solid;padding:3pt'><img id=b {60x30} style='position:absolute;left:100pt;top:5pt;width:60pt;border:4px solid;padding:3pt;box-sizing:border-box'></div>", "a 25 25 72 42; b 120 25 60 36")]
        // An item of a flex container that is positioned.
        [InlineData("<div style='position:relative;width:200pt;height:120pt;display:flex'><img id=a {60x30} style='position:absolute;bottom:0;right:0'><div id=b style='width:30pt;height:9pt'></div></div>", "a 175 117.5 45 22.5; b 20 20 30 9")]
        public Task PositionedPictures(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Inline-blocks are placed as whole boxes: their margin box makes the height of the line (CSS 2.1 section 10.8).</summary>
        [Theory]
        // A paragraph that holds only an empty one has a line.
        [InlineData("<div id=a style='width:200pt;line-height:18pt'><span style='display:inline-block'></span></div><div id=b style='height:5pt'></div>", "a 20 20 200 18; b 20 38 360 5")]
        // The line is as high as the margin box, and the next one follows it.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:20pt;height:30pt;margin:5pt 4pt 7pt 3pt'></div></div><div id=b style='height:5pt'></div>", "a 23 25 20 30; b 20 62 360 5")]
        // Boxes on the top and the bottom of a line.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:20pt;height:50pt'></div><div id=b style='display:inline-block;width:20pt;height:10pt;vertical-align:top'></div><div id=c style='display:inline-block;width:20pt;height:10pt;vertical-align:bottom'></div></div>", "a 20 20 20 50; b 40 20 20 10; c 60 60 20 10")]
        // Raised, lowered and in percent of its line height.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:20pt;height:20pt'></div><div id=b style='display:inline-block;width:20pt;height:20pt;vertical-align:8pt'></div><div id=c style='display:inline-block;width:20pt;height:20pt;vertical-align:-6pt'></div><div id=d style='display:inline-block;width:20pt;height:20pt;line-height:20pt;vertical-align:50%'></div></div>", "a 20 30 20 20; b 40 22 20 20; c 60 36 20 20; d 80 20 20 20")]
        // Moved by a relative position.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:20pt;height:20pt;position:relative;left:5pt;top:4pt'></div><div id=b style='display:inline-block;width:20pt;height:20pt'></div></div>", "a 25 24 20 20; b 40 20 20 20")]
        // Those that do not fit begin another line.
        [InlineData("<div style='width:100pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:60pt;height:20pt'></div><div id=b style='display:inline-block;width:40pt;height:10pt'></div><div id=c style='display:inline-block;width:20pt;height:10pt;margin-top:4pt'></div></div>", "a 20 20 60 20; b 80 30 40 10; c 20 44 20 10")]
        // One holding others is as wide as they are, with its padding.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;padding:3pt;border:4px solid'><div id=b style='display:inline-block;width:30pt;height:10pt'></div><div id=c style='display:inline-block;width:30pt;height:15pt'></div></div></div>", "a 20 20 72 27; b 26 31 30 10; c 56 26 30 15")]
        // The first line indent of a box counts in its width.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;text-indent:12pt'><div id=b style='display:inline-block;width:30pt;height:10pt;text-indent:0'></div></div></div>", "a 20 20 42 10; b 32 20 30 10")]
        // A float beside a line of boxes.
        [InlineData("<div style='width:200pt;font-size:0;line-height:0'><div id=a style='display:inline-block;width:20pt;height:30pt'></div><div id=b style='float:right;width:40pt;height:10pt'></div><div id=c style='display:inline-block;width:20pt;height:10pt;vertical-align:top'></div></div>", "a 20 20 20 30; b 180 20 40 10; c 40 20 20 10")]
        public Task SmallBoxesInALine(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Items and tables on one baseline (css-flexbox-1 sections 8.3 and 8.5, css-align-3 section 9.1, CSS 2.1 section 10.8.1). Only lines of text had one: a picture or a line of small boxes stood at the top, the margins of the items were left out, and an inline table stood on its last row.</summary>
        [Theory]
        // Boxes without text stand on it by their border box, and their margins count.
        [InlineData("<div style='display:flex;align-items:baseline;line-height:0'><div id=a style='width:40pt;height:20pt;margin-top:5pt'></div><div id=b style='width:30pt'><img id=c {60x30} style='width:30pt'></div><img id=d {60x30} style='width:20pt;margin:3pt'><div id=e style='width:20pt;height:8pt;margin-bottom:9pt'></div></div><div id=f style='height:5pt'></div>", "a 20 25 40 20; b 60 30 30 15; c 60 30 30 15; d 93 35 20 10; e 116 37 20 8; f 20 54 360 5")]
        // On each line of a container that wraps.
        [InlineData("<div style='display:flex;flex-wrap:wrap;width:80pt;align-items:baseline;line-height:0'><div id=a style='width:40pt;height:20pt;margin-top:5pt'></div><div id=b style='width:30pt'><img id=c {60x30} style='width:30pt'></div><img id=d {60x30} style='width:20pt;margin:3pt'><div id=e style='width:20pt;height:8pt;margin-bottom:9pt'></div></div><div id=f style='height:5pt'></div>", "a 20 25 40 20; b 60 30 30 15; c 60 30 30 15; d 23 48 20 10; e 46 50 20 8; f 20 67 360 5")]
        // From the other side.
        [InlineData("<div style='display:flex;flex-wrap:wrap-reverse;height:80pt;align-content:flex-start;align-items:baseline;line-height:0'><div id=a style='width:40pt;height:20pt;margin-top:5pt'></div><div id=b style='width:30pt;height:12pt;margin-bottom:7pt'></div></div>", "a 20 73 40 20; b 60 81 30 12")]
        // Lines that hold only small boxes.
        [InlineData("<div style='display:flex;align-items:baseline;line-height:0;font-size:0'><div id=a style='padding-top:10pt'><span id=b style='display:inline-block;width:20pt;height:30pt'></span></div><div id=c><span id=d style='display:inline-block;width:20pt;height:10pt'></span></div></div>", "a 20 20 20 40; b 20 30 20 30; c 40 50 20 10; d 40 50 20 10")]
        // A row of a grid.
        [InlineData("<div style='display:grid;grid-template-columns:50pt 50pt 50pt;align-items:baseline;line-height:0'><div id=a style='width:40pt;height:20pt;margin-top:5pt'></div><div id=b style='width:30pt'><img id=c {60x30} style='width:30pt'></div><img id=d {60x30} style='width:20pt;margin:3pt'></div><div id=f style='height:5pt'></div>", "a 20 25 40 20; b 70 30 30 15; c 70 30 30 15; d 123 35 20 10; f 20 48 360 5")]
        // The last lines of a row of a grid.
        [InlineData("<div style='display:grid;grid-template-columns:50pt 50pt 50pt;align-items:last baseline;line-height:0;font-size:0'><div id=a style='width:40pt;height:20pt;margin-top:5pt'></div><div id=b style='width:30pt'><img id=c {60x30} style='width:30pt'></div><div id=d style='padding-bottom:7pt'><span id=e style='display:inline-block;width:10pt;height:12pt'></span></div></div><div id=f style='height:5pt'></div>", "a 20 25 40 20; b 70 30 30 15; c 70 30 30 15; d 120 33 50 19; e 120 33 10 12; f 20 52 360 5")]
        // An inline table has the baseline of its first row.
        [InlineData("<div style='line-height:0;font-size:0'><span id=a style='display:inline-block;width:10pt;height:20pt'></span><table id=b style='display:inline-table;border-spacing:0'><tr><td id=c style='padding:3pt'><div style='width:20pt;height:10pt'></div><tr><td id=d style='padding:3pt'><div style='height:10pt'></div></table><span id=e style='display:inline-block;width:10pt;height:4pt'></span></div>", "a 20 20 10 20; b 30 27 26 32; c 30 27 26 16; d 30 43 26 16; e 56 36 10 4")]
        public Task SharedBaselines(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Captions (CSS 2.1 sections 17.4 and 17.5.2). A table was as narrow as its cells, with a longer caption running out on both sides; the top margin of a caption was counted above the table and in it, and its side margins and width not at all.</summary>
        [Theory]
        // The table is as wide as its caption needs.
        [InlineData("<table id=a style='border-spacing:0'><caption id=b><div style='width:90pt;height:10pt'></div><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 20 20 90 25; b 20 20 90 10; d 20 30 90 15; z 20 45 360 5")]
        // Wider than it says to be.
        [InlineData("<table id=a style='border-spacing:0;width:30pt;max-width:40pt'><caption id=b style='padding:0 5pt'><div style='width:90pt;height:10pt'></div><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 20 20 100 25; b 20 20 100 10; d 20 30 100 15; z 20 45 360 5")]
        // With fixed columns too.
        [InlineData("<table id=a style='border-spacing:0;table-layout:fixed;width:30pt'><caption id=b><div style='width:90pt;height:10pt'></div><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 20 20 90 25; b 20 20 90 10; d 20 30 90 15; z 20 45 360 5")]
        // The margins of a caption stay between it and the table.
        [InlineData("<div style='height:5pt'></div><table id=a style='border-spacing:0;width:100pt;margin:4pt'><caption id=b style='margin:7pt;height:9pt'><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 24 29 100 38; b 31 36 86 9; d 24 52 100 15; z 20 71 360 5")]
        // Below the table.
        [InlineData("<div style='height:5pt'></div><table id=a style='border-spacing:0;width:100pt;margin:4pt'><caption id=b style='margin:7pt;height:9pt;caption-side:bottom'><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 24 29 100 38; b 31 51 86 9; d 24 29 100 15; z 20 71 360 5")]
        // A caption with a width, in the middle and at the end.
        [InlineData("<table id=a style='border-spacing:0;width:100pt'><caption id=b style='margin:auto;width:40pt;height:9pt'></caption><caption id=c style='margin-left:auto;width:40pt;height:9pt'></caption><tr><td id=d style='padding:3pt'><div style='width:10pt;height:9pt'></div></table><div id=z style='height:5pt'></div>", "a 20 20 100 33; b 50 20 40 9; c 80 29 40 9; d 20 38 100 15; z 20 53 360 5")]
        public Task TableCaptions(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>A table beside a float keeps its border box, not its margins, out of the float (CSS 2.1 section 9.5), and is centered in the room that is left.</summary>
        [Theory]
        // Below a float that leaves too little room.
        [InlineData("<div style='float:right;height:25pt;width:120pt'></div><table id=a style='width:300pt;height:9pt'><tr><td></table><div id=z style='height:5pt'></div>", "a 20 45 300 9; z 20 54 360 5")]
        // Its margin reaches over the float.
        [InlineData("<div style='float:left;margin:4pt;height:25pt;width:120pt'></div><table id=a style='width:100pt;height:9pt;margin:2pt 9pt'><tr><td></table><div id=z style='height:5pt'></div>", "a 148 22 100 9; z 20 33 360 5")]
        // In the middle of the room beside the float.
        [InlineData("<div style='float:left;margin:4pt;height:25pt;width:120pt'></div><table id=a style='width:100pt;height:9pt;margin:2pt auto'><tr><td></table><div id=z style='height:5pt'></div>", "a 214 22 100 9; z 20 33 360 5")]
        // At the end of that room.
        [InlineData("<div style='float:right;margin:4pt;height:25pt;width:120pt'></div><table id=a style='width:100pt;height:9pt;margin:2pt 9pt 2pt auto'><tr><td></table><div id=z style='height:5pt'></div>", "a 152 22 100 9; z 20 33 360 5")]
        public Task TablesBesideFloats(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>A block in normal flow that is a formatting context of its own keeps its border box out of the floats beside it (CSS 2.1 section 9.5): it is narrowed to the room they leave when its width is automatic, and goes below them when it does not fit. It lay under them.</summary>
        [Theory]
        // A block with overflow is narrowed to the room.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='overflow:hidden'><div id=b style='height:9pt'></div></div><div id=c style='height:5pt'></div></div>", "a 80 20 140 9; b 80 20 140 9; c 20 29 200 5")]
        // Its margins reach over the float, and on the other side they count.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='overflow:hidden;height:9pt;margin:3pt 7pt 3pt 70pt'></div><div id=b style='overflow:hidden;height:9pt;margin:3pt 7pt'></div></div>", "a 90 23 123 9; b 80 35 133 9")]
        // With a stated width beside the float or below it.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='overflow:hidden;width:140pt;height:9pt'></div><div id=b style='overflow:hidden;width:141pt;height:9pt'></div></div>", "a 80 20 140 9; b 20 60 141 9")]
        // Between two floats, below the shorter one when it needs more room.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div style='float:right;width:80pt;height:20pt'></div><div id=a style='overflow:hidden;height:9pt'></div><div id=b style='overflow:hidden;min-width:100pt;height:9pt'></div></div>", "a 80 20 60 9; b 80 40 140 9")]
        // With a limited width, centred and at the end of the room.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='overflow:hidden;max-width:100pt;height:9pt'></div><div id=b style='overflow:hidden;width:100pt;height:9pt;margin:0 auto'></div><div id=c style='overflow:hidden;width:100pt;height:9pt;margin-left:auto'></div></div>", "a 80 20 100 9; b 100 29 100 9; c 120 38 100 9")]
        // In right-to-left text.
        [InlineData("<div dir=rtl style='width:200pt'><div style='float:right;width:60pt;height:40pt'></div><div id=a style='overflow:hidden;height:9pt'></div><div id=b style='overflow:hidden;width:100pt;height:9pt'></div></div>", "a 20 20 140 9; b 60 29 100 9")]
        // Flex and grid containers, a flow root and a fieldset.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:90pt'></div><div id=a style='display:flex;height:9pt'><div id=b style='flex:1'></div></div><div id=c style='display:grid;height:9pt;grid-template-columns:1fr 1fr'><div id=d></div><div id=e></div></div><div id=f style='display:flow-root;height:9pt'></div><fieldset id=g style='margin:0;padding:0;border:0;height:9pt'></fieldset></div>", "a 80 20 140 9; b 80 20 140 9; c 80 29 140 9; d 80 29 70 9; e 150 29 70 9; f 80 38 140 9; g 80 47 140 9")]
        // A horizontal rule.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><hr id=a style='margin:6pt 0;border:0;height:3pt'></div>", "a 80 26 140 3")]
        // Moved by a relative position from where it stands beside the float.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='overflow:hidden;height:9pt;position:relative;left:6pt;top:3pt'><div id=b style='height:4pt'></div></div></div>", "a 86 23 140 9; b 86 23 140 4")]
        // One tall enough to reach a float that begins lower.
        [InlineData("<div style='width:200pt'><div style='float:left;width:40pt;height:20pt'></div><div style='float:left;clear:left;width:80pt;height:20pt'></div><div id=a style='overflow:hidden;height:15pt'></div><div id=b style='overflow:hidden;height:15pt'></div></div>", "a 60 20 160 15; b 100 35 120 15")]
        // A block that is no formatting context goes under the float.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='height:9pt'><div id=b style='overflow:hidden;height:9pt'></div></div></div>", "a 20 20 200 9; b 80 20 140 9")]
        // One that clears keeps its padding and border.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><div id=a style='clear:both;padding-left:8pt;border-left:3pt solid;height:9pt'></div><div id=b style='height:5pt'></div></div>", "a 20 60 200 9; b 20 69 200 5")]
        public Task BlocksBesideFloats(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>The width a table without a stated one takes at most is the room beside the floats (CSS 2.1 section 9.5), what its margins leave of the containing block, or what is between its offsets (section 10.3.7).</summary>
        [Theory]
        // Narrowed to the room beside a float.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><table id=a style='border-spacing:0;line-height:0;font-size:0'><tr><td style='padding:0'><i style='display:inline-block;width:50pt;height:9pt'></i><i style='display:inline-block;width:50pt;height:9pt'></i><i id=b style='display:inline-block;width:50pt;height:9pt'></i></table></div>", "a 80 20 140 18; b 80 29 50 9")]
        // Below the float when its smallest width does not fit.
        [InlineData("<div style='width:200pt'><div style='float:left;width:60pt;height:40pt'></div><table id=a style='border-spacing:0'><tr><td style='padding:0'><div id=b style='width:150pt;height:9pt'></div></table></div>", "a 20 60 150 9; b 20 60 150 9")]
        // Its margins leave it less room.
        [InlineData("<div style='width:200pt'><table id=a style='border-spacing:0;line-height:0;font-size:0;margin:0 30pt'><tr><td style='padding:0'><i style='display:inline-block;width:60pt;height:9pt'></i><i id=b style='display:inline-block;width:60pt;height:9pt'></i><i id=c style='display:inline-block;width:60pt;height:9pt'></i></table></div>", "a 50 20 140 18; b 110 20 60 9; c 50 29 60 9")]
        // Between the offsets of an absolute position.
        [InlineData("<div style='width:200pt;height:60pt;position:relative'><table id=a style='position:absolute;left:20pt;right:30pt;border-spacing:0;line-height:0;font-size:0'><tr><td style='padding:0'><i style='display:inline-block;width:60pt;height:9pt'></i><i id=b style='display:inline-block;width:60pt;height:9pt'></i><i id=c style='display:inline-block;width:60pt;height:9pt'></i></table></div>", "a 40 20 150 18; b 100 20 60 9; c 40 29 60 9")]
        public Task AutomaticTableWidths(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Where flex and grid containers, and lines in a block with a limited width, stand (CSS 2.1 sections 10.3.3 and 10.4).</summary>
        [Theory]
        // Flex and grid containers in right-to-left text.
        [InlineData("<div dir=rtl style='width:200pt'><div id=a style='display:flex;width:90pt;height:9pt'></div><div id=b style='display:grid;max-width:90pt;height:9pt'></div><div id=c style='display:flex;width:90pt;height:9pt;margin:0 auto 0 0'></div></div>", "a 130 20 90 9; b 130 29 90 9; c 20 38 90 9")]
        // Pushed by an automatic margin.
        [InlineData("<div style='width:200pt'><div id=a style='display:flex;width:90pt;height:9pt;margin-left:auto'></div><div id=b style='display:grid;width:90pt;height:9pt;margin:0 auto'></div></div>", "a 130 20 90 9; b 75 29 90 9")]
        // A vertical grid stands at the start of its horizontal block.
        [InlineData("<div style='width:200pt'><div id=a style='display:grid;writing-mode:vertical-rl;height:30pt;grid-template-rows:25pt 25pt'></div></div><div dir=rtl style='width:200pt'><div id=b style='display:grid;writing-mode:vertical-rl;height:30pt;grid-template-rows:25pt 25pt'></div></div>", "a 20 20 50 30; b 170 50 50 30")]
        // An empty grid is as large as its tracks.
        [InlineData("<div style='width:200pt'><div id=a style='display:grid;grid-template-rows:25pt 25pt'></div><div id=b style='display:inline-grid;grid-template:25pt 25pt/30pt 10pt'></div></div>", "a 20 20 200 50; b 20 70 40 50")]
        // The small boxes of a block with a limited width wrap in it.
        [InlineData("<div style='width:200pt'><div id=a style='max-width:70pt;line-height:0;font-size:0'><i id=b style='display:inline-block;width:40pt;height:9pt'></i><i id=c style='display:inline-block;width:40pt;height:9pt'></i></div></div>", "a 20 20 70 18; b 20 20 40 9; c 20 29 40 9")]
        public Task ContainersInTheirBlock(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>What a box takes from its content when it is sized to it (css-sizing-3 sections 5.1 and 5.2): the width a box in it has within its own limits, and its margins. A max-width or min-width in it was not regarded.</summary>
        [Theory]
        // The limit of a block is the width the float around it takes.
        [InlineData("<div id=a style='float:left;line-height:0;font-size:0'><div id=b style='max-width:70pt'><i style='display:inline-block;width:40pt;height:9pt'></i> <i style='display:inline-block;width:40pt;height:9pt'></i></div></div>", "a 20 20 70 18; b 20 20 70 18")]
        // A smallest width, and a limit with border, padding and margin.
        [InlineData("<div id=a style='float:left'><div style='min-width:80pt;height:9pt'></div></div><div id=b style='float:left;line-height:0;font-size:0'><div style='max-width:50pt;padding:0 5pt;border:3pt solid;margin:0 7pt'><i style='display:inline-block;width:40pt;height:9pt'></i> <i style='display:inline-block;width:40pt;height:9pt'></i></div></div>", "a 20 20 80 9; b 100 20 80 24")]
        // Of a small box, a float, a flex item and a grid item.
        [InlineData("<div id=a style='float:left;line-height:0;font-size:0'><div style='display:inline-block;width:30pt;min-width:50pt;height:9pt'></div></div><div id=b style='float:left;clear:left'><div style='float:left;width:90pt;max-width:50pt;height:9pt'></div></div><div id=c style='float:left;clear:left'><div style='display:flex'><div style='flex:none;width:90pt;max-width:50pt;height:9pt'></div></div></div><div id=d style='float:left;clear:left'><div style='display:grid'><div style='width:90pt;max-width:50pt;height:9pt'></div></div></div>", "a 20 20 50 9; b 20 29 50 9; c 20 38 50 9; d 20 47 50 9")]
        // Of a block in a table cell.
        [InlineData("<table id=a style='border-spacing:0'><tr><td id=b style='padding:0'><div style='max-width:60pt;line-height:0;font-size:0'><i style='display:inline-block;width:40pt;height:9pt'></i> <i style='display:inline-block;width:40pt;height:9pt'></i></div></td><td id=c style='padding:0;width:20pt;height:9pt'></td></tr></table>", "a 20 20 80 18; b 20 20 60 18; c 80 20 20 18")]
        // The margins of a block count in the narrowest width too.
        [InlineData("<div id=a style='width:min-content;line-height:0;font-size:0'><div style='margin:0 7pt'><i style='display:inline-block;width:40pt;height:9pt'></i> <i style='display:inline-block;width:40pt;height:9pt'></i></div></div>", "a 20 20 54 18")]
        public Task ContributedWidths(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Grid items (css-grid-1 sections 6.2, 6.6, 11.5 and 12.1; css-align-3 section 4.4): percentages are of the area, what is larger than its area overflows it as its alignment says, and a picture stretched to its rows takes its width from them.</summary>
        [Theory]
        // A width in percent is of the area, whatever the margins and edges of the item are.
        [InlineData("<div style='display:grid;width:200pt;grid-template-columns:40% 60%'><img id=a {60x30} style='width:50%;padding:3pt'><div id=b style='width:100%;height:9pt;margin:4pt'></div><img id=c {200x100} style='max-width:100%;border:4px solid'></div>", "a 20 20 46 26; b 104 24 120 9; c 20 46 86 46")]
        // A width in percent takes nothing from the columns that are sized to their content.
        [InlineData("<div style='display:grid;width:200pt;grid-template-columns:auto auto;justify-items:center'><img id=a {60x30} style='width:50%'><img id=b {60x30}></div>", "a 45 20 50 25; b 147.5 20 45 22.5")]
        // What is larger than its area sticks out on both sides when it is centered, and at the start when it is at the end.
        [InlineData("<div style='padding:40pt 60pt'><div style='display:grid;width:80pt;grid-template:30pt 30pt/40pt 40pt'><img id=a {120x60} style='justify-self:center;align-self:center'><i></i><i></i><img id=b {120x60} style='justify-self:end;align-self:end'></div></div>", "a 55 52.5 90 45; b 70 75 90 45")]
        // Not with a safe alignment.
        [InlineData("<div style='display:grid;width:80pt;grid-template:30pt/40pt 40pt'><img id=a {120x60} style='justify-self:safe center'></div>", "a 20 20 90 45")]
        // An item that is not stretched is as wide as its content with its padding.
        [InlineData("<div style='display:grid;width:200pt;justify-items:end'><div id=a style='padding:0 5pt'><div style='width:60pt;height:9pt'></div></div></div>", "a 150 20 70 9")]
        // A picture stretched to the height of its row widens its column.
        [InlineData("<div style='display:grid;width:260pt;grid-template-columns:auto 1fr;align-items:stretch'><img id=a {60x30}><div id=b style='width:30pt;height:33pt'></div></div><div style='display:grid;width:200pt;grid-template-columns:auto auto;grid-auto-rows:40pt;align-items:stretch'><img id=c {600x300} style='border:4px solid;box-sizing:border-box'><div id=d style='width:20pt'></div></div>", "a 20 20 66 33; b 86 20 30 33; c 20 53 74 40; d 147 53 20 40")]
        // The smallest width of an item counts with its limits.
        [InlineData("<div style='display:grid;width:160pt;grid-template-columns:auto 1fr'><div id=a style='width:140pt;height:9pt'></div><div id=b style='min-width:40pt;border:4px solid;box-sizing:border-box'></div></div>", "a 20 20 140 9; b 160 20 40 9")]
        public Task GridItems(string body, string boxes) => AssertBoxesAsync(body, boxes);

        /// <summary>Floated pictures: their border and padding, limits and margins (CSS 2.1 sections 9.5 and 10.4).</summary>
        [Theory]
        // The border and padding are around the picture.
        [InlineData("<div style='width:200pt;height:100pt'><img id=a {60x30} style='float:left;border:4px solid;padding:3pt;margin:5pt'><img id=b {60x30} style='float:right;border:4px solid;padding:3pt;width:50pt;box-sizing:border-box'></div>", "a 25 25 57 34.5; b 170 20 50 31")]
        // A limit on the height leaves the width that is stated.
        [InlineData("<div style='width:200pt;height:100pt'><img id=a {60x30} style='float:left;width:72pt;max-height:20pt'><img id=b {60x30} style='float:left;max-height:15pt'></div>", "a 20 20 72 20; b 92 20 30 15")]
        // Before the first block, whose margin goes out of the container.
        [InlineData("<div style='width:200pt'><img id=a {60x30} style='float:left'><div id=b style='margin-top:12pt;height:40pt'></div></div>", "a 20 32 45 22.5; b 20 32 200 40")]
        // Two that overlap by their negative margin.
        [InlineData("<div style='width:200pt;height:100pt'><img id=a {60x30} style='float:left;margin-right:-20pt'><img id=b {60x30} style='float:left'></div>", "a 20 20 45 22.5; b 45 20 45 22.5")]
        public Task FloatedPictures(string body, string boxes) => AssertBoxesAsync(body, boxes);

        private static async Task AssertBoxesAsync(string body, string boxes)
        {
            var html = PictureOfASize().Replace(body, "src=\"data:image/svg+xml,%3Csvg%20xmlns='http://www.w3.org/2000/svg'%20width='$1'%20height='$2'%20viewBox='0%200%20$1%20$2'%3E%3C/svg%3E\"");
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(html), pageWidth: 400, pageHeight: 400, margin: 20);
            var page = Assert.Single(container.FragmentTree!.Fragmentainers).Root;

            foreach (var expected in boxes.Split("; "))
            {
                var parts = expected.Split(' ');
                var box = LayoutHarness.FindById(root, parts[0]);
                Assert.NotNull(box);
                var rect = Find(page, box).Rect;
                var actual = new[] { rect.X, rect.Y, rect.Width, rect.Height };

                Assert.True(parts.Skip(1).Select(part => double.Parse(part, CultureInfo.InvariantCulture)).Zip(actual).All(pair => System.Math.Abs(pair.First - pair.Second) < 0.3),
                    $"{expected}, but it is {string.Join(' ', actual.Select(value => value.ToString("0.#", CultureInfo.InvariantCulture)))}");
            }
        }

        private static BoxFragment Find(BoxFragment fragment, PeachBrackets.Html.Dom.CssBox box) => All(fragment).First(candidate => ReferenceEquals(candidate.Box, box));

        private static System.Collections.Generic.IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);

        [GeneratedRegex(@"\{(\d+)x(\d+)\}")]
        private static partial Regex PictureOfASize();
    }
}
