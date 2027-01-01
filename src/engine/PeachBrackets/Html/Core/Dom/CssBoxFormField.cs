using PeachBrackets.Annotations;
using PeachDrawing.Core;
using PeachBrackets.Html.Handlers;
using PeachBrackets.Html.Parse;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// CSS box for an <c>&lt;input&gt;</c> or <c>&lt;select&gt;</c> element. Its layout is the same
    /// ordinary inline-block flow every <see cref="CssBox"/> gets from the UA stylesheet's
    /// <c>input, select { display: inline-block }</c> rule, but - like <see cref="CssBoxImage"/> -
    /// it owns a phantom <c>Words</c> entry so <see cref="CssLayoutEngine.MeasureIntrinsicSize"/>
    /// gives it a sane default size (<see cref="NaturalSize"/>) when the author sets no explicit CSS width/height -
    /// without this, an empty, content-less inline-block box resolves to zero size regardless of any
    /// explicit width/height, since (unlike a block-level box) inline-block sizing for a box with no
    /// words is otherwise never driven through the width/height-resolving codepath at all.
    /// <c>&lt;select&gt;</c>'s own <c>&lt;option&gt;</c> children stay real <see cref="CssBox"/>
    /// children (read directly by <c>FormFieldMapper.ClassifySelect</c>'s tree walk, off
    /// <see cref="CssBox.Boxes"/>/<see cref="CssBox.HtmlTag"/> - a DOM-structure read, not a layout
    /// one) but are never laid out or painted as flowed content: <see cref="MeasureWordsSize"/> below
    /// takes the same "replaced element" shortcut <see cref="CssBoxImage"/>'s own override does -
    /// skipping the base implementation entirely, the same base call that would otherwise recurse
    /// into measuring each child's own words - so an &lt;option&gt;'s text is simply never measured,
    /// and unmeasured content never reaches a paintable fragment.
    /// This type also exists so <c>FragmentContentPainters.For</c> can dispatch a dedicated painter and
    /// <c>MonolithicContent.IsReplaced</c> can keep a field from splitting across a page break.
    /// </summary>
    internal sealed class CssBoxFormField : CssBox
    {
        readonly CssRectFormField _word;

        /// <summary>
        /// Init.
        /// </summary>
        /// <param name="parent">the parent box of this box</param>
        /// <param name="tag">the html tag data of this box</param>
        public CssBoxFormField(CssBox? parent, HtmlTag tag)
            : base(parent, tag)
        {
            _word = new CssRectFormField(this);
            Words.Add(_word);
        }

        /// <summary>Whether this is a <c>&lt;textarea&gt;</c>, a multi-line text control whose text is its value rather than flowed content.</summary>
        internal bool IsTextArea => HtmlTag?.Name.Equals("textarea", System.StringComparison.OrdinalIgnoreCase) == true;

        /// <summary>The state of the <c>type</c> attribute of an <c>input</c>, "text" where it names none.</summary>
        internal string InputType => GetAttribute("type", "text").Trim().ToLowerInvariant() is { Length: > 0 } type ? type : "text";

        /// <summary>Whether this is a <c>select</c> that shows its options as a list and not only the chosen one (HTML Standard section 15.5.16).</summary>
        internal bool IsListBox => IsSelect && (HtmlTag!.HasAttribute("multiple") || PositiveInt("size", 1) > 1);

        private bool IsSelect => HtmlTag?.Name.Equals("select", System.StringComparison.OrdinalIgnoreCase) == true;

        /// <summary>What a button input says.</summary>
        internal string ButtonLabel => GetAttribute("value", string.Empty) is { Length: > 0 } label ? label
            : InputType switch { "submit" => "Submit", "reset" => "Reset", _ => string.Empty };

        /// <summary>
        /// The content size of a control without a CSS size, in CSS pixels: as many characters or lines of its font as its attributes ask for (HTML Standard sections 15.5.6, 15.5.16 and
        /// 15.5.17), or the text it shows.
        /// </summary>
        private (double Width, double Height) NaturalSize(Canvas g)
        {
            var unit = (HtmlContainer?.RenderContext?.LayoutUnitsPerPoint ?? 1.0) * 0.75;
            var line = ActualFont.Height / unit;

            if (IsTextArea) return (PositiveInt("cols", 20) * WidthOf("0"), PositiveInt("rows", 2) * line);

            if (IsSelect)
            {
                var widest = 0d;
                foreach (var option in FormFieldMapper.Classify(this).Options ?? []) widest = System.Math.Max(widest, WidthOf(option.Label));

                return IsListBox ? (widest, PositiveInt("size", 4) * line) : (widest + line, line);
            }

            return InputType switch
            {
                "checkbox" or "radio" => (13, 13),
                "submit" or "reset" or "button" => (WidthOf(ButtonLabel), line),
                "file" => (WidthOf(Paint.Content.ScreenFormControlPainter.FileButtonLabel + Paint.Content.ScreenFormControlPainter.FileLabel(string.Empty)) + 16, line),
                "range" => (129, 16),
                "color" => (44, 23),
                "image" => (20, 20),
                "date" or "time" or "datetime-local" or "month" or "week" => (WidthOf(Paint.Content.ScreenFormControlPainter.DateTimeHint(InputType)), line),
                _ => (PositiveInt("size", 20) * WidthOf("0"), line),
            };

            double WidthOf(string text) => g.MeasureString(text, ActualFont).Width / unit;
        }

        private int PositiveInt(string attribute, int fallback) =>
            int.TryParse(GetAttribute(attribute, string.Empty), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > 0 ? n : fallback;

        /// <summary>
        /// Whether the control is one line of text, so its baseline is that line's rather than its bottom margin edge: a text entry input, a button, a file chooser or a drop-down
        /// <c>&lt;select&gt;</c> (a list box shows several lines and a <c>&lt;textarea&gt;</c> is not one). HTML renders these as an <c>inline-block</c> "depicting
        /// a one-line text control", and CSS 2.1 section 10.8.1 puts an inline-block's baseline on its last line box, which here is that line of text.
        /// </summary>
        internal bool HasTextLineBaseline => IsSelect ? !IsListBox : !IsTextArea && InputType is not ("hidden" or "checkbox" or "radio" or "range" or "color" or "image");

        /// <summary>
        /// How far below the top of the border box <paramref name="borderBoxHeight"/> tall the baseline of the control's line of text is: the line is
        /// centered in the content box, as <c>ScreenFormControlPainter</c> places it.
        /// </summary>
        internal double TextLineBaselineOffset(double borderBoxHeight)
        {
            var font = ActualFont;
            var contentHeight = System.Math.Max(0, borderBoxHeight - ActualBorderTopWidth - ActualBorderBottomWidth - ActualPaddingTop - ActualPaddingBottom);
            return ActualBorderTopWidth + ActualPaddingTop + System.Math.Max((contentHeight - font.Height) / 2, 0) + font.Ascent;
        }

        /// <summary>The baseline of the control's line of text, given the border box the flow left it at.</summary>
        internal double TextLineBaseline(Rect borderBox) => borderBox.Top + TextLineBaselineOffset(borderBox.Height);

        internal override ValueTask MeasureWordsSize(Canvas g)
        {
            if (!_wordsSizeMeasured)
            {
                MeasureWordSpacing(g);
                _wordsSizeMeasured = true;
            }

            // Asked each time, as for a picture: a flex or grid container states the width of its items after they were measured.

            var (intrinsicWidth, intrinsicHeight) = NaturalSize(g);
            CssLayoutEngine.MeasureIntrinsicSize(_word, intrinsicWidth, intrinsicHeight, hasIntrinsicRatio: false);
            return ValueTask.CompletedTask;
        }
    }
}
