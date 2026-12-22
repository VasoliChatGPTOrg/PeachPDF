using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.TestSupport
{
    /// <summary>
    /// Positioning tables (<c>GPOS</c>) for tests, with one script and the features a test gives, the few kinds of subtable the tests need, and a <c>GDEF</c> table that says
    /// which glyphs are marks. <see cref="Places"/> tells where the glyphs of a text are drawn with them.
    /// </summary>
    internal static class SyntheticGpos
    {
        public const int IgnoreMarks = 0x0008, UseMarkFilteringSet = 0x0010;

        private const int XPlacement = 0x0001, XAdvance = 0x0004;

        /// <summary>A lookup with one subtable. When its flag asks for a set of marks, it is the only one that <see cref="Marks"/> has.</summary>
        public sealed record Lookup(int Type, int Flag, byte[] Subtable);

        /// <summary>A whole table. Each feature has the lookup beside it, or none, and the lookups apply in the order given.</summary>
        public static byte[] Table(string script, params (string Tag, Lookup? Lookup)[] features)
        {
            var bytes = new SfntByteBuilder();
            bytes.U32(0x00010000);
            int scripts = bytes.PlaceholderU16(), featureList = bytes.PlaceholderU16(), lookupList = bytes.PlaceholderU16();

            bytes.PatchU16(scripts, bytes.Position);
            bytes.U16(1);
            bytes.Tag(script);
            bytes.U16(8);
            bytes.U16(4);      // the default language system, and no others
            bytes.U16(0);
            bytes.U16(0);
            bytes.U16(0xFFFF); // no required feature
            bytes.U16(features.Length);
            for (int i = 0; i < features.Length; i++)
                bytes.U16(i);

            int start = bytes.Position;
            bytes.PatchU16(featureList, start);
            bytes.U16(features.Length);
            var places = new List<int>();
            foreach (var (tag, _) in features)
            {
                bytes.Tag(tag);
                places.Add(bytes.PlaceholderU16());
            }

            int lookup = 0;
            for (int i = 0; i < features.Length; i++)
            {
                bytes.PatchU16(places[i], bytes.Position - start);
                bytes.U16(0);
                bytes.U16(features[i].Lookup is null ? 0 : 1);
                if (features[i].Lookup is not null)
                    bytes.U16(lookup++);
            }

            start = bytes.Position;
            bytes.PatchU16(lookupList, start);
            var lookups = features.Select(feature => feature.Lookup).OfType<Lookup>().ToArray();
            bytes.U16(lookups.Length);
            places = [.. lookups.Select(_ => bytes.PlaceholderU16())];
            for (int i = 0; i < lookups.Length; i++)
            {
                bytes.PatchU16(places[i], bytes.Position - start);
                bytes.U16(lookups[i].Type);
                bytes.U16(lookups[i].Flag);
                bytes.U16(1);
                bytes.U16(10);
                bytes.U16(0); // the set of marks, which is a part of the lookup only when its flag says so
                foreach (byte value in lookups[i].Subtable)
                    bytes.Byte(value);
            }

            return bytes.ToArray();
        }

        /// <summary>One pair of glyphs, with a change of the first one's advance and, unless it is null, of the second one's.</summary>
        public static Lookup Pair(int left, int right, int first, int? second = null, int flag = 0)
        {
            var bytes = new SfntByteBuilder();
            bytes.U16(1);
            bytes.U16(12);
            bytes.U16(XAdvance);
            bytes.U16(second is null ? 0 : XAdvance);
            bytes.U16(1);
            bytes.U16(18);
            Coverage(bytes, left);
            bytes.U16(1);
            bytes.U16(right);
            bytes.S16(first);
            if (second is { } value)
                bytes.S16(value);
            return new Lookup(2, flag, bytes.ToArray());
        }

        /// <summary>A change of where one glyph is drawn and of its advance.</summary>
        public static Lookup Single(int glyph, int placement, int advance)
        {
            var bytes = new SfntByteBuilder();
            bytes.U16(1);
            bytes.U16(10);
            bytes.U16(XPlacement | XAdvance);
            bytes.S16(placement);
            bytes.S16(advance);
            Coverage(bytes, glyph);
            return new Lookup(1, 0, bytes.ToArray());
        }

        /// <summary>Marks with the point of each that comes to stand on the point of the glyph under them, which is a letter, or a mark when <paramref name="overMark"/> is set.</summary>
        public static Lookup Anchors((int Glyph, int X, int Y) under, bool overMark, params (int Glyph, int X, int Y)[] marks)
        {
            marks = [.. marks.OrderBy(mark => mark.Glyph)];
            var bytes = new SfntByteBuilder();
            bytes.U16(1);
            int markCoverage = bytes.PlaceholderU16(), underCoverage = bytes.PlaceholderU16();
            bytes.U16(1); // all marks are of one class
            int markArray = bytes.PlaceholderU16(), underArray = bytes.PlaceholderU16();

            bytes.PatchU16(markCoverage, bytes.Position);
            Coverage(bytes, [.. marks.Select(mark => mark.Glyph)]);
            bytes.PatchU16(underCoverage, bytes.Position);
            Coverage(bytes, under.Glyph);

            bytes.PatchU16(markArray, bytes.Position);
            bytes.U16(marks.Length);
            for (int i = 0; i < marks.Length; i++)
            {
                bytes.U16(0);
                bytes.U16(2 + 4 * marks.Length + 6 * i);
            }

            foreach (var (_, x, y) in marks)
                Anchor(bytes, x, y);

            bytes.PatchU16(underArray, bytes.Position);
            bytes.U16(1);
            bytes.U16(4);
            Anchor(bytes, under.X, under.Y);
            return new Lookup(overMark ? 6 : 4, 0, bytes.ToArray());
        }

        /// <summary>Two glyphs that are drawn as one, for a substitution table (<c>GSUB</c>): its scripts, features and lookups stand in it as they do in a positioning table.</summary>
        public static Lookup Ligature(int first, int second, int ligature, int flag = 0)
        {
            var bytes = new SfntByteBuilder();
            bytes.U16(1);
            bytes.U16(18);
            bytes.U16(1);
            bytes.U16(8);

            bytes.U16(1); // the one ligature that begins with the first glyph
            bytes.U16(4);
            bytes.U16(ligature);
            bytes.U16(2);
            bytes.U16(second);
            Coverage(bytes, first);
            return new Lookup(4, flag, bytes.ToArray());
        }

        /// <summary>A <c>GDEF</c> table that has the class of a mark for the glyphs given and none for any other, and one set of marks.</summary>
        public static byte[] Marks(int[] marks, int markOfTheSet)
        {
            var bytes = new SfntByteBuilder();
            bytes.U32(0x00010002);
            bytes.U16(14);
            for (int i = 0; i < 3; i++)
                bytes.U16(0);
            int sets = bytes.PlaceholderU16();

            bytes.U16(2);
            bytes.U16(marks.Length);
            foreach (int mark in marks.Order())
            {
                bytes.U16(mark);
                bytes.U16(mark);
                bytes.U16(3);
            }

            bytes.PatchU16(sets, bytes.Position);
            bytes.U16(1);
            bytes.U16(1);
            bytes.U32(8);
            Coverage(bytes, markOfTheSet);
            return bytes.ToArray();
        }

        /// <summary>Where the glyphs of a text are drawn, in the order of the run.</summary>
        public static (double X, double Y)[] Places(Typeface face, string text, ShapeSettings? settings = null)
        {
            double pen = 0;
            var places = new List<(double, double)>();
            foreach (var glyph in face.ShapeGlyphs(text, settings ?? ShapeSettings.Default))
            {
                places.Add((pen + glyph.XOffset, glyph.YOffset));
                pen += face.AdvanceOf(glyph.GlyphIndex) + glyph.XAdvanceDelta;
            }

            return [.. places];
        }

        private static void Coverage(SfntByteBuilder bytes, params int[] glyphs)
        {
            bytes.U16(1);
            bytes.U16(glyphs.Length);
            foreach (int glyph in glyphs)
                bytes.U16(glyph);
        }

        private static void Anchor(SfntByteBuilder bytes, int x, int y)
        {
            bytes.U16(1);
            bytes.S16(x);
            bytes.S16(y);
        }
    }
}
