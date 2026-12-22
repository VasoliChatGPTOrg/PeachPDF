namespace PeachBrackets.Css
{
    using System;
    using static Converters;

    internal sealed class FontProperty : ShorthandProperty
    {
        private static readonly IValueConverter StyleConverter = WithOrder(
            WithAny(
                FontStyleConverter.Option().For(PropertyNames.FontStyle),
                FontVariantCss2Converter.Option().For(PropertyNames.FontVariantCaps),
                FontWeightConverter.Or(WeightNumberConverter).Option().For(PropertyNames.FontWeight),
                FontStretchConverter.Option().For(PropertyNames.FontStretch)),
            WithOrder(
                FontSizeConverter.Required().For(PropertyNames.FontSize),
                LineHeightConverter.StartsWithDelimiter().Option().For(PropertyNames.LineHeight),
                FontFamiliesConverter.Required().For(PropertyNames.FontFamily)))
            .Or(SystemFontConverter)
            .OrGlobalValue();

        internal FontProperty()
            : base(PropertyNames.Font, PropertyFlags.Inherited | PropertyFlags.Animatable)
        {
        }

        internal override IValueConverter Converter => StyleConverter;

        /// <summary>A part at its initial value is left out, the line height with its slash. The size and the family cannot be: without them the shorthand says nothing.</summary>
        public override string? Stringify(Property[] properties) => base.Stringify(Array.FindAll(properties, property => !property.IsInitial));
    }
}