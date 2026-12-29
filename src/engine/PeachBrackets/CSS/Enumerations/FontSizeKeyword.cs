namespace PeachBrackets.Css
{
    /// <summary>The keyword side of <c>font-size</c>'s <c>&lt;absolute-size&gt; | &lt;relative-size&gt; |
    /// &lt;length-percentage&gt;</c> grammar, for its <see cref="CssKeywordOrValue{TEnum,TValue}"/>.
    /// <c>Smaller</c>/<c>Larger</c> are relative to the parent's own resolved size (CSS Fonts 4
    /// <c>&lt;relative-size&gt;</c>); the other eight are sizes around the CSS initial
    /// (<c>&lt;absolute-size&gt;</c>).</summary>
    internal enum FontSizeKeyword
    {
        XxSmall,
        XSmall,
        Small,
        Medium,
        Large,
        XLarge,
        XxLarge,
        XxxLarge,
        Smaller,
        Larger
    }
}
