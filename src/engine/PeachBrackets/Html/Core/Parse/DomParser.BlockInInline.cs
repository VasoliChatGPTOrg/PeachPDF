using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Parse
{
    internal sealed partial class DomParser
    {
        /// <summary>
        /// Rearranges the contents of a block container whose inline boxes hold blocks, so that blocks have only blocks beside them (CSS 2.1 §9.2.1.1: "When an inline box
        /// contains an in-flow block-level box, the inline box (and its inline ancestors within the same line box) are broken around the block-level box").
        /// </summary>
        /// <remarks>
        /// <para>
        /// The contents are walked once, in document order. What is inline goes to an anonymous block holding the lines, inside a piece of each inline element open at that place; a
        /// block ends the lines and every piece, and stands between them. So <c>a&lt;i&gt;b&lt;b&gt;c&lt;div/&gt;d&lt;/b&gt;e&lt;/i&gt;f</c> becomes the lines
        /// <c>a&lt;i&gt;b&lt;b&gt;c&lt;/b&gt;&lt;/i&gt;</c>, the block, and the lines <c>&lt;i&gt;&lt;b&gt;d&lt;/b&gt;e&lt;/i&gt;f</c>, however many levels there are.
        /// </para>
        /// <para>
        /// A run of blocks stays inside a block box for each element open around it, which has the element's tag and what of its style reaches the blocks - its relative position, its
        /// opacity, its text decoration - and none of its margins, borders, padding and background. Without it an element that holds only a block would leave no box at all, and a link
        /// or the target of one would be lost with it.
        /// </para>
        /// </remarks>
        private sealed class BlockInInlineSplitter(CssBox container)
        {
            /// <summary>The inline elements open at the place reached, outermost first.</summary>
            private readonly List<BrokenInline> _open = [];

            /// <summary>Inlines that ended after a block with nothing behind it in the line yet: the piece with their end edge is still to be made.</summary>
            private readonly List<BrokenInline> _ended = [];

            /// <summary>The anonymous block the lines at the place reached are in, or null right after a block and at the start.</summary>
            private CssBox? _lines;

            public void Split()
            {
                if (container.DerivedStyle.ActualDisplay == Keywords.Inline)
                {
                    container.IsInlineBoxSplitByBlock = true;
                    container.SetGeneratedDisplay(CssProperty<DisplayMode>.FromValue(Keywords.Block, DisplayMode.Block));
                }

                PlaceContentsOf(container);
                EndInlines();
            }

            private void PlaceContentsOf(CssBox box)
            {
                var children = box.Boxes.ToArray();
                box.Boxes.Clear();

                foreach (var child in children)
                {
                    if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsFloated)
                    {
                        // A float before any text of the line is a child of the block flow, as one written there is: it can then go on in the next column as a block does.
                        Attach(child, _lines is null ? BlockParent() : LineParent());
                    }
                    else if (child.IsAbsolutelyPositioned || child.IsBrElement)
                    {
                        PlaceInLine(child);
                    }
                    else if (!child.IsInline)
                    {
                        PlaceBlock(child);
                    }
                    else if (ContainsInlinesOnlyDeep(child))
                    {
                        // A collapsible space at the start of a line is not there.
                        if (_lines is null && child is { HtmlTag: null, IsPseudoElement: false, PreservesSpaces: false, Text: not null, Boxes.Count: 0, IsSpaceOrEmpty: true }) continue;

                        PlaceInLine(child);
                    }
                    else
                    {
                        _open.Add(new BrokenInline(child, _open.Count > 0 ? _open[^1] : null));
                        PlaceContentsOf(child);
                        Close();
                    }
                }
            }

            private void PlaceInLine(CssBox box)
            {
                // `display: block` does not make anything else of a <br> than the line break it is.
                if (box.IsBrElement && !box.IsInline)
                    box.SetGeneratedDisplay(CssProperty<DisplayMode>.FromValue(Keywords.Inline, DisplayMode.Inline));

                Attach(box, LineParent());
            }

            private void PlaceBlock(CssBox block)
            {
                EndInlines();

                // An inline begins on the line before the block even when nothing of it does: its start edge is there, and makes that line if nothing else is on it (CSS 2.1 §9.4.2).
                foreach (var inline in _open)
                    if (!inline.HasBegun && inline.HasEdge(atStart: true)) PieceOf(inline);

                foreach (var inline in _open) inline.EndPieceBeforeBlock(_lines);

                _lines = null;
                Attach(block, BlockParent());
            }

            private void Close()
            {
                var inline = _open[^1];
                _open.RemoveAt(_open.Count - 1);

                if (inline.Piece is null && inline.HasEdge(atStart: false)) _ended.Add(inline);
            }

            /// <summary>The box inline content goes into at the place reached: the piece of the innermost open inline, or the lines themselves.</summary>
            private CssBox LineParent()
            {
                EndInlines();
                return _open.Count > 0 ? PieceOf(_open[^1]) : Lines();
            }

            private void EndInlines()
            {
                foreach (var inline in _ended) PieceOf(inline);

                _ended.Clear();
            }

            private CssBox Lines()
            {
                if (_lines is not null) return _lines;

                _lines = CssBox.CreateBlock(container);
                _lines.IsInlineRunWrapper = true;
                foreach (var inline in _open) inline.BlockRun = null;

                return _lines;
            }

            private CssBox PieceOf(BrokenInline inline)
            {
                if (inline.Piece is not null) return inline.Piece;

                var parent = inline.Parent is null ? Lines() : PieceOf(inline.Parent);
                return inline.Piece = inline.MakePiece(parent);
            }

            private CssBox BlockParent()
            {
                var parent = container;
                foreach (var inline in _open)
                    parent = inline.BlockRun ??= inline.MakeBlockRun(parent);

                return parent;
            }

            private static void Attach(CssBox box, CssBox parent) => box.ParentBox = parent;
        }

        /// <summary>What of an inline element's <paramref name="style"/> is left to the block box around the blocks in it: all but its edges, its background and its size.</summary>
        internal static ComputedStyle StyleAroundBlocks(ComputedStyle style)
        {
            var initial = ComputedStyle.Default;
            return style with
            {
                Border = initial.Border with
                {
                    OutlineColor = style.Border.OutlineColor,
                    OutlineStyle = style.Border.OutlineStyle,
                    OutlineWidth = style.Border.OutlineWidth,
                    OutlineOffset = style.Border.OutlineOffset
                },
                Background = initial.Background with
                {
                    ImageRendering = style.Background.ImageRendering,
                    ImageOrientation = style.Background.ImageOrientation,
                    ImageResolution = style.Background.ImageResolution,
                    ColorScheme = style.Background.ColorScheme
                },
                BoxModel = initial.BoxModel with
                {
                    Top = style.BoxModel.Top,
                    Right = style.BoxModel.Right,
                    Bottom = style.BoxModel.Bottom,
                    Left = style.BoxModel.Left
                },
                MultiColumn = initial.MultiColumn,
                DisplayPositioning = style.DisplayPositioning with
                {
                    OverflowX = initial.DisplayPositioning.OverflowX,
                    OverflowY = initial.DisplayPositioning.OverflowY
                }
            };
        }

        /// <summary>An inline element that holds a block, and the boxes it is broken into.</summary>
        private sealed class BrokenInline(CssBox source, BrokenInline? parent)
        {
            private readonly CssBox _source = source;

            // The style before any edge is taken off: the element's own box is the first of the pieces, and every later one starts from what the element computed to.
            private readonly ComputedStyle _style = source.ComputedStyle;

            private CssBox? _unused = source;

            private CssBox? _leading;

            public BrokenInline? Parent { get; } = parent;

            /// <summary>The piece in the line at the place reached.</summary>
            public CssBox? Piece { get; set; }

            /// <summary>The block box around the blocks at the place reached.</summary>
            public CssBox? BlockRun { get; set; }

            /// <summary>Whether the inline has a piece or a block behind it, and so its start edge.</summary>
            public bool HasBegun { get; private set; }

            private bool IsCloned => _source.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone;

            public CssBox MakePiece(CssBox parentBox)
            {
                var piece = TakeBox(parentBox);

                if (HasBegun)
                {
                    piece.SplitInlineLeading = _leading;
                    if (!IsCloned) RemoveEdge(piece, atStart: true);
                }

                HasBegun = true;
                return piece;
            }

            /// <summary>
            /// The block box the element leaves around a run of blocks: a box of the element that draws nothing and takes no room of its own, since the margins, borders, padding and
            /// background of an inline are those of its pieces in the lines. What moves, fades or underlines the inline does so to the blocks in it too (CSS 2.1 §9.2.1.1, §16.3.1).
            /// </summary>
            public CssBox MakeBlockRun(CssBox parentBox)
            {
                var isFirst = _unused is not null;
                var run = TakeBox(parentBox);

                run.AdoptComputedStyle(StyleAroundBlocks(run.ComputedStyle));

                // A break the element asks for falls once, before its first box.
                if (!isFirst) run.AdoptComputedStyle(run.ComputedStyle with { Break = ComputedStyle.Default.Break with { BoxDecorationBreak = run.ComputedStyle.Break.BoxDecorationBreak } });

                run.HoldsTheBlocksOfAnInline = true;
                run.IsInlineBoxSplitByBlock = true;
                run.SetGeneratedDisplay(CssProperty<DisplayMode>.FromValue(Keywords.Block, DisplayMode.Block));
                HasBegun = true;
                return run;
            }

            /// <summary>A block follows: the piece in the line before it has no end edge, and the next one will be a new box.</summary>
            public void EndPieceBeforeBlock(CssBox? lines)
            {
                _leading ??= Piece ?? lines;
                if (Piece is not null && !IsCloned) RemoveEdge(Piece, atStart: false);

                Piece = null;
                HasBegun = true;
            }

            public bool HasEdge(bool atStart) => HasEdgeAt(_style, SideOf(atStart));

            private PhysicalSide SideOf(bool atStart) => atStart
                ? LogicalPropertyResolver.InlineStart(_source.WritingMode.Value, _source.Direction.Value)
                : LogicalPropertyResolver.InlineEnd(_source.WritingMode.Value, _source.Direction.Value);

            /// <summary>
            /// The next box of the element. Its own box comes first, and with it what there is only once for an element (its bookmark, its counters, the strings it sets); the others
            /// have its style without those.
            /// </summary>
            private CssBox TakeBox(CssBox parentBox)
            {
                if (_unused is { } own)
                {
                    _unused = null;
                    own.ParentBox = parentBox;
                    return own;
                }

                var box = CssBox.CreateBox(parentBox, _source.HtmlTag);
                box.InheritStyle(_source, true);
                box.AdoptComputedStyle(_style with { GeneratedContent = box.ComputedStyle.GeneratedContent });
                return box;
            }

            private void RemoveEdge(CssBox box, bool atStart) => RemoveEdge(box, SideOf(atStart));

            private static void RemoveEdge(CssBox box, PhysicalSide side)
            {
                var none = ComputedStyle.Default;
                switch (side)
                {
                    case PhysicalSide.Left:
                        box.MarginLeft = none.BoxModel.MarginLeft;
                        box.PaddingLeft = none.BoxModel.PaddingLeft;
                        box.BorderLeftWidth = none.Border.BorderLeftWidth;
                        box.BorderLeftStyle = none.Border.BorderLeftStyle;
                        box.BorderTopLeftRadius = none.Border.BorderTopLeftRadius;
                        box.BorderBottomLeftRadius = none.Border.BorderBottomLeftRadius;
                        break;
                    case PhysicalSide.Right:
                        box.MarginRight = none.BoxModel.MarginRight;
                        box.PaddingRight = none.BoxModel.PaddingRight;
                        box.BorderRightWidth = none.Border.BorderRightWidth;
                        box.BorderRightStyle = none.Border.BorderRightStyle;
                        box.BorderTopRightRadius = none.Border.BorderTopRightRadius;
                        box.BorderBottomRightRadius = none.Border.BorderBottomRightRadius;
                        break;
                    case PhysicalSide.Top:
                        box.MarginTop = none.BoxModel.MarginTop;
                        box.PaddingTop = none.BoxModel.PaddingTop;
                        box.BorderTopWidth = none.Border.BorderTopWidth;
                        box.BorderTopStyle = none.Border.BorderTopStyle;
                        box.BorderTopLeftRadius = none.Border.BorderTopLeftRadius;
                        box.BorderTopRightRadius = none.Border.BorderTopRightRadius;
                        break;
                    default:
                        box.MarginBottom = none.BoxModel.MarginBottom;
                        box.PaddingBottom = none.BoxModel.PaddingBottom;
                        box.BorderBottomWidth = none.Border.BorderBottomWidth;
                        box.BorderBottomStyle = none.Border.BorderBottomStyle;
                        box.BorderBottomLeftRadius = none.Border.BorderBottomLeftRadius;
                        box.BorderBottomRightRadius = none.Border.BorderBottomRightRadius;
                        break;
                }
            }
        }
    }
}
