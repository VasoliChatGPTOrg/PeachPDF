using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.TestSupport
{
    /// <summary>Old kerning tables (<c>kern</c>) for tests: the bodies of the two kinds of subtable, and a table of OpenType's or of Apple's form around them.</summary>
    internal static class SyntheticKernTable
    {
        /// <summary>What a subtable for horizontal text states about itself in each form.</summary>
        public const byte Horizontal = 0x01, AppleHorizontal = 0;

        /// <summary>A subtable: its format, its coverage bits, and its body after the header. The length it states is its real one unless another is given.</summary>
        public readonly record struct Subtable(int Format, byte Coverage, byte[] Body, int? StatedLength = null);

        /// <summary>A whole table with one list of pairs, in OpenType's form.</summary>
        public static byte[] OfPairs(params (int Left, int Right, int Value)[] pairs) => Table(apple: false, new Subtable(0, Horizontal, Pairs(pairs)));

        public static byte[] Table(bool apple, params Subtable[] subtables)
        {
            var bytes = new SfntByteBuilder();
            if (apple)
            {
                bytes.U32(0x00010000);
                bytes.U32((uint)subtables.Length);
            }
            else
            {
                bytes.U16(0);
                bytes.U16(subtables.Length);
            }

            foreach (var (format, coverage, body, statedLength) in subtables)
            {
                int length = statedLength ?? HeaderLength(apple) + body.Length;
                if (apple)
                {
                    bytes.U32((uint)length);
                    bytes.Byte(coverage);
                    bytes.Byte((byte)format);
                    bytes.U16(0); // the index of a variation tuple
                }
                else
                {
                    bytes.U16(0); // the subtable's version
                    bytes.U16(length);
                    bytes.Byte((byte)format);
                    bytes.Byte(coverage);
                }

                foreach (byte b in body)
                    bytes.Byte(b);
            }

            return bytes.ToArray();
        }

        /// <summary>The body of format 0. The pairs have to be in the order of the left glyph and then the right one, as the format asks.</summary>
        public static byte[] Pairs(params (int Left, int Right, int Value)[] pairs)
        {
            var body = new SfntByteBuilder();
            body.U16(pairs.Length);
            for (int i = 0; i < 3; i++)
                body.U16(0); // numbers for a binary search, which many fonts have wrong
            foreach (var (left, right, value) in pairs)
            {
                body.U16(left);
                body.U16(right);
                body.S16(value);
            }

            return body.ToArray();
        }

        /// <summary>
        /// The body of format 2: <paramref name="values"/> has a row for each class of left glyphs and a column for each class of right ones, and each side lists
        /// the classes of its glyphs from <c>First</c> on.
        /// </summary>
        public static byte[] Classes(bool apple, (int First, int[] Classes) left, (int First, int[] Classes) right, int[,] values)
        {
            const int numbers = 8;
            int columns = values.GetLength(1);
            int leftAt = HeaderLength(apple) + numbers;
            int rightAt = leftAt + 4 + 2 * left.Classes.Length;
            int valuesAt = rightAt + 4 + 2 * right.Classes.Length;

            var body = new SfntByteBuilder();
            body.U16(2 * columns);
            body.U16(leftAt);
            body.U16(rightAt);
            body.U16(valuesAt);
            WriteClasses(left, row => valuesAt + row * 2 * columns);
            WriteClasses(right, column => 2 * column);
            foreach (int value in values)
                body.S16(value);
            return body.ToArray();

            void WriteClasses((int First, int[] Classes) side, Func<int, int> distance)
            {
                body.U16(side.First);
                body.U16(side.Classes.Length);
                foreach (int glyphClass in side.Classes)
                    body.U16(distance(glyphClass));
            }
        }

        /// <summary>How many bytes of a subtable come before its body.</summary>
        private static int HeaderLength(bool apple) => apple ? 8 : 6;
    }
}
