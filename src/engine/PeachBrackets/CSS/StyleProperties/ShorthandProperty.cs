#nullable disable

using System;

namespace PeachBrackets.Css
{
    internal abstract class ShorthandProperty : Property
    {
        protected ShorthandProperty(string name, PropertyFlags flags = PropertyFlags.None)
            : base(name, flags | PropertyFlags.Shorthand)
        {
        }

        /// <summary>
        /// The text of this shorthand for a block that holds <paramref name="properties"/>, or null when it cannot say what they do. That is also the
        /// case when one the shorthand can only reset has a value of its own: the shorthand would set it back.
        /// </summary>
        public virtual string Stringify(Property[] properties)
        {
            return Array.Exists(properties, property => !property.IsInitial && PropertyFactory.Instance.IsOnlyReset(Name, property.Name))
                ? null
                : Converter.Construct(properties)?.CssText;
        }

        /// <summary>The declarations this one stands for: one for each longhand it covers, with what is stated here about it or its initial value.</summary>
        public virtual Property[] Expand()
        {
            var longhands = PropertyFactory.Instance.CreateLonghandsFor(Name);
            Export(longhands);
            return longhands;
        }

        private void Export(Property[] properties)
        {
            foreach (var property in properties)
            {
                var value = DeclaredValue.ExtractFor(property.Name);

                // A longhand this shorthand's grammar didn't actually match any tokens for (e.g.
                // "background-color" when "background: none" only matched the image slot) must reset
                // to its initial value, per CSS Cascading - a shorthand declaration always sets every
                // longhand it covers, explicitly or implicitly. An empty (but non-null) extracted
                // TokenValue means exactly that "omitted", so it's treated the same as null here to
                // reach TrySetValue's existing null -> TokenValue.Initial fallback; passing the empty
                // value through as-is would instead fail conversion silently, leaving the longhand's
                // previous declaration (from an earlier, lower-priority rule) as the winning cascade
                // value instead of being properly overridden.
                var effectiveValue = value is { Count: 0 } ? null : value;

                if (property.TrySetValue(effectiveValue)) property.IsImportant = IsImportant;
            }
        }
    }
}