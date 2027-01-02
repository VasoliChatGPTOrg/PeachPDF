// "Therefore those skilled at the unorthodox
// are infinite as heaven and earth,
// inexhaustible as the great rivers.
// When they come to an end,
// they begin again,
// like the days and months;
// they die and are reborn,
// like the four seasons."
//
// - Sun Tsu,
// "The Art of War"

using System;
using PeachBrackets.Css;
using PeachBrackets.Html.CounterStyles;
using PeachDrawing.Core;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// CSS box for a synthesized <c>::marker</c> pseudo-element. Owns its own content resolution,
    /// sizing and positioning - a real, cascaded box mirroring how <c>::before</c>/<c>::after</c>
    /// already work, and following the same "replaced-element subclass owns one phantom word plus its
    /// own <see cref="PerformLayoutImp"/>" pattern as <see cref="CssBoxImage"/>/<see cref="CssBoxSvg"/>.
    /// Its content is drawn by <c>MarkerFragmentPainter</c>.
    /// </summary>
    internal sealed class CssBoxMarker : CssBox
    {
        /// <summary>
        /// The default marker shape ("disc"/"circle"/"square") when the effective content is the
        /// procedural default (<c>content: normal</c>) and the owning list item's
        /// <see cref="ListArea.ListStyleType"/> is one of those three - vector-drawn directly
        /// by <c>MarkerFragmentPainter</c>, not literal text. Null for text/image markers.
        /// </summary>
        internal string? MarkerShape { get; private set; }

        /// <summary>
        /// Whether <see cref="CssBox.ContentImage"/> is owned by this box (and should be
        /// disposed with it) or merely borrowed from the owning list item's own
        /// <see cref="ListArea.ListStyleImage"/> (whose lifecycle belongs to that list item,
        /// not this marker) - set false only by <see cref="ResolveDefaultContent"/>'s procedural
        /// <c>list-style-image</c> case; an author <c>content: url(...)</c> override (resolved by
        /// <see cref="CssContentEngine"/> before this box's own content ever needs to be considered)
        /// is owned by this box, exactly like <c>::before</c>/<c>::after</c>. It also decides how the
        /// image is aligned within the marker box - see <c>MarkerFragmentPainter</c>.
        /// </summary>
        internal bool OwnsContentImage => _ownsContentImage;

        private bool _ownsContentImage = true;

        private bool _listImageIsBroken;

        public CssBoxMarker(CssBox parent)
            : base(parent, null)
        {
            IsMarkerPseudoElement = true;
        }

        /// <summary>
        /// Resolves the marker's default (<c>content: normal</c>) representation from the owning list
        /// item's own <see cref="ListArea.ListStyleType"/>/<see cref="ListArea.ListStyleImage"/>
        /// and the CSS <c>list-item</c> counter (<see cref="CssCounterEngine"/>) - the same generic
        /// counter machinery <c>content: counter(list-item)</c> already uses, so the two are always
        /// consistent by construction. Called from <c>DomParser.CorrectTextBoxes</c>, right after
        /// <see cref="CssContentEngine.ApplyContent"/> - which already fully resolves any actual author
        /// <c>content</c> override (string/counter()/attr()/url()/gradients/none) - so this only ever
        /// needs to act when <c>Content</c> is still the unmodified default, "normal".
        /// </summary>
        internal void ResolveDefaultContent()
        {
            if (!Content.Trim().Equals(Keywords.Normal, System.StringComparison.OrdinalIgnoreCase)) return;
            if (ParentBox is not CssBox owner) return;

            if (owner.ListStyleImage is not null && !_listImageIsBroken)
            {
                ContentImage = owner.ListStyleImage;
                _ownsContentImage = false;
                return;
            }

            var listStyleType = owner.ListStyleType;

            if (listStyleType.Equals(Keywords.Disc, System.StringComparison.OrdinalIgnoreCase) ||
                listStyleType.Equals(Keywords.Circle, System.StringComparison.OrdinalIgnoreCase) ||
                listStyleType.Equals(Keywords.Square, System.StringComparison.OrdinalIgnoreCase))
            {
                MarkerShape = listStyleType.ToLowerInvariant();

                // An outside marker's shape is explicitly centered within the owner's line box
                // (PerformLayoutImp's own MarkerShape branch below). An inside marker never reaches
                // that code - it's positioned by the ordinary inline vertical-align algorithm instead
                // (CssLayoutEngine's own line-box pass), which defaults every box to baseline. A small
                // vector shape baseline-aligned like a text glyph sits noticeably high relative to the
                // adjacent text; middle-align it against the line the same way the outside path does.
                VerticalAlign = CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>>.FromValue(
                    Keywords.Middle, new CssKeywordOrValue<VerticalAlignment, LengthOrCalc>(VerticalAlignment.Middle, null));
                return;
            }

            if (listStyleType == Keywords.None) return; // no marker at all

            // An author-defined counter style (an @counter-style name, which may also override a predefined
            // one, or an inline symbols()) formats the item's list-item counter and brings its own
            // prefix/suffix; checked before the predefined styles below so an override wins.
            var registry = HtmlContainer?.CounterStyles;
            if (CounterStyleRegistry.Find(listStyleType, registry) is { } customStyle)
            {
                var customIndex = CssCounterEngine.GetCounter(this, Keywords.ListItem)?.Value ?? 1;
                var (prefix, suffix) = CounterStyleFormatter.GetAffixes(customStyle, registry);
                Text = prefix + CounterStyleFormatter.Format(customIndex, customStyle, registry) + suffix;
                return;
            }

            if (listStyleType.Equals(Keywords.DisclosureOpen, System.StringComparison.OrdinalIgnoreCase) ||
                listStyleType.Equals(Keywords.DisclosureClosed, System.StringComparison.OrdinalIgnoreCase))
            {
                // CSS Counter Styles Level 3 §6.3: a fixed symbol, not a counted numbering style - every item gets the
                // same triangle regardless of its list-item index. Drawn as a vector shape like disc/circle/square, not
                // as the U+25B8/U+25BE glyph: no font is promised to have those, and a document that embeds its fonts
                // (PDF/A) cannot fall back to the placeholder glyph.
                MarkerShape = listStyleType.ToLowerInvariant();
                VerticalAlign = CssProperty<CssKeywordOrValue<VerticalAlignment, LengthOrCalc>>.FromValue(
                    Keywords.Middle, new CssKeywordOrValue<VerticalAlignment, LengthOrCalc>(VerticalAlignment.Middle, null));
                return;
            }

            // list-style-type: <string> - a literal marker (e.g. list-style-type: "-> ") rather than a
            // named counter style: no counting, and per CSS Lists Level 3 no automatic suffix is
            // appended (unlike every named style below, which get "."). ListStyleType stores the raw
            // CSS-OM serialization of the declared value, so a string value still carries its quotes -
            // only tokenize the (rare) case that could actually be one, rather than paying tokenizer
            // cost for every ordinary keyword value.
            if (listStyleType.Length > 0 && (listStyleType[0] == '"' || listStyleType[0] == '\''))
            {
                using var pooledTokens = CssValueParser.GetCssTokensPooled(listStyleType);
                List<Token> tokens = pooledTokens;
                if (tokens.Count == 1 && tokens[0] is { Type: TokenType.String } literalMarker)
                {
                    Text = literalMarker.Data.ToString();
                    return;
                }
            }

            var index = CssCounterEngine.GetCounter(this, Keywords.ListItem)?.Value ?? 1;

            // The East Asian longhand styles carry their own suffix (section 7.1) in place of the "." every other named style gets.
            Text = CssCounterEngine.FormatCounterValue(index, listStyleType) + (EastAsianCounterStyles.SuffixOf(listStyleType) ?? ".");
        }

        /// <summary>
        /// Gives the item the mark of its <c>list-style-type</c> once the picture of its <c>list-style-image</c> has turned out to be none: "if the image is not available" the
        /// type decides (CSS 2.1 section 12.5.1).
        /// </summary>
        private async ValueTask ReplaceABrokenListImage()
        {
            if (_ownsContentImage || ContentImage is not Entities.CssImage.Url picture) return;

            await picture.EnsureLoadedAsync(HtmlContainer!);
            if (picture.Image is not null || picture.SvgDocument is not null) return;

            _listImageIsBroken = true;
            _ownsContentImage = true;
            ContentImage = null;
            Words.Clear();

            ResolveDefaultContent();
            CssBidiParagraphResolver.ResolveOwnTextAsParagraph(this);
            if (!string.IsNullOrEmpty(Text)) ParseToWords();
        }

        internal override async ValueTask MeasureWordsSize(Canvas g)
        {
            await ReplaceABrokenListImage();

            if (!_wordsSizeMeasured)
            {
                if (MarkerShape is not null && Words.Count == 0)
                {
                    // Matches the disc/circle/square sizing math list markers have always used -
                    // centered within the line, not top-aligned like a text glyph.
                    if (MarkerShape is Keywords.DisclosureOpen or Keywords.DisclosureClosed)
                    {
                        // The triangle, then the space a glyph marker would have had after it, which a summary's inside marker needs
                        // (a list item's own marker has a margin for it).
                        var triangle = ActualFont.Height * 0.5;
                        Words.Add(new CssRectShape(this) { Width = triangle + (ActualFont.Height * 0.3), Height = triangle });
                    }
                    else
                    {
                        var shapeSize = ActualFont.Height * 0.35;
                        Words.Add(new CssRectShape(this) { Width = shapeSize, Height = shapeSize });
                    }
                }
                else if (ContentImage is not null and not Entities.CssImage.Url && Words.Count == 0)
                {
                    // A gradient has no natural size: one em each way (css-lists-3 section 3.1). A picture's size is for base.MeasureWordsSize to find, once it is read.
                    var size = ActualFont.Size;
                    Words.Add(new CssRectImage(this) { Width = size, Height = size });
                }
            }

            await base.MeasureWordsSize(g);
        }

        /// <summary>
        /// Positions an <c>outside</c> marker (the CSS default) relative to its owner, once the frame above
        /// the owner has assigned its <c>Location</c> - see the call site, <c>CssBox.LayoutOutsideMarker</c>,
        /// and its remarks for why that is the pass the item <i>starts</i> in rather than the one it ends in.
        /// Per CSS2.1 12.5.1 / CSS Lists Level 3, an outside marker must not affect the layout of the
        /// rest of the list item, so it's never part of the owner's own inline flow (excluded in
        /// <c>CssLayoutEngine.FlowBox</c>) - its geometry is entirely self-computed here instead, the
        /// same way a floated or absolutely-positioned box computes its own position from its
        /// containing block rather than from generic inline flow. An <c>inside</c> marker needs none of
        /// this - it's simply the owner's first inline child, positioned by the ordinary inline-layout
        /// algorithm like any other flowed content.
        /// </summary>
        protected override async ValueTask PerformLayoutImp(Canvas g, CssBox frame, bool framePlacesChild)
        {
            // This box's own pass never routes through CssBox.BeginBlockPass (there is no prologue/
            // placement/content split for a marker), so nothing else clears CssBox._awaitingRefill for it -
            // without this, a container resetting this marker once and then genuinely laying it out again
            // here would leave a later reset skipped as a stale no-op.
            _awaitingRefill = false;

            await MeasureWordsSize(g);

            if (ListStylePosition.Value != ListStylePositionMode.Outside) return;
            if (ParentBox is not CssBox owner) return;

            if (owner.WritingMode.Value.IsVertical() && owner.PlacesItselfAsBlockBox)
            {
                PlaceBeforeFirstVerticalLine(g, owner);
                return;
            }

            // A marker is more than one word where its text changes writing system or holds a space ("一、", "Step 1").
            var width = 0d;
            var height = Words.Count > 0 ? 0 : owner.ActualFont.Height;
            for (var i = 0; i < Words.Count; i++)
            {
                width += Words[i].Width + SpaceAfterWord(i);
                height = Math.Max(height, Words[i].Height);
            }

            // CSS 2.1 §10.8.1 / css-lists-3 §3.5: the marker sits on the baseline of the item's own
            // first line, not at its content-box top. The two coincide only while the marker's font
            // matches the item's - a ::marker { font-size } override otherwise leaves the marker's own
            // baseline below the text it is numbering, by the difference of the two ascents. The line
            // has already been through CssLayoutEngine.ApplyVerticalAlignment by the time this runs (see
            // this method's own remarks on why the marker is positioned after LayoutContents), so its
            // BaselineY is final.
            var contentTop = TopOfFirstLineOnThePageBeingFilled(owner) ?? owner.Location.Y + owner.ActualBorderTopWidth + owner.ActualPaddingTop;
            var baselineY = FirstLineBaselineOf(owner);

            double top;

            if (MarkerShape is not null)
            {
                // A vector shape has no baseline of its own; centre the (much smaller) glyph on the
                // line's own middle, so it sits level with the adjacent text the way a disc does in a
                // browser. Measured from the baseline when there is one, so it tracks a line the
                // marker's own font-size grew rather than assuming the item's font governs it.
                top = baselineY is { } shapeBaseline
                    ? shapeBaseline - owner.ActualFont.Ascent + (owner.ActualFont.Height - height) / 2
                    : contentTop + (owner.ActualFont.Height - height) / 2;
            }
            else
            {
                // A picture stands on the baseline.
                top = baselineY is { } textBaseline ? textBaseline - (IsImage ? height : ActualFont.Ascent) : contentTop;
            }

            // Outside the border of the item, as browsers have it and not beside its text: the left one, or the right one in an item that runs right to left. Where a
            // float before the item takes the start of its lines, it moves with them, or it would stand over the float.
            var (start, end) = CssLayoutEngine.LinesBesideEarlierFloats(owner, baselineY is { } firstBaseline ? Math.Max(contentTop, firstBaseline - owner.ActualFont.Ascent) : contentTop);
            var left = owner.Direction.Value == DirectionMode.Rtl
                ? owner.ActualRight - Math.Max(0, owner.ClientRight - end) + ActualMarginLeft
                : owner.Location.X + Math.Max(0, start - owner.ClientLeft) - width - ActualMarginRight;

            Location = new PaintPoint(left, top);
            Size = new Size(width, height);

            var along = left;
            foreach (var run in CssLayoutEngine.OrderWordsOfALine(Words))
            {
                for (var i = 0; i < run.Length; i++)
                {
                    var index = run.IsRtl ? run.Start + run.Length - 1 - i : run.Start + i;
                    var word = Words[index];
                    var space = SpaceAfterWord(index);
                    word.Left = run.IsRtl ? along + space : along;
                    word.Top = top;
                    along += word.Width + space;
                }
            }
        }

        private double SpaceAfterWord(int index) => index + 1 < Words.Count ? Words[index].ActualWordSpacing : 0;

        /// <summary>Places an outside marker of an item in vertical text: before the start of its first line, along it, and in the middle of its thickness.</summary>
        private void PlaceBeforeFirstVerticalLine(Canvas g, CssBox owner)
        {
            var frame = WritingModeFrame.For(owner);
            var (left, right) = FirstVerticalLineOf(owner)?.VerticalLineEdges(frame.BlockStartIsRight)
                ?? (frame.BlockStartIsRight ? (owner.ClientRight - owner.ActualFont.Height, owner.ClientRight) : (owner.ClientLeft, owner.ClientLeft + owner.ActualFont.Height));

            var sizes = Words.ConvertAll(word => MarkerShape is null ? CssLayoutEngine.NaturalWordSize(g, word) : (word.Width, word.Height));
            var length = 0d;
            var thickness = 0d;

            for (var i = 0; i < sizes.Count; i++)
            {
                length += sizes[i].Item1 + SpaceAfterWord(i);
                thickness = Math.Max(thickness, sizes[i].Item2);
            }

            var top = frame.InlineStartIsBottom ? owner.ActualBottom + ActualMarginTop : owner.Location.Y - ActualMarginBottom - length;
            var middle = (left + right) / 2;
            Location = new PaintPoint(middle - thickness / 2, top);
            Size = new Size(thickness, length);

            for (var i = 0; i < Words.Count; i++)
            {
                var (along, across) = sizes[i];
                (Words[i].Left, Words[i].Top, Words[i].Width, Words[i].Height) = (middle - across / 2, top, across, along);
                top += along + SpaceAfterWord(i);
            }
        }

        private static CssLineBox? FirstVerticalLineOf(CssBox owner)
        {
            for (var box = owner; box is not null; box = Fragmentation.BreakPropagation.FirstInFlowChild(box))
            {
                if (!box.WritingMode.Value.IsVertical()) return null;
                if (box.LineBoxes.Find(line => line.Words.Count > 0) is { } first) return first;
            }

            return null;
        }

        /// <summary>
        /// Where the text of an item begins whose own top is on an earlier page: its first paragraph had no room there and went to the page being filled,
        /// while the item keeps the place it was given. Null for an item that begins on the page its text begins on.
        /// </summary>
        /// <remarks>
        /// Not in a column: a fill that was abandoned leaves lines behind that are on no page (see <see cref="FirstLineBaselineOf"/>).
        /// </remarks>
        private static double? TopOfFirstLineOnThePageBeingFilled(CssBox owner)
        {
            if (owner.HtmlContainer is not { HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: false } page } container
                || container.SlotStartingAt(owner.Location.Y) >= page.SlotIndex)
            {
                return null;
            }

            for (var box = Fragmentation.BreakPropagation.FirstInFlowChild(owner); box is not null; box = Fragmentation.BreakPropagation.FirstInFlowChild(box))
            {
                if (box.LineBoxes.Count == 0) continue;

                var top = box.LineBoxes[0].LineTop;
                return container.SlotStartingAt(top) == page.SlotIndex ? top : null;
            }

            return null;
        }

        /// <summary>
        /// The baseline of the first line of the owning list item, or null where the item begins with something that has no line of its own to share: a table,
        /// a flex or grid container, a block picture.
        /// </summary>
        /// <remarks>
        /// The line can be in a block the item begins with, or in the one after blocks with nothing in them. A column fill that is abandoned leaves lines behind in such a block, and a marker placed by one
        /// is on no page (<c>StraddlingListMarkerTests.ABlockContentItemAColumnFillAttemptAbandons_ClaimsItsMarkerExactlyOnce</c>): it is the pass that
        /// kept nothing of the item that takes the marker back, <c>CssBox.TakeBackTheMarkerOfAnItemThisPassKeptNothingOf</c>.
        /// </remarks>
        private static double? FirstLineBaselineOf(CssBox owner)
        {
            for (var box = owner; box is not null; box = FirstChildWithContent(box))
            {
                // A block the item holds first shares its first line with the item. A table, a flex or grid container and a block picture have none to share.
                if (box.DerivedStyle.ActualDisplay is not (Keywords.Block or Keywords.ListItem or Keywords.FlowRoot) && !ReferenceEquals(box, owner)) return null;
                if (box.IsReplacedBlockWrapper) return null;

                foreach (var lineBox in box.LineBoxes)
                {
                    if (lineBox.BaselineY is { } baselineY) return baselineY;
                }
            }

            return null;
        }

        private static CssBox? FirstChildWithContent(CssBox box)
        {
            CssBox? empty = null;
            foreach (var child in box.Boxes)
            {
                if (!Fragmentation.BreakPropagation.IsInFlow(child)) continue;
                if (child.ActualBottom - child.Location.Y > 0.01 || child.LineBoxes.Exists(static line => line.BaselineY is not null)) return child;

                empty ??= child;
            }

            return empty;
        }

        public override void Dispose()
        {
            if (!_ownsContentImage)
            {
                // Borrowed from the owning list item's own ListStyleImage, whose lifecycle belongs to
                // that box - clear the reference here so base.Dispose() doesn't dispose it out from
                // under the owner.
                ContentImage = null;
            }

            base.Dispose();
        }
    }
}
