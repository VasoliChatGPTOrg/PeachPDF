#nullable disable

using System;

namespace PeachBrackets.Css
{
    using static Converters;

    /// <summary>
    /// The real CSS Fonts <c>font-variant</c> shorthand, within PeachPDF's implemented subset: a single
    /// optional <c>font-variant-caps</c> keyword, a single optional <c>font-variant-position</c>
    /// keyword, a single optional <c>font-variant-emoji</c> keyword, and a single optional
    /// <c>font-variant-alternates</c> clause set, combined (in any order)
    /// with the <c>font-variant-ligatures</c>/<c>font-variant-numeric</c>/<c>font-variant-east-asian</c>
    /// token grammars, or the literal <c>none</c> (sets ligatures to <c>none</c>, everything else to
    /// <c>normal</c>), or Prince's proprietary <c>prince-opentype(...)</c> function (decomposed into the
    /// same longhands plus <c>font-feature-settings</c> - see <see cref="PrinceOpenTypeConverter"/>).
    /// </summary>
    internal sealed class FontVariantProperty : ShorthandProperty
    {
        private static readonly IValueConverter StyleConverter =
            new IdentifierValueConverter<object>(Keywords.None, null).For(PropertyNames.FontVariantLigatures)
                .Or(
                    WithAny(
                        FontVariantCapsConverter.Option().For(PropertyNames.FontVariantCaps),
                        new FontVariantLigaturesValueConverter().Option().For(PropertyNames.FontVariantLigatures),
                        new FontVariantNumericValueConverter().Option().For(PropertyNames.FontVariantNumeric),
                        new FontVariantEastAsianValueConverter().Option().For(PropertyNames.FontVariantEastAsian),
                        FontVariantPositionConverter.Option().For(PropertyNames.FontVariantPosition),
                        FontVariantEmojiConverter.Option().For(PropertyNames.FontVariantEmoji),
                        new FontVariantAlternatesGrammar().Option().For(PropertyNames.FontVariantAlternates)))
                .Or(new PrinceOpenTypeConverter())
                .OrGlobalValue();

        internal FontVariantProperty()
            : base(PropertyNames.FontVariant, PropertyFlags.Inherited)
        {
        }

        internal override IValueConverter Converter => StyleConverter;

        /// <summary>
        /// Only what is stated is written. The keyword <c>none</c> is a value of the ligatures that can stand beside no other, so with another longhand
        /// set there is no shorthand that says both.
        /// </summary>
        public override string Stringify(Property[] properties)
        {
            var stated = Array.FindAll(properties, property => !property.IsInitial);
            var noLigatures = Array.Exists(stated, property => property.Name == PropertyNames.FontVariantLigatures && property.Value == Keywords.None);
            return stated.Length == 0 ? Keywords.Normal : noLigatures && stated.Length > 1 ? null : base.Stringify(stated);
        }

        /// <summary>
        /// The shorthand leaves <c>font-feature-settings</c> alone (CSS Fonts 4 §6.11). Only Prince's function states it, for a feature none of
        /// the longhands stands for.
        /// </summary>
        public override Property[] Expand()
        {
            var longhands = base.Expand();
            if (DeclaredValue is not PrinceOpenTypeConverter.PrinceOpenTypeValue { FeatureSettings: { } settings })
                return longhands;

            var features = PropertyFactory.Instance.CreateLonghand(PropertyNames.FontFeatureSettings);
            if (features.TrySetValue(settings)) features.IsImportant = IsImportant;

            return [.. longhands, features];
        }
    }
}
