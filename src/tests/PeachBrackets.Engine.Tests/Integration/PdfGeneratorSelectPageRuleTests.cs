using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Entities;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Direct unit tests for <see cref="PageRuleResolver.CascadeOf"/> — the pure function that says which parsed
    /// <c>@page</c> rules (base / named / pseudo-selector) apply to a given PDF page, and which of them is the strongest.
    /// Exercised directly (rather than through full HTML→PDF generation + rendered-text extraction)
    /// because PeachPDF embeds subsetted fonts, so a decoded PDF content stream's <c>Tj</c> operands are
    /// typically glyph indices, not literal ASCII text — asserting on them would be exactly the kind of
    /// hollow "passing test" CLAUDE.md's testing conventions warn against. These tests are the direct
    /// regression coverage for two real bugs: named-page elements used to always register at Y=0 (see
    /// CssBox.PerformLayoutImp), and named-page matching used to be broken by asymmetric case-lowering.
    /// </summary>
    public class PdfGeneratorSelectPageRuleTests
    {
        [Fact]
        public void BaseRule_WinsWhenNothingElseMatches()
        {
            var rules = ParsePageRules("@page { margin: 10mm; }");

            var result = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Same(rules[0], result);
        }

        // css-page-3 §5.1: :blank ranks with :first, above :left/:right, and matches only a page a
        // directional break inserted.
        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void Blank_OutranksLeft_OnlyOnAnInsertedPage(bool isBlank, int expectedRule)
        {
            var rules = ParsePageRules("@page :left { margin: 1mm; } @page :blank { margin: 2mm; }");

            var result = SelectPageRule(rules, pageNumber: 2, [], pageY: 0, pageHeight: 800, isBlank);

            Assert.Same(rules[expectedRule], result);
        }

        [Fact]
        public void NoRules_ReturnsNull()
        {
            var result = SelectPageRule([], pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Null(result);
        }

        [Fact]
        public void NamedRule_SelectedWhenElementYFallsOnThisPage()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter { margin: 20mm; }
                """);
            var namedRule = rules[1];
            var elements = new List<NamedPageElement> { new("chapter", 850) }; // belongs to page 2 of [0,800),[800,1600)

            var result = SelectPageRule(rules, pageNumber: 2, elements, pageY: 800, pageHeight: 800);

            Assert.Same(namedRule, result);
        }

        [Fact]
        public void NamedRule_NotSelectedWhenElementYFallsOnADifferentPage()
        {
            // Regression for the primary bug: before the fix, every named-page element registered at
            // Y=0 regardless of its true position, making it indistinguishable from "on page 1." A
            // same-named element whose Y clearly belongs to a later page must not leak its rule onto
            // an earlier page it was never actually on.
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter { margin: 20mm; }
                """);
            var baseRule = rules[0];
            var elements = new List<NamedPageElement> { new("chapter", 850) }; // belongs to page 2

            var result = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);

            Assert.Same(baseRule, result);
        }

        [Fact]
        public void NamedRule_MatchingIsCaseSensitive()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page Chapter { margin: 20mm; }
                """);
            var baseRule = rules[0];
            var elements = new List<NamedPageElement> { new("chapter", 0) }; // lowercase; rule is "Chapter"

            var result = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);

            Assert.Same(baseRule, result);
        }

        [Fact]
        public void NamedRule_MatchingSameCase_Matches()
        {
            // Regression for the secondary bug: SelectPageRule used to lowercase only the @page rule's
            // selector before comparing it against the case-preserved element name, so even an
            // identically-cased pair ("Chapter" / "Chapter") failed to match.
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page Chapter { margin: 20mm; }
                """);
            var namedRule = rules[1];
            var elements = new List<NamedPageElement> { new("Chapter", 0) };

            var result = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);

            Assert.Same(namedRule, result);
        }

        [Fact]
        public void NamedRule_CommaSeparatedList_MatchesAnyListedName()
        {
            // Regression for a related parser bug found alongside the primary one: "@page <ident>"
            // used to fail to parse at all (CreatePageSelector only handled the leading-colon
            // pseudo-class case, silently dropping the whole rule for a bare identifier) - discovered
            // because css4.pub's real dictionary CSS groups 8 chapter names onto one shared rule via
            // exactly this comma-separated form: "@page chapter1, chapter2, ..., chapter8 { ... }".
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter1, chapter2, chapter3 { margin: 20mm; }
                """);
            var namedRule = rules[1];

            foreach (var name in new[] { "chapter1", "chapter2", "chapter3" })
            {
                var elements = new List<NamedPageElement> { new(name, 0) };
                var result = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);
                Assert.Same(namedRule, result);
            }
        }

        [Fact]
        public void NamedRule_CommaSeparatedList_DoesNotMatchUnlistedName()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter1, chapter2 { margin: 20mm; }
                """);
            var baseRule = rules[0];
            var elements = new List<NamedPageElement> { new("chapter9", 0) };

            var result = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);

            Assert.Same(baseRule, result);
        }

        [Fact]
        public void NamedPage_CarriesForwardOntoLaterPagesWithNoNewPageNameElement()
        {
            // Regression: the CSS "page" property propagates forward through the normal flow until a
            // later element sets a different one - it isn't a one-page-only tag. A multi-page chapter
            // whose heading (the only element carrying page: chapter2) lands on page 2 must still use
            // the "chapter2" rule on page 3, 4, etc., even though no element with that name is
            // registered there specifically. This is exactly the shape of css4.pub's real dictionary,
            // where a single letter's chapter can span many pages after its one <header> element.
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter2 { margin: 20mm; }
                """);
            var namedRule = rules[1];
            // chapter2's heading starts on page 2 ([800,1600)); nothing else registers on page 3.
            var elements = new List<NamedPageElement> { new("chapter2", 850) };

            var page3Result = SelectPageRule(rules, pageNumber: 3, elements, pageY: 1600, pageHeight: 800);

            Assert.Same(namedRule, page3Result);
        }

        [Fact]
        public void NamedPage_SwitchesOnceANewerPageNameElementAppears()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter2 { margin: 20mm; }
                @page chapter3 { margin: 30mm; }
                """);
            var chapter2Rule = rules[1];
            var chapter3Rule = rules[2];
            var elements = new List<NamedPageElement> { new("chapter2", 100), new("chapter3", 2200) };

            // Page 3 ([1600,2400)) is still within chapter2's span (chapter3 starts later, at Y=2200,
            // which does fall inside this page - so by this page's end chapter3 is already active).
            var page3Result = SelectPageRule(rules, pageNumber: 3, elements, pageY: 1600, pageHeight: 800);
            Assert.Same(chapter3Rule, page3Result);

            // Page 2 ([800,1600)) is entirely before chapter3 starts, so chapter2 is still active there.
            var page2Result = SelectPageRule(rules, pageNumber: 2, elements, pageY: 800, pageHeight: 800);
            Assert.Same(chapter2Rule, page2Result);
        }

        [Fact]
        public void FirstPseudoSelector_OutranksBaseAndSideRule()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :first { margin: 30mm; }
                @page :right { margin: 20mm; }
                """);
            var firstRule = rules[1];

            var result = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Same(firstRule, result);
        }

        [Fact]
        public void FirstPseudoSelector_OnlyAppliesToPageOne()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :first { margin: 30mm; }
                """);
            var baseRule = rules[0];

            var result = SelectPageRule(rules, pageNumber: 2, [], pageY: 800, pageHeight: 800);

            Assert.Same(baseRule, result);
        }

        [Fact]
        public void UnrecognizedPseudoClass_NeverMatches_BaseRuleApplies()
        {
            // ":blank" matches only a page a directional break put in, so an ordinary page has the base rule
            // as its only applicable one.
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :blank { margin: 30mm; }
                """);
            var baseRule = rules[0];
            Assert.Equal(2, rules.Count);

            var result = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Same(baseRule, result);
        }

        // ─── Compound name:pseudo selectors ─────────────────────────────────────
        // Regression coverage for a parser bug found alongside the primary Y-timing one: "@page
        // chapter1:left { ... }" used to fail to parse at all (CreatePageSelector stopped consuming
        // tokens at the first non-comma token after an ident), silently dropping the entire rule -
        // discovered because css4.pub's real dictionary CSS uses exactly this compound form for page
        // numbers ("@page chapter1:left, ..., chapter8:left { @bottom-left { content: counter(page) } }").

        [Fact]
        public void CompoundSelector_MatchesOnlyWhenBothNameAndPseudoMatch()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter1:left { margin: 20mm; }
                """);
            var baseRule = rules[0];
            var compoundRule = rules[1];
            var elements = new List<NamedPageElement> { new("chapter1", 0) };

            // Name matches, page is left (even) -> compound rule applies.
            Assert.Same(compoundRule,
                SelectPageRule(rules, pageNumber: 2, elements, pageY: 800, pageHeight: 800));

            // Name matches but page is right (odd) -> pseudo half fails, base rule applies.
            Assert.Same(baseRule,
                SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800));

            // Page is left but the active name is different -> name half fails, base rule applies.
            var otherElements = new List<NamedPageElement> { new("chapter2", 0) };
            Assert.Same(baseRule,
                SelectPageRule(rules, pageNumber: 2, otherElements, pageY: 800, pageHeight: 800));
        }

        [Fact]
        public void CompoundSelector_CommaSeparatedList_EachEntryIndependentlyValid()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter1:left, chapter2:left { margin: 20mm; }
                """);
            var compoundRule = rules[1];
            var elements = new List<NamedPageElement> { new("chapter2", 0) };

            var result = SelectPageRule(rules, pageNumber: 2, elements, pageY: 800, pageHeight: 800);

            Assert.Same(compoundRule, result);
        }

        [Fact]
        public void CompoundSelector_OutranksPseudoAloneRegardlessOfOrder()
        {
            // Specificity, not source order: a compound "chapter1:left" (name+pseudo) must beat a bare
            // ":left" whichever one is declared first.
            var elements = new List<NamedPageElement> { new("chapter1", 0) };

            var compoundFirst = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter1:left { margin: 20mm; }
                @page :left { margin: 30mm; }
                """);
            Assert.Same(compoundFirst[1],
                SelectPageRule(compoundFirst, pageNumber: 2, elements, pageY: 800, pageHeight: 800));

            var pseudoFirst = ParsePageRules("""
                @page { margin: 10mm; }
                @page :left { margin: 30mm; }
                @page chapter1:left { margin: 20mm; }
                """);
            Assert.Same(pseudoFirst[2],
                SelectPageRule(pseudoFirst, pageNumber: 2, elements, pageY: 800, pageHeight: 800));
        }

        [Fact]
        public void PlainNamedRule_StillOutranksPseudoAlone_AsBefore()
        {
            // Behavior change from pure source-order: a plain named rule (specificity 2) now outranks a
            // bare :left/:right pseudo-class rule (specificity 1) regardless of which is declared later.
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var namedFirst = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter { margin: 20mm; }
                @page :left { margin: 30mm; }
                """);
            Assert.Same(namedFirst[1],
                SelectPageRule(namedFirst, pageNumber: 2, elements, pageY: 0, pageHeight: 800));

            var pseudoFirst = ParsePageRules("""
                @page { margin: 10mm; }
                @page :left { margin: 30mm; }
                @page chapter { margin: 20mm; }
                """);
            Assert.Same(pseudoFirst[2],
                SelectPageRule(pseudoFirst, pageNumber: 2, elements, pageY: 0, pageHeight: 800));
        }

        [Fact]
        public void PageName_OutranksFirstPseudoSelector_RegardlessOfOrder()
        {
            // css-page-3 §4.4: the specificity of a page selector is (f, g, h), compared in that order, where f counts the page name
            // and g :first and :blank - its own example has "@page artsy" (1,0,0) win over "@page :first" (0,1,0), and Chromium does the
            // same. This engine used to let :first win unconditionally, which lost the margins of a named first page.
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page chapter { margin: 20mm; }
                @page :first { margin: 30mm; }
                """);
            Assert.Same(rules[1],
                SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800));

            var reordered = ParsePageRules("""
                @page { margin: 10mm; }
                @page :first { margin: 30mm; }
                @page chapter { margin: 20mm; }
                """);
            Assert.Same(reordered[2],
                SelectPageRule(reordered, pageNumber: 1, elements, pageY: 0, pageHeight: 800));
        }

        [Fact]
        public void SelectorList_CountsAsItsMostSpecificMatchingEntry()
        {
            // A rule written for a list of pages is as specific on a page as the selector that matches it there, and takes part once.
            var elements = new List<NamedPageElement> { new("chapter", 0) };
            var rules = ParsePageRules("""
                @page :left, chapter:left { margin: 20mm; }
                @page chapter { margin: 30mm; }
                @page :left { margin: 40mm; }
                """);

            Assert.Same(rules[0], SelectPageRule(rules, pageNumber: 2, elements, pageY: 0, pageHeight: 800));
            Assert.Same(rules[2], SelectPageRule(rules, pageNumber: 2, [], pageY: 0, pageHeight: 800));
            Assert.Equal(3, PageRuleResolver.CascadeOf(rules, pageNumber: 2, activeNamedPage: "chapter").Count(step => !step.Important));
        }

        [Fact]
        public void LeftRightPseudoSelectors_AlternateByPageParity()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :left { margin: 20mm; }
                @page :right { margin: 30mm; }
                """);
            var leftRule = rules[1];
            var rightRule = rules[2];

            Assert.Same(rightRule, SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800));
            Assert.Same(leftRule, SelectPageRule(rules, pageNumber: 2, [], pageY: 800, pageHeight: 800));
            Assert.Same(rightRule, SelectPageRule(rules, pageNumber: 3, [], pageY: 1600, pageHeight: 800));
        }

        // ─── SelectApplicableMarginRules: cascade merge across matching rules ───
        // Regression for a bug found while verifying the compound name:pseudo selector fix above against
        // the real css4.pub dictionary page: @page rules cascade per-declaration like any other CSS.
        // Naively rendering only the strongest rule's margin boxes meant a page matching both a low-specificity base named rule (defining
        // @top-left/@top-center/@top-right, e.g. running headers) AND a higher-specificity compound
        // "name:left"/"name:right" rule (defining only @bottom-left/@bottom-right) lost the base rule's
        // headers entirely — confirmed by an actual rasterized re-render of the live dictionary page,
        // where running headers vanished the moment compound selectors started matching.

        [Fact]
        public void SelectApplicableMarginRules_MergesBaseAndCompoundRuleMarginsByName()
        {
            var rules = ParsePageRules("""
                @page chapter { @top-left { content: "Term"; } @top-center { content: "Letter"; } }
                @page chapter:left { @bottom-left { content: counter(page); } }
                """);
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var margins = SelectApplicableMarginRules(rules, pageNumber: 2, elements, pageY: 0, pageHeight: 800);
            var boxNames = margins.Select(m => m.Selector?.Text?.Trim().ToLowerInvariant()).ToList();

            // Both the base rule's headers AND the compound rule's page number must be present together.
            Assert.Contains("top-left", boxNames);
            Assert.Contains("top-center", boxNames);
            Assert.Contains("bottom-left", boxNames);
        }

        [Fact]
        public void SelectApplicableMarginRules_MoreSpecificRuleWinsForTheSameBoxName()
        {
            var rules = ParsePageRules("""
                @page chapter { @top-left { content: "Base"; } }
                @page chapter:left { @top-left { content: "Compound"; } }
                """);
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var margins = SelectApplicableMarginRules(rules, pageNumber: 2, elements, pageY: 0, pageHeight: 800);
            var topLeft = Assert.Single(margins, m => m.Selector?.Text?.Trim().ToLowerInvariant() == "top-left");

            Assert.Equal("\"Compound\"", topLeft.Style.Content);
        }

        [Fact]
        public void SelectApplicableMarginRules_OnlyBaseRuleMatches_ReturnsItsMarginsAlone()
        {
            var rules = ParsePageRules("""
                @page { @top-center { content: "Base only"; } }
                """);

            var margins = SelectApplicableMarginRules(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            var box = Assert.Single(margins);
            Assert.Equal("top-center", box.Selector?.Text?.Trim().ToLowerInvariant());
        }

        [Fact]
        public void SelectApplicableMarginRules_NoRulesMatch_ReturnsEmpty()
        {
            var margins = SelectApplicableMarginRules([], pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Empty(margins);
        }

        [Fact]
        public void SelectApplicableMarginRules_PreservesLessSpecificRulesUnredeclaredProperty()
        {
            // Regression for the per-declaration (not whole-rule) cascade gap: the base rule's @top-left
            // sets both `content` and `font-family`; the more specific compound rule's @top-left only
            // redeclares `content`. Real CSS cascade (and Prince) resolve per-declaration, so the base
            // rule's font-family must survive - whole-rule-wins semantics would have silently dropped it.
            var rules = ParsePageRules("""
                @page chapter { @top-left { content: "Base"; font-family: "Satyr10"; } }
                @page chapter:left { @top-left { content: "Compound"; } }
                """);
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var margins = SelectApplicableMarginRules(rules, pageNumber: 2, elements, pageY: 0, pageHeight: 800);
            var topLeft = Assert.Single(margins, m => m.Selector?.Text?.Trim().ToLowerInvariant() == "top-left");

            Assert.Equal("\"Compound\"", topLeft.Style.Content);
            Assert.Equal("\"Satyr10\"", topLeft.Style.FontFamily);
        }

        [Fact]
        public void SelectApplicablePageStyle_MergesAcrossMatchingRules()
        {
            var rules = ParsePageRules("""
                @page chapter { font-family: "Satyr10"; }
                @page chapter:left { margin: 20mm; }
                """);
            var elements = new List<NamedPageElement> { new("chapter", 0) };

            var style = SelectApplicablePageStyle(rules, pageNumber: 2, elements, pageY: 0, pageHeight: 800);

            Assert.NotNull(style);
            Assert.Equal("\"Satyr10\"", style!.FontFamily);
        }

        [Fact]
        public void SelectApplicablePageStyle_ReturnsNull_WhenNoRuleMatches()
        {
            var style = SelectApplicablePageStyle([], pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Null(style);
        }

        [Fact]
        public void SelectApplicablePageStyle_BackgroundDeclaration_SurvivesTheSameMergeAsMarginSize()
        {
            // background-* isn't a special case in PageRuleResolver - it flows through the same generic
            // per-declaration merge margin/size/font-family already do (issue #1082). A base rule's
            // background-color must survive into a page also matched by a higher-precedence :first rule
            // that only redeclares background-image, exactly like the font-family/margin merge above.
            var rules = ParsePageRules("""
                @page { background-color: #5588ff; }
                @page :first { background-image: url("cover.jpg"); }
                """);

            var style = SelectApplicablePageStyle(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.NotNull(style);
            Assert.Equal("rgb(85, 136, 255)", style!.BackgroundColor);
            Assert.Contains("cover.jpg", style.BackgroundImage);
        }

        [Fact]
        public void SelectApplicablePageStyle_FirstRuleOverridesBackgroundColor_WhenBothDeclareIt()
        {
            var rules = ParsePageRules("""
                @page { background-color: blue; }
                @page :first { background-color: red; }
                """);

            var page1Style = SelectApplicablePageStyle(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);
            var page2Style = SelectApplicablePageStyle(rules, pageNumber: 2, [], pageY: 800, pageHeight: 800);

            Assert.Equal("rgb(255, 0, 0)", page1Style!.BackgroundColor);
            Assert.Equal("rgb(0, 0, 255)", page2Style!.BackgroundColor);
        }

        // ─── ResolvePageMargins: zero-margin overrides (#125) ───────────────────
        // Regression for #125: the CSS-OM serializes every zero length unitless ("0"), and the
        // old hand-rolled length parser returned null for a missing unit, so ResolvePageMargins'
        // per-side `?? base` fallback silently treated `margin: 0` as "unset" — making full-bleed
        // pages impossible. Base margins below use 10mm ≈ 28.35pt.

        private const double TenMm = 10 * 72.0 / 25.4;

        [Fact]
        public void ResolvePageMargins_FirstPageZeroMargin_OverridesNonZeroBase()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :first { margin: 0; }
                """);

            var page1Rule = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);
            var page1 = ResolvePageMargins(page1Rule, TenMm, TenMm, TenMm, TenMm);
            Assert.Equal((0d, 0d, 0d, 0d), page1);

            var page2Rule = SelectPageRule(rules, pageNumber: 2, [], pageY: 800, pageHeight: 800);
            var page2 = ResolvePageMargins(page2Rule, TenMm, TenMm, TenMm, TenMm);
            Assert.Equal((TenMm, TenMm, TenMm, TenMm), page2);
        }

        [Fact]
        public void ResolvePageMargins_NamedPageZeroMargin_Applies()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page cover { margin: 0; }
                """);
            var elements = new List<NamedPageElement> { new("cover", 0) };

            var rule = SelectPageRule(rules, pageNumber: 1, elements, pageY: 0, pageHeight: 800);

            Assert.Equal((0d, 0d, 0d, 0d), ResolvePageMargins(rule, TenMm, TenMm, TenMm, TenMm));
        }

        [Fact]
        public void ResolvePageMargins_LeftRightZeroMargin_AppliesByParity()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :left { margin: 0; }
                """);

            var leftPageRule = SelectPageRule(rules, pageNumber: 2, [], pageY: 800, pageHeight: 800);
            Assert.Equal((0d, 0d, 0d, 0d), ResolvePageMargins(leftPageRule, TenMm, TenMm, TenMm, TenMm));

            var rightPageRule = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);
            Assert.Equal((TenMm, TenMm, TenMm, TenMm), ResolvePageMargins(rightPageRule, TenMm, TenMm, TenMm, TenMm));
        }

        [Fact]
        public void ResolvePageMargins_PartialZeroOverride_FallsBackPerSide()
        {
            var rules = ParsePageRules("""
                @page { margin: 10mm; }
                @page :first { margin-top: 0; }
                """);

            var rule = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);
            var (l, t, r, b) = ResolvePageMargins(rule, TenMm, TenMm, TenMm, TenMm);

            Assert.Equal(TenMm, l);
            Assert.Equal(0d, t);
            Assert.Equal(TenMm, r);
            Assert.Equal(TenMm, b);
        }

        [Fact]
        public void ResolvePageMargins_BaseRuleZeroMargin_Applies()
        {
            // The base rule's own margin: 0 already worked via a separate path (CascadeApplyPageStyles
            // sets the container's base margins before ResolvePageMargins runs); this documents that
            // both paths now agree when the base rule is the selected winner.
            var rules = ParsePageRules("@page { margin: 0; }");

            var rule = SelectPageRule(rules, pageNumber: 1, [], pageY: 0, pageHeight: 800);

            Assert.Equal((0d, 0d, 0d, 0d), ResolvePageMargins(rule, 0, 0, 0, 0));
        }

        [Fact]
        public void ResolvePageMargins_NullRule_ReturnsBaseMargins()
        {
            Assert.Equal((1d, 2d, 3d, 4d), ResolvePageMargins(null, 1, 2, 3, 4));
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private static List<PageRule> ParsePageRules(string css) =>
            [.. new StylesheetParser().Parse(css).Rules.OfType<PageRule>()];

        /// <summary>The strongest of the rules that apply to a page, by the page name in effect at the page's end.</summary>
        private static PageRule? SelectPageRule(
            IReadOnlyList<PageRule> rules, int pageNumber, IReadOnlyList<NamedPageElement> elements, double pageY, double pageHeight, bool isBlank = false) =>
            PageRuleResolver.CascadeOf(rules, pageNumber, PageRuleResolver.ActiveNameAtPageEnd(elements, pageY, pageHeight), isBlank)
                .LastOrDefault(step => !step.Important).Rule;

        private static IReadOnlyList<MarginStyleRule> SelectApplicableMarginRules(
            IReadOnlyList<PageRule> rules, int pageNumber, IReadOnlyList<NamedPageElement> elements, double pageY, double pageHeight) =>
            PageRuleResolver.SelectApplicableMarginRules(rules, pageNumber, PageRuleResolver.ActiveNameAtPageEnd(elements, pageY, pageHeight));

        private static StyleDeclaration? SelectApplicablePageStyle(
            IReadOnlyList<PageRule> rules, int pageNumber, IReadOnlyList<NamedPageElement> elements, double pageY, double pageHeight) =>
            PageRuleResolver.SelectApplicablePageStyle(rules, pageNumber, PageRuleResolver.ActiveNameAtPageEnd(elements, pageY, pageHeight));

        private static (double L, double T, double R, double B) ResolvePageMargins(PageRule? rule, double baseL, double baseT, double baseR, double baseB) =>
            PageRuleResolver.ResolvePageMargins(rule?.Style, baseL, baseT, baseR, baseB);
    }
}
