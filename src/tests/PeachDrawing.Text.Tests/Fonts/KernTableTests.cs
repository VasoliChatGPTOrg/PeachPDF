using PeachDrawing.Text.Internal.Fonts.OpenType;
using PeachDrawing.Text.Tests.TestSupport;
using static PeachDrawing.Text.Tests.TestSupport.SyntheticKernTable;

namespace PeachDrawing.Text.Tests.Fonts
{
    /// <summary>
    /// The reader of the old kerning table (<c>kern</c>), in the two forms fonts have it in: OpenType's (version 0) and Apple's (version 1.0). What it adds up and what
    /// it leaves out is what HarfBuzz does, whose results browsers show.
    /// </summary>
    public class KernTableTests
    {
        private static KernTable? Read(byte[] table) => KernTable.TryRead(table, 0, table.Length);

        private static byte HorizontalIn(bool apple) => apple ? AppleHorizontal : Horizontal;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AListedPair_HasItsValue_AndAnyOtherHasNone(bool apple)
        {
            var kerning = Read(Table(apple, new Subtable(0, HorizontalIn(apple), Pairs((3, 4, -50), (3, 9, 20), (700, 2, -7), (700, 65535, 1)))));

            Assert.NotNull(kerning);
            Assert.Equal([-50, 20, -7, 1], new[] { (3, 4), (3, 9), (700, 2), (700, 65535) }.Select(pair => kerning.GetKerning(pair.Item1, pair.Item2)));
            Assert.All(new[] { (4, 3), (3, 5), (0, 0), (2, 700), (700, 3), (701, 2) }, pair => Assert.Equal(0, kerning.GetKerning(pair.Item1, pair.Item2)));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void APairOfClasses_HasTheValueOfItsRowAndColumn(bool apple)
        {
            // Glyphs 10 to 12 on the left are of the classes 0, 1 and 2, and glyphs 20 and 21 on the right of the classes 1 and 0.
            var body = Classes(apple, (10, [0, 1, 2]), (20, [1, 0]), new[,] { { 0, -1 }, { -2, -3 }, { 4, 0 } });
            var kerning = Read(Table(apple, new Subtable(2, HorizontalIn(apple), body)));

            Assert.NotNull(kerning);
            Assert.Equal([-1, 0, -3, -2, 0, 4], from left in Enumerable.Range(10, 3) from right in Enumerable.Range(20, 2) select kerning.GetKerning(left, right));

            // A glyph outside the range a side lists has no class, so no pair with it is kerned.
            Assert.All(new[] { (9, 20), (13, 20), (11, 19), (11, 22), (0, 0), (65535, 65535) }, pair => Assert.Equal(0, kerning.GetKerning(pair.Item1, pair.Item2)));
        }

        [Fact]
        public void TheSubtablesForHorizontalText_AddUp()
        {
            const byte minimum = 0x02, replaces = 0x08;
            var kerning = Read(Table(false,
                new Subtable(0, Horizontal, Pairs((10, 20, -50))),
                new Subtable(2, Horizontal, Classes(false, (10, [0]), (20, [0]), new[,] { { -7 } })),
                new Subtable(0, Horizontal | minimum, Pairs((10, 20, 3))),
                new Subtable(0, Horizontal | replaces, Pairs((10, 20, 100)))));

            Assert.Equal(-50 - 7 + 3 + 100, kerning!.GetKerning(10, 20));
        }

        [Theory]
        [InlineData(false, 0, 0x00)] // vertical text
        [InlineData(false, 0, 0x05)] // moves glyphs across the line
        [InlineData(false, 1, 0x01)] // a state machine, which OpenType does not have
        [InlineData(false, 3, 0x01)]
        [InlineData(true, 0, 0x80)]  // vertical text
        [InlineData(true, 0, 0x40)]  // moves glyphs across the line
        [InlineData(true, 0, 0x20)]  // values for a variation of the font
        [InlineData(true, 1, 0x00)]  // a state machine
        [InlineData(true, 3, 0x00)]  // the compact table of classes
        public void ASubtableOfAnotherKind_IsLeftOut(bool apple, int format, byte coverage)
        {
            var other = new Subtable(format, coverage, Pairs((3, 4, -50)));
            Assert.Null(Read(Table(apple, other)));

            // What stands after it is still found.
            var kerning = Read(Table(apple, other, new Subtable(0, HorizontalIn(apple), Pairs((3, 4, -8)))));
            Assert.Equal(-8, kerning!.GetKerning(3, 4));
        }

        [Fact]
        public void TheLastSubtable_IsReadWhole_WhateverLengthItStates()
        {
            // 12,000 pairs take 72,014 bytes, which the 16-bit length of OpenType's form cannot state.
            var pairs = Enumerable.Range(1, 12000).Select(glyph => (glyph, 7, -glyph % 100)).ToArray();
            var kerning = Read(Table(false, new Subtable(0, Horizontal, Pairs(pairs), StatedLength: 72014 & 0xFFFF)));

            Assert.Equal([-1, -99, 0, -1], new[] { 1, 99, 12000, 11901 }.Select(glyph => kerning!.GetKerning(glyph, 7)));
        }

        [Fact]
        public void ATableInsideAFile_IsReadThere()
        {
            var table = OfPairs((3, 4, -50));
            byte[] file = [.. new byte[100], .. table, 1, 2, 3];

            Assert.Equal(-50, KernTable.TryRead(file, 100, table.Length)!.GetKerning(3, 4));
            Assert.Null(KernTable.TryRead(file, 100, table.Length - 1));
        }

        [Fact]
        public void ADamagedTable_IsNone()
        {
            var good = OfPairs((3, 4, -50), (3, 5, 1));
            for (int length = 0; length < good.Length; length++)
                Assert.Null(Read(good[..length]));

            Assert.Null(Read(Table(false)));                                                                 // no subtable
            Assert.Null(Read([0, 2, .. good[2..]]));                                                         // a version there is not
            Assert.Null(Read(Table(false, new Subtable(0, Horizontal, Pairs((3, 4, -50)), 0),                // a length that leads nowhere
                new Subtable(0, Horizontal, Pairs((3, 4, -50))))));

            var classes = Classes(false, (10, [0]), (20, [0]), new[,] { { -7 } });
            for (int number = 1; number < 4; number++)                                                       // the offsets of both class tables and of the values
            {
                byte[] outside = [.. classes];
                outside[2 * number] = 0xFF;
                Assert.Null(Read(Table(false, new Subtable(2, Horizontal, outside))));
            }
        }

        [Fact]
        public void AClassThatLeadsOutOfTheValues_KernsNothing()
        {
            var classes = Classes(false, (10, [0, 0]), (20, [0, 0]), new[,] { { -7 } });
            const int leftClasses = 8 + 4, rightClasses = leftClasses + 4 + 4;
            classes[leftClasses + 1] = 0;            // the row of glyph 10 is before the values
            classes[rightClasses + 2] = 0x7F;        // the column of glyph 21 is after the end

            var kerning = Read(Table(false, new Subtable(2, Horizontal, classes)));
            Assert.Equal([0, 0, -7, 0], from left in new[] { 10, 11 } from right in new[] { 20, 21 } select kerning!.GetKerning(left, right));
        }
    }
}
