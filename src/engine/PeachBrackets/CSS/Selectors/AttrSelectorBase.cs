namespace PeachBrackets.Css
{
    internal abstract class AttrSelectorBase : SelectorBase, IAttrSelector
    {
        protected AttrSelectorBase(string attribute, string value, string text,
            AttrCaseSensitivity caseSensitivity = AttrCaseSensitivity.Default) : base(Priority.OneClass, text)
        {
            Attribute = QualifiedName(attribute);
            Value = value;
            CaseSensitivity = caseSensitivity;
        }

        /// <summary>The name the document has the attribute under: <c>epub:type</c> for the selector <c>[epub|type]</c>.</summary>
        public string Attribute { get; }
        public string Value { get; }
        public AttrCaseSensitivity CaseSensitivity { get; }

        /// <summary>
        /// A selector writes a namespaced name as <c>prefix|name</c>, a document as <c>prefix:name</c>. Neither keeps its namespaces for
        /// matching, so the two are the same attribute when their prefixes are the same.
        /// </summary>
        private static string QualifiedName(string attribute)
        {
            var separator = attribute.IndexOf('|');
            if (separator < 0) return attribute;
            var name = attribute[(separator + 1)..];
            return attribute[..separator] == "*" ? name : $"{attribute[..separator]}:{name}";
        }

        /// <summary>The serialized modifier (Selectors 4 §6.3), including its leading space, or empty for none.</summary>
        protected static string Flag(AttrCaseSensitivity caseSensitivity) => caseSensitivity switch
        {
            AttrCaseSensitivity.Insensitive => " i",
            AttrCaseSensitivity.Sensitive => " s",
            _ => string.Empty
        };
    }
}
