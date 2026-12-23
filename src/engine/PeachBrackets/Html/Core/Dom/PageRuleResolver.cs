using PeachDrawing.Core;
using PeachBrackets.Css;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Parse;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// The single implementation of the <c>@page</c> rule cascade (which rules apply to a given page,
    /// in what precedence order) shared by paint-time consumers (<c>PdfGenerator</c>'s margin-box and
    /// page-style selection) and layout-time geometry (<c>PageGeometryTable</c>'s per-page margin
    /// resolution). The cascade itself is a pure function of the page number and the active named
    /// page; the two <c>ActiveNameAt*</c> helpers are the two documented attribution policies for
    /// deriving that name from the registered <see cref="NamedPageElement"/>s.
    /// </summary>
    internal static class PageRuleResolver
    {
        /// <summary>
        /// The named page in effect for a page judged by its END: the CSS <c>page</c> property
        /// propagates forward through the normal flow until a later element sets a different one — so
        /// the name in effect is whichever assignment most recently took effect at or before this
        /// page's end (the highest Y still &lt; <paramref name="pageY"/> + <paramref name="pageHeight"/>),
        /// not just an assignment whose own Y falls inside this page's range. Used by the paint-time
        /// margin-box/page-style selection, preserving the established mid-page-switch semantics. The
        /// epsilon guards against an element's Y and the page boundary being computed via independent
        /// accumulation paths that differ by floating-point noise.
        /// </summary>
        internal static string? ActiveNameAtPageEnd(
            IReadOnlyList<NamedPageElement> namedPageElements, double pageY, double pageHeight)
        {
            return namedPageElements
                .Where(e => e.Y < pageY + pageHeight - HtmlContainerInt.PageBoundaryEpsilon)
                .OrderByDescending(e => e.Y)
                .Select(e => e.Name)
                .FirstOrDefault();
        }

        /// <summary>
        /// The named page in effect at a slot's START: the most recent assignment strictly before
        /// <paramref name="slotTop"/> (with the boundary epsilon, so an element registered exactly at
        /// the slot top counts as this slot's name). Used by the per-page geometry computation, where
        /// a slot's band height must not depend on registrations *inside* the slot — legal because a
        /// box whose explicit <c>page</c> differs from the active name always forces a break onto a
        /// fresh page (see <c>CssBox.PerformLayoutImp</c>'s named-page forced break), and its
        /// registration Y is snapped to that page's slot top (<c>CssBox.NamedPageRegistrationY</c> —
        /// the box itself sits its preserved post-break margin below the top); a name can therefore
        /// never genuinely change mid-slot.
        /// </summary>
        internal static string? ActiveNameAtSlotStart(
            IReadOnlyList<NamedPageElement> namedPageElements, double slotTop)
        {
            return namedPageElements
                .Where(e => e.Y < slotTop + HtmlContainerInt.PageBoundaryEpsilon)
                .OrderByDescending(e => e.Y)
                .Select(e => e.Name)
                .FirstOrDefault();
        }

        /// <summary>
        /// The declarations that apply to a page, from the weakest to the strongest. <c>@page</c> rules cascade as style rules do (css-page-3 §4.4), so what decides first is
        /// whose sheet a declaration is in and whether it is important (CSS Cascade 4 §6.1): the normal ones of the sheets the document starts from, the document's own normal
        /// ones, its own important ones, and the important ones of the sheets it starts from. Then the specificity of the rule's selector decides, then its place in the sheets.
        /// </summary>
        /// <param name="rules">the rules, in the order of the sheets</param>
        /// <param name="pageNumber">the number of the page, from one</param>
        /// <param name="activeNamedPage">the named page in effect on it</param>
        /// <param name="isBlank">whether a directional break put the page in</param>
        /// <param name="hostRuleCount">how many of the rules, from the first, are of the sheets the document starts from (<see cref="HtmlContainerInt.HostPageRuleCount"/>)</param>
        internal static List<PageRuleStep> CascadeOf(IReadOnlyList<PageRule> rules, int pageNumber, string? activeNamedPage, bool isBlank = false, int hostRuleCount = 0) =>
            InCascadeOrder(rules, hostRuleCount, rule => SpecificityOn(rule, pageNumber, activeNamedPage, isBlank));

        /// <summary>The declarations of the rules without a selector alone, from the weakest to the strongest: what every page has unless a rule for it says otherwise.</summary>
        internal static List<PageRuleStep> CascadeOfEveryPage(IReadOnlyList<PageRule> rules, int hostRuleCount = 0) =>
            InCascadeOrder(rules, hostRuleCount, rule => rule.Selector is null ? 0 : null);

        /// <summary>
        /// Resolves the effective set of margin-box declarations (<c>@top-left</c>, <c>@bottom-right</c>, etc.) for the given page: every box any applicable rule names, with
        /// the strongest declaration of each property. The rules of css4.pub's dictionary give a page its running headers through a rule for the page name and its page number
        /// through one for the name and the side; both sets of boxes belong to the page.
        /// </summary>
        internal static IReadOnlyList<MarginStyleRule> SelectApplicableMarginRules(
            IReadOnlyList<PageRule> rules, int pageNumber, string? activeNamedPage, bool isBlank = false, int hostRuleCount = 0) =>
            MarginRulesOf(CascadeOf(rules, pageNumber, activeNamedPage, isBlank, hostRuleCount));

        /// <summary>The margin boxes the rules of <paramref name="cascade"/> name, in the order they are first named, each with its strongest declarations.</summary>
        internal static IReadOnlyList<MarginStyleRule> MarginRulesOf(List<PageRuleStep> cascade)
        {
            var merged = new Dictionary<string, MarginStyleRule>(StringComparer.OrdinalIgnoreCase);

            foreach (var (rule, important) in cascade)
            {
                foreach (var margin in rule.Margins)
                {
                    var name = margin.Selector?.Text?.Trim().ToLowerInvariant();
                    if (string.IsNullOrEmpty(name)) continue;

                    if (!merged.TryGetValue(name, out var mergedRule))
                    {
                        mergedRule = new MarginStyleRule(margin.Parser) { Selector = margin.Selector };
                        merged[name] = mergedRule;
                    }

                    MergeDeclarationsInto(mergedRule.Style, margin.Style, important);
                }
            }

            return [.. merged.Values];
        }

        /// <summary>
        /// Resolves the style of the page context for the given page: the strongest declaration of each property the applicable <c>@page</c> rules declare themselves, outside
        /// any margin box. The page's margins, its <c>size</c>, its border and its background are read from it, and the margin boxes inherit from it (see
        /// <c>MarginBoxRenderer.Render</c>'s <c>pageStyle</c> parameter). Null when no rule applies.
        /// </summary>
        internal static StyleDeclaration? SelectApplicablePageStyle(
            IReadOnlyList<PageRule> rules, int pageNumber, string? activeNamedPage, bool isBlank = false, int hostRuleCount = 0) =>
            StyleOf(CascadeOf(rules, pageNumber, activeNamedPage, isBlank, hostRuleCount));

        /// <summary>The strongest declaration of each property the rules of <paramref name="cascade"/> declare themselves; null when it has no rule.</summary>
        internal static StyleDeclaration? StyleOf(List<PageRuleStep> cascade)
        {
            StyleDeclaration? merged = null;

            foreach (var (rule, important) in cascade)
            {
                if (rule.Style is null) continue;

                merged ??= new StyleDeclaration(rule.Parser);
                MergeDeclarationsInto(merged, rule.Style, important);
            }

            return merged;
        }

        /// <summary>
        /// Resolves the four margins of a page from its style (<see cref="SelectApplicablePageStyle"/>), in true PDF points, falling back
        /// per side to the base margins for a side the style doesn't declare (or declares with a value
        /// the page-geometry layer can't resolve: viewport-relative/ch units, or any relative unit
        /// when no <paramref name="context"/> was captured).
        /// </summary>
        internal static (double L, double T, double R, double B) ResolvePageMargins(
            StyleDeclaration? style, double baseL, double baseT, double baseR, double baseB,
            PageLengthContext? context = null, double scale = 1)
        {
            if (style is not { } s) return (baseL, baseT, baseR, baseB);

            // An em of the page context is one of its own font-size when it has one (css-page-3 §7.1 / issue #162); otherwise keep the captured
            // context, whose EmPt already carries the base @page font (or the root font). rem and 100% are unaffected.
            var ctx = context;
            if (context is { } c0 && s.FontSize.Length > 0)
                ctx = c0 with { EmPt = MarginBoxRenderer.ResolveFontSizePt(s.FontSize) };

            return (
                Resolve(s.MarginLeft)   ?? baseL,
                Resolve(s.MarginTop, vertical: true) ?? baseT,
                Resolve(s.MarginRight)  ?? baseR,
                Resolve(s.MarginBottom, vertical: true) ?? baseB
            );

            // css-page-3 §6: top/bottom percentages resolve against the page height (issue #1931). What the style declares is scaled with the page
            // (the base margins arrive scaled already).
            double? Resolve(string value, bool vertical = false) => (ctx is { } c
                ? DomParser.ParseLengthToPdfPoints(value, vertical ? c.ForVertical() : c)
                : DomParser.ParseLengthToPdfPoints(value)) * scale;
        }

        /// <summary>
        /// Resolves the physical sheet size of a page from its style (<see cref="SelectApplicablePageStyle"/>), in true PDF points, falling back to
        /// <paramref name="baseSizePt"/> when the style declares no <c>size</c>, or declares one that
        /// can't be resolved here (percentages/viewport units have no sheet-relative basis, css-page-3
        /// §7.1) - <see cref="DomParser.ParsePageSizeToPdfPoints"/> already returns null for exactly
        /// those cases. A bare orientation keyword rotates <paramref name="baseSizePt"/> itself (see
        /// that method), so a named/pseudo rule's <c>size: landscape</c> rotates whichever size the
        /// page would otherwise fall back to - the same base-vs-per-page relationship
        /// <see cref="ResolvePageMargins"/> already has with its own base-margin parameters, just for
        /// one property instead of four.
        /// </summary>
        internal static Size ResolvePageSize(StyleDeclaration? style, Size baseSizePt, PageLengthContext? context = null, double scale = 1)
        {
            if (style?.Size is not { Length: > 0 } sizeValue) return baseSizePt;

            // The em/ex basis is the page's own font-size, as in ResolvePageMargins (css-page-3 §7.1 / issue #162).
            var ctx = context;
            if (context is { } c0 && style.FontSize.Length > 0)
                ctx = c0 with { EmPt = MarginBoxRenderer.ResolveFontSizePt(style.FontSize) };

            // A page scale multiplies what the style declares; the base size arrives scaled, so an orientation keyword rotates it as it is.
            if (ctx is not { } c) return baseSizePt;
            if (scale == 1) return DomParser.ParsePageSizeToPdfPoints(sizeValue, c, baseSizePt) ?? baseSizePt;
            var unscaledBase = new Size(baseSizePt.Width / scale, baseSizePt.Height / scale);
            return DomParser.ParsePageSizeToPdfPoints(sizeValue, c, unscaledBase) is { } parsed ? new Size(parsed.Width * scale, parsed.Height * scale) : baseSizePt;
        }

        /// <summary>
        /// Resolves the page box's own border widths and padding, in true PDF points (css-page-3 §3:
        /// "the page box has an area for content ... and surrounding margins, and optionally a border
        /// and padding area between them, exactly as for a normal box" - closing issue #1147, the
        /// border/padding counterpart of <see cref="ResolvePageMargins"/>/<see cref="ResolvePageSize"/>).
        /// <paramref name="style"/> is the page's style (<see cref="SelectApplicablePageStyle"/>), as for those two. Reuses <see cref="MarginBoxRenderer.BorderExtent(StyleDeclaration,StyleDeclaration,double,bool)"/>/
        /// <see cref="MarginBoxRenderer.PaddingExtent(StyleDeclaration,StyleDeclaration,double,double,bool)"/>
        /// directly (border-width never accepts a percentage; padding does) rather than re-deriving the
        /// same box-model parsing a second time.
        /// <para>
        /// Percentage basis: css-page-3 has no page-box-specific wording for its own padding, but its
        /// §6 (written for page-<em>margin</em>-box properties) resolves "the width of the containing
        /// block" for left/right and "the height" for top/bottom - the most direct reading available
        /// resolves a page box's own horizontal padding against <paramref name="sheetWidthPt"/> and a
        /// vertical one against <paramref name="sheetHeightPt"/>, i.e. the page box's own overall
        /// dimensions (there is no other candidate containing block for the page box itself).
        /// </para>
        /// </summary>
        internal static PageBorderPaddingPt ResolvePageBorderAndPadding(
            StyleDeclaration? style, double sheetWidthPt, double sheetHeightPt, double remPt, double scale = 1)
        {
            if (style is null) return default;

            // The sheet arrives scaled (and so does the page box); what the rule declares is measured as for the unscaled page and scaled after.
            if (scale != 1)
            {
                var unscaled = ResolvePageBorderAndPadding(style, sheetWidthPt / scale, sheetHeightPt / scale, remPt);
                return new PageBorderPaddingPt(
                    unscaled.BorderLeftPt * scale, unscaled.BorderTopPt * scale, unscaled.BorderRightPt * scale, unscaled.BorderBottomPt * scale,
                    unscaled.PaddingLeftPt * scale, unscaled.PaddingTopPt * scale, unscaled.PaddingRightPt * scale, unscaled.PaddingBottomPt * scale);
            }

            var (borderLeft, borderRight) = MarginBoxRenderer.BorderExtent(style, null, remPt, horizontal: true);
            var (borderTop, borderBottom) = MarginBoxRenderer.BorderExtent(style, null, remPt, horizontal: false);
            var (paddingLeft, paddingRight) = MarginBoxRenderer.PaddingExtent(style, null, remPt, sheetWidthPt, horizontal: true);
            var (paddingTop, paddingBottom) = MarginBoxRenderer.PaddingExtent(style, null, remPt, sheetHeightPt, horizontal: false);

            return new PageBorderPaddingPt(
                borderLeft, borderTop, borderRight, borderBottom,
                paddingLeft, paddingTop, paddingRight, paddingBottom);
        }

        /// <summary>Puts the normal or the important declarations of <paramref name="source"/> into <paramref name="target"/>, over those of the same properties it has.</summary>
        private static void MergeDeclarationsInto(StyleDeclaration target, StyleDeclaration source, bool important)
        {
            foreach (var property in source)
            {
                if (property.IsImportant == important) target.SetProperty(property);
            }
        }

        private static List<PageRuleStep> InCascadeOrder(IReadOnlyList<PageRule> rules, int hostRuleCount, Func<PageRule, int?> specificityOf)
        {
            var host = Applicable(0, hostRuleCount);
            var own = Applicable(hostRuleCount, rules.Count);

            return
            [
                .. host.Select(rule => new PageRuleStep(rule, Important: false)), .. own.Select(rule => new PageRuleStep(rule, Important: false)),
                .. own.Select(rule => new PageRuleStep(rule, Important: true)), .. host.Select(rule => new PageRuleStep(rule, Important: true)),
            ];

            // OrderBy is stable, so of two rules that are as specific as each other the later one stays the stronger.
            List<PageRule> Applicable(int from, int to)
            {
                var applicable = new List<(PageRule Rule, int Specificity)>();
                for (var i = from; i < to; i++)
                {
                    if (specificityOf(rules[i]) is { } specificity) applicable.Add((rules[i], specificity));
                }

                return [.. applicable.OrderBy(match => match.Specificity).Select(match => match.Rule)];
            }
        }

        /// <summary>
        /// The specificity of the most specific selector of <paramref name="rule"/> that matches the page, null when none does. css-page-3 §4.4 compares a page name first,
        /// then <c>:first</c> or <c>:blank</c>, then <c>:left</c> or <c>:right</c>; a rule without a selector applies to every page and is the least specific.
        /// </summary>
        private static int? SpecificityOn(PageRule rule, int pageNumber, string? activeNamedPage, bool isBlank)
        {
            const int side = 1;
            const int kind = 2;
            const int name = 4;

            if ((rule.Selector as PageSelector)?.Entries is not { Count: > 0 } entries) return 0;

            int? specificity = null;
            foreach (var entry in entries)
            {
                // Page names are case-sensitive CSS custom-idents; pseudo-class keywords are matched case-insensitively.
                if (entry.Name is not null && entry.Name != activeNamedPage) continue;

                // ":blank" (css-page-3 §5.1) matches only a page a directional break inserted (isBlank), never one that merely has nothing on it.
                var (matches, pseudo) = entry.Pseudo?.ToLowerInvariant() switch
                {
                    null => (true, 0),
                    "left" => (!IsRightPage(pageNumber), side),
                    "right" => (IsRightPage(pageNumber), side),
                    "first" => (pageNumber == 1, kind),
                    "blank" => (isBlank, kind),
                    _ => (false, 0),
                };

                if (matches) specificity = Math.Max(specificity ?? 0, (entry.Name is null ? 0 : name) + pseudo);
            }

            return specificity;
        }

        /// <summary>
        /// Whether 1-based <paramref name="pageNumber"/> is a right-hand page. In a left-to-right page
        /// progression the first page is a right page, so odd page numbers are right pages.
        /// </summary>
        /// <remarks>
        /// The single home for the page-parity rule: <c>@page :left</c>/<c>:right</c> selection above and
        /// css-break-3 §3.1's directional forced breaks
        /// (<see cref="Fragmentation.BreakValues.SlotIsOn"/>) both resolve through it, so the pages a
        /// <c>break-before: right</c> targets are by construction the pages <c>@page :right</c> styles.
        /// </remarks>
        internal static bool IsRightPage(int pageNumber) => pageNumber % 2 != 0;
    }

    /// <summary>The declarations of an <c>@page</c> rule that take their place in the cascade together: its normal ones or its important ones.</summary>
    internal readonly record struct PageRuleStep(PageRule Rule, bool Important)
    {
        /// <summary>The value the rule itself declares for <paramref name="property"/> with this importance, null when it declares none.</summary>
        internal string? ValueOf(string property) =>
            Rule.Style?.GetProperty(property) is { } declaration && declaration.IsImportant == Important ? declaration.Value : null;
    }

    /// <summary>
    /// The page box's own resolved border widths and padding, in true PDF points - the return type of
    /// <see cref="PageRuleResolver.ResolvePageBorderAndPadding"/>, consumed by
    /// <see cref="PageGeometryTable"/> to shrink a slot's content band and by <c>PdfGenerator</c> to
    /// paint the page border and resolve <c>background-origin</c>/<c>-clip</c> (issue #1147). The
    /// default value (all-zero) is exactly the pre-#1147 behavior - a page box with no border or padding
    /// of its own.
    /// </summary>
    internal readonly record struct PageBorderPaddingPt(
        double BorderLeftPt, double BorderTopPt, double BorderRightPt, double BorderBottomPt,
        double PaddingLeftPt, double PaddingTopPt, double PaddingRightPt, double PaddingBottomPt);
}
