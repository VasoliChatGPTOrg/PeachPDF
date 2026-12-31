#nullable disable

using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Css
{
    /// <summary>
    /// The <c>content</c> grammar's <c>&lt;content-list&gt; [ / &lt;alternative text&gt; ]?</c> (css-content-3 section 2): a list, and after a slash the text a
    /// screen reader has in its place.
    /// </summary>
    internal sealed class ContentWithAlternativeConverter(IValueConverter list, IValueConverter alternative) : IValueConverter
    {
        /// <summary>Whether <paramref name="token"/> is the slash before the alternative text.</summary>
        internal static bool IsSlash(Token token) => token.Type is TokenType.Delim && token.Data.Is("/");

        public IPropertyValue Convert(IReadOnlyList<Token> value)
        {
            var slash = -1;
            for (var i = 0; i < value.Count && slash < 0; i++)
            {
                if (IsSlash(value[i])) slash = i;
            }

            if (slash < 0) return list.Convert(value);

            var before = value.Take(slash).ToArray();
            var after = value.Skip(slash + 1).ToArray();

            return HasContent(before) && HasContent(after) && list.Convert(before) is not null && alternative.Convert(after) is not null
                ? new ContentWithAlternativeValue(value)
                : null;

            static bool HasContent(Token[] tokens) => tokens.Any(static token => token.Type is not TokenType.Whitespace);
        }

        public IPropertyValue Construct(Property[] properties) => list.Construct(properties);

        private sealed class ContentWithAlternativeValue(IReadOnlyList<Token> original) : IPropertyValue
        {
            public string CssText => Original.ToText();

            public TokenValue Original { get; } = new TokenValue(original);

            public TokenValue ExtractFor(string name) => Original;
        }
    }
}
