using PeachBrackets.Html.Dom;

namespace PeachPDF.Tests.Html.Core.Dom
{
    /// <summary>
    /// The predefined counter styles of CSS Counter Styles Level 3 sections 6 and 7 at the ends of their ranges and at the places where a digit or a letter changes. The expected texts are
    /// what Chromium writes for <c>counter()</c> with the same number, where that follows the specification. A roman number above 3999 used to be <c>M(V)</c> and from 10000 on, or below
    /// zero, stopped the print; Georgian had the letter of 80 for 20 and nothing above 999; hiragana had small letters.
    /// </summary>
    public class PredefinedCounterStyleTests
    {
        public static readonly TheoryData<string, int, string> Numbers = new()
        {
            { "decimal-leading-zero", 7, "07" },
            { "decimal-leading-zero", -5, "-5" },
            { "decimal-leading-zero", -15, "-15" },
            { "lower-roman", 3999, "mmmcmxcix" },
            { "lower-roman", 4000, "4000" },
            { "lower-roman", 10000, "10000" },
            { "lower-roman", -1, "-1" },
            { "upper-roman", 1984, "MCMLXXXIV" },
            { "upper-roman", 5000, "5000" },
            { "lower-greek", 17, "ρ" },
            { "lower-greek", 18, "σ" },
            { "lower-greek", 24, "ω" },
            { "lower-greek", 25, "αα" },
            { "lower-greek", 600, "ωω" },
            { "lower-greek", 2304, "γψω" },
            { "lower-alpha", 26, "z" },
            { "lower-alpha", 27, "aa" },
            { "lower-alpha", 702, "zz" },
            { "lower-alpha", 703, "aaa" },
            { "upper-latin", 12345, "RFU" },
            { "armenian", 1984, "ՌՋՁԴ" },
            { "armenian", 9999, "ՔՋՂԹ" },
            { "georgian", 20, "კ" },
            { "georgian", 80, "პ" },
            { "georgian", 1000, "ჩ" },
            { "georgian", 9999, "ჰშჟთ" },
            { "georgian", 10000, "ჵ" },
            { "georgian", 19999, "ჵჰშჟთ" },
            { "georgian", 20000, "20000" },
            { "hebrew", 15, "טו" },
            { "hebrew", 1015, "א׳טו" },
            { "hebrew", 9999, "ט׳תתקצט" },
            { "hebrew", 10000, "י׳" },
            { "hebrew", 10999, "י׳תתקצט" },
            { "hiragana", 2, "い" },
            { "hiragana", 3, "う" },
            { "hiragana", 5, "お" },
            { "hiragana", 36, "や" },
            { "hiragana", 44, "わ" },
            { "hiragana", 48, "ん" },
            { "hiragana", 49, "ああ" },
            { "hiragana", 2304, "をん" },
            { "katakana", 49, "アア" },
            { "katakana", 1015, "ナキ" },
            { "katakana", 2353, "アアア" },
            { "hiragana-iroha", 47, "す" },
            { "hiragana-iroha", 48, "いい" },
            { "hiragana-iroha", 1001, "なか" },
            { "katakana-iroha", 2305, "イロロ" },
            { "cjk-decimal", 15, "一五" },
            { "cjk-decimal", -1, "-1" },
            { "cjk-earthly-branch", 12, "亥" },
            { "cjk-earthly-branch", 13, "一三" },
            { "cjk-earthly-branch", 0, "〇" },
            { "cjk-heavenly-stem", 10, "癸" },
            { "cjk-heavenly-stem", 11, "一一" },
            { "japanese-informal", 9999, "九千九百九十九" },
            { "japanese-informal", 10000, "一〇〇〇〇" },
            { "japanese-informal", -10000, "-10000" },
            { "korean-hangul-formal", 10001, "일만 일" },
            { "korean-hangul-formal", 123456789, "일억 이천삼백사십오만 육천칠백팔십구" },
            { "korean-hanja-informal", 12345, "萬 二千三百四十五" },
            { "disc", 3, "•" },
            { "circle", 1, "◦" },
        };

        [Theory]
        [MemberData(nameof(Numbers))]
        public void ANumberIsWrittenInItsStyle(string style, int number, string expected) =>
            Assert.Equal(expected, CssCounterEngine.FormatCounterValue(number, style));

        // Chromium goes on past the ranges the specification states for these (Armenian to 9999, Hebrew to 10999); outside its range a style is written as decimal (section 2.5).
        [Theory]
        [InlineData("armenian", 10000)]
        [InlineData("lower-armenian", 10001)]
        [InlineData("hebrew", 11000)]
        [InlineData("hebrew", 0)]
        [InlineData("hebrew", -1)]
        [InlineData("georgian", -20)]
        public void ANumberOutsideTheRangeIsDecimal(string style, int number) =>
            Assert.Equal(number.ToString(System.Globalization.CultureInfo.InvariantCulture), CssCounterEngine.FormatCounterValue(number, style));

        // The specification's symbol, a small square; Chromium writes a large one.
        [Fact]
        public void ASquareIsTheSmallOne() => Assert.Equal("▪", CssCounterEngine.FormatCounterValue(4, "square"));
    }
}
