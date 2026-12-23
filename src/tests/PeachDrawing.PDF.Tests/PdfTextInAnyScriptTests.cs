using System.Text;
using System.Text.RegularExpressions;
using PeachDrawing.Core;
using PeachDrawing.PDF.Tests.Import;

namespace PeachDrawing.PDF.Tests
{
    /// <summary>
    /// What a document says in a script of its own reaches the file whole: the names of its places and the links that lead to them, the addresses it
    /// links to, its producer and language, and the names of the files it carries. All of these were one-byte strings, which refuse a letter above
    /// U+00FF, so one such letter stopped the whole document, or lost the letter.
    /// </summary>
    public class PdfTextInAnyScriptTests
    {
        private const string Password = "lozinka";

        private static byte[] Build(Action<PdfComposer> compose, Action<PdfComposerOptions>? configure = null)
        {
            var options = new PdfComposerOptions { CompressContentStreams = false };
            configure?.Invoke(options);
            using var composer = new PdfComposer(new PdfRenderContext(), options);
            composer.AddPage(200, 300);
            composer.AddPage(200, 300);
            composer.AddPage(200, 300);
            compose(composer);
            using var ms = new MemoryStream();
            composer.Save(ms);
            return ms.ToArray();
        }

        private static byte[] Encrypted(Action<PdfComposer> compose) => Build(compose, o => o.Encryption = new PdfEncryptionOptions { UserPassword = Password });

        /// <summary>Names a place, and links to it from the first page.</summary>
        private static void LinkTo(PdfComposer composer, string name, int page, double top)
        {
            composer.Pages[0].AddDestinationLink(new Rect(5, 5, 20, 15), name);
            composer.AddNamedDestination(name, page, top);
        }

        private static string Written(byte[] pdf) => Encoding.Latin1.GetString(pdf);

        /// <summary>The keys of the <c>/Dests</c> tree as they stand in the file.</summary>
        private static List<string> Keys(byte[] pdf)
        {
            var names = Regex.Match(Written(pdf), @"/Names\s*\[(.*?)\]\s*>>", RegexOptions.Singleline).Groups[1].Value;
            return [.. Regex.Matches(names, @"(\([^)]*\)|<[0-9A-F\s]*>)\s*\[").Select(match => match.Groups[1].Value)];
        }

        /// <summary>The names the links of the file lead to as they stand in it.</summary>
        private static List<string> LinkNames(byte[] pdf) => [.. Regex.Matches(Written(pdf), @"/D\s*(\([^)]*\)|<[0-9A-F\s]*>)").Select(match => match.Groups[1].Value)];

        [Theory]
        [InlineData("глава", false)]
        [InlineData("č", false)]
        [InlineData("第1章", false)]
        [InlineData("a é", false)]
        [InlineData("🙂", false)]
        [InlineData("(a)", false)]
        [InlineData("глава", true)]
        public void LinkToAPlaceNamedInAnyScript_LeadsThere(string name, bool encrypted)
        {
            Action<PdfComposer> compose = c =>
            {
                LinkTo(c, "uvod", 1, 30);
                LinkTo(c, name, 2, 40);
            };

            var source = encrypted ? PdfPageSource.Open(Encrypted(compose), Password) : PdfPageSource.Open(Build(compose));

            Assert.Equal([(1, 30), (2, 40)], source.GetLinks(0).Select(link => (link.Destination!.PageIndex, (int)Math.Round(link.Destination.TopPoints))));
            Assert.Equal(2, source.GetNamedDestinations()[name].PageIndex);
            Assert.Equal(1, source.GetNamedDestinations()["uvod"].PageIndex);
        }

        // A name tree is searched: by the bytes of its keys (ISO 32000-1 7.9.6), or, as PDFium does, by the text they stand for. "a-глава" comes before
        // "z1" as text; as bytes it would come after it if only one of the two were UTF-16, and then one kind of reader or the other misses a place.
        [Fact]
        public void KeysOfTheNameTree_HaveOneFormAndOneOrder()
        {
            string[] names = ["z1", "a-глава", "{x", "zč", "Б", "é"];

            var pdf = Build(c => Array.ForEach(names, name => LinkTo(c, name, 1, 0)));

            string[] ordered = [.. names.Order(StringComparer.Ordinal)];
            Assert.Equal(ordered.Select(name => "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(name)) + ">"), Keys(pdf));
            Assert.Equal(ordered, PdfPageSource.Open(pdf).GetNamedDestinations().Keys);
            Assert.Equal(Keys(pdf).Order(), LinkNames(pdf).Order());
        }

        [Fact]
        public void KeysInAscii_StayOneByteACharacter()
        {
            var pdf = Build(c =>
            {
                LinkTo(c, "uvod", 1, 0);
                LinkTo(c, "glava-2", 2, 0);
            });

            Assert.Equal(["(glava-2)", "(uvod)"], Keys(pdf));
            Assert.Equal(["(uvod)", "(glava-2)"], LinkNames(pdf));
        }

        [Theory]
        [InlineData(PdfCopyMode.ObjectCopy)]
        [InlineData(PdfCopyMode.Redraw)]
        public void PagesTakenOutOfAFile_KeepLinksToPlacesNamedInAnyScript(PdfCopyMode mode)
        {
            var pdf = Build(c =>
            {
                LinkTo(c, "uvod", 1, 30);
                LinkTo(c, "глава", 2, 40);
            });

            var part = PdfPageSource.Open(PdfOperation.LoadBytes(pdf).WithCopyMode(mode).TakePages("1,3").ToArray());

            var to = Assert.Single(part.GetLinks(0)).Destination!;
            Assert.Equal((1, 40), (to.PageIndex, (int)Math.Round(to.TopPoints)));
            Assert.Equal(1, part.GetNamedDestinations()["глава"].PageIndex);
        }

        // The links of the first file are copied while every name is still ASCII; the second file then changes the form of all of them.
        [Fact]
        public void FilesJoinedAsTheyAre_ShareOneFormOfTheirNames()
        {
            var first = Build(c => LinkTo(c, "uvod", 1, 30));
            var second = Build(c => LinkTo(c, "глава", 2, 40));

            var joined = PdfOperation.LoadBytes(first).MergeBytes(second).WithCopyMode(PdfCopyMode.ObjectCopy).ToArray();

            Assert.All(LinkNames(joined), name => Assert.StartsWith("<FEFF", name));
            Assert.Equal(Keys(joined).Order(), LinkNames(joined).Order());
            var source = PdfPageSource.Open(joined);
            Assert.Equal(1, Assert.Single(source.GetLinks(0)).Destination!.PageIndex);
            Assert.Equal(5, Assert.Single(source.GetLinks(3)).Destination!.PageIndex);
        }

        // The name of a link can be a PDF name, which stands for a place of the old /Dests dictionary. The part has a name tree, which only a string leads into.
        [Fact]
        public void LinkByAPdfName_LeadsIntoTheNameTreeOfThePart()
        {
            var pdf = TestPdf.BuildPages(2, "/Dests << /uvod [4 0 R /FitH 60] >>", "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] /Dest /uvod >>");
            var withLink = Encoding.Latin1.GetBytes(new Regex("/MediaBox").Replace(Written(pdf), "/Annots [5 0 R] /MediaBox", 1));

            var part = PdfOperation.LoadBytes(withLink).WithCopyMode(PdfCopyMode.ObjectCopy).TakePages("1-2").ToArray();

            Assert.Matches(@"/Dest\s*\(uvod\)", Written(part));
            Assert.Equal(1, Assert.Single(PdfPageSource.Open(part).GetLinks(0)).Destination!.PageIndex);
        }

        // The right-hand side is what Chromium 158 writes for the same link, except where a comment says otherwise.
        [Theory]
        [InlineData("https://sr.wikipedia.org/wiki/Имануел_Кант?č=1#део", "https://sr.wikipedia.org/wiki/%D0%98%D0%BC%D0%B0%D0%BD%D1%83%D0%B5%D0%BB_%D0%9A%D0%B0%D0%BD%D1%82?%C4%8D=1#%D0%B4%D0%B5%D0%BE")]
        [InlineData("https://sr.wikipedia.org/wiki/%D0%98%D0%BC", "https://sr.wikipedia.org/wiki/%D0%98%D0%BC")]
        [InlineData("mailto:кант@example.com", "mailto:%D0%BA%D0%B0%D0%BD%D1%82@example.com")]
        [InlineData("mailto:kant@example.com?subject=Критика ума", "mailto:kant@example.com?subject=%D0%9A%D1%80%D0%B8%D1%82%D0%B8%D0%BA%D0%B0%20%D1%83%D0%BC%D0%B0")]
        [InlineData("https://пример.срб/a b", "https://xn--e1afmkfd.xn--90a3ac/a%20b")]
        [InlineData("https://user:č@пример.срб:8080/ф?x=1", "https://user:%C4%8D@xn--e1afmkfd.xn--90a3ac:8080/%D1%84?x=1")]
        [InlineData("http://bücher.example", "http://xn--bcher-kva.example")] // Chromium adds the slash of the empty path.
        [InlineData("https://example.com/a(b)c\\d", "https://example.com/a(b)c/d")]
        [InlineData("https://example.com/🙂?q=🙂#🙂", "https://example.com/%F0%9F%99%82?q=%F0%9F%99%82#%F0%9F%99%82")]
        [InlineData("https://example.com/\"q\"<x>`{y}|^", "https://example.com/%22q%22%3Cx%3E%60%7By%7D%7C%5E")]
        [InlineData(" https://example.com/a\n  b ", "https://example.com/a%20%20b")]
        [InlineData("https://example.com/a%zz[1]", "https://example.com/a%zz[1]")]
        [InlineData("urn:isbn:978-86-č", "urn:isbn:978-86-%C4%8D")]
        [InlineData("HTTP://Example.COM/A/../B", "HTTP://Example.COM/A/../B")] // A URI already: it is not normalized, which Chromium does.
        [InlineData("https://-č-.example/", "https://-%C4%8D-.example/")] // Not a name IDNA allows (a hyphen at its end); Chromium writes xn-----ema.
        [InlineData("poglavlje č.html", "poglavlje%20%C4%8D.html")] // Chromium resolves it against the page; there is nothing to resolve it against here.
        public void Address_IsWrittenAsTheUriItStandsFor(string address, string uri)
        {
            Action<PdfComposer> compose = c =>
            {
                c.Pages[0].AddLink(new Rect(10, 20, 50, 15), address);
                c.AddBookmarks([new PdfBookmark(1, "Sajt", true) { Uri = address }]);
            };

            foreach (var source in new[] { PdfPageSource.Open(Build(compose)), PdfPageSource.Open(Encrypted(compose), Password) })
            {
                Assert.Equal(uri, Assert.Single(source.GetLinks(0)).Uri);
                Assert.Equal(uri, Assert.Single(source.GetOutline()).Uri);
            }
        }

        [Theory]
        [InlineData("(https://example.com/\u00D0\u00B0)", "https://example.com/а", "https://example.com/%D0%B0")] // the bytes of UTF-8
        [InlineData("<FEFF00680074007400700073003A002F002F0061002F0430>", "https://a/а", "https://a/%D0%B0")] // a text string
        [InlineData("(https://example.com/\u00E9)", "https://example.com/é", "https://example.com/%C3%A9")] // neither: one byte a character
        public void AddressHeldInAnotherForm_IsReadAsItIsMeant(string held, string address, string uri)
        {
            var pdf = TestPdf.Build("0 0 1 1 re f", pageExtras: "/Annots [5 0 R]", extraObjects: $"<< /Type /Annot /Subtype /Link /Rect [10 20 30 40] /A << /S /URI /URI {held} >> >>");

            Assert.Equal(address, Assert.Single(PdfPageSource.Open(pdf).GetLinks(0)).Uri);
            var redrawn = PdfOperation.LoadBytes(pdf).TakePages("1").ToArray();
            Assert.Equal(uri, Assert.Single(PdfPageSource.Open(redrawn).GetLinks(0)).Uri);
        }

        [Theory]
        [InlineData("Slovoslagač", "српски")]
        [InlineData("Slovoslagac", "sr-Cyrl")]
        public void ProducerAndLanguage_HoldAnyText(string producer, string language)
        {
            var pdf = Build(_ => { }, o => (o.Producer, o.Language) = (producer, language));

            var information = PdfPageSource.Open(pdf).GetMetadata();
            Assert.Equal((producer, language), (information.Producer, information.Language));
            Assert.Equal(producer.All(char.IsAscii), Written(pdf).Contains($"({producer})", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AttachedFiles_KeepTheirNamesInAnyScript(bool encrypted)
        {
            string[] names = ["z.csv", "табела.csv", "a-文件.csv", "café.csv"];

            var pdf = Build(_ => { }, o =>
            {
                foreach (var name in names)
                    o.EmbeddedFiles.Add(new PdfEmbeddedFile { FileName = name, Data = Encoding.UTF8.GetBytes(name), MimeType = "text/csv" });
                if (encrypted)
                    o.Encryption = new PdfEncryptionOptions { UserPassword = Password };
            });

            var files = (encrypted ? PdfPageSource.Open(pdf, Password) : PdfPageSource.Open(pdf)).GetAttachments();
            Assert.Equal(names.Order(StringComparer.Ordinal), files.Select(file => file.FileName));
            Assert.All(files, file => Assert.Equal(file.FileName, Encoding.UTF8.GetString(file.Data)));
        }
    }
}
