using PeachDrawing.Text.Unicode;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PeachDrawing.Text.Internal.Text.Bidi
{
    /// <summary>
    /// The Unicode Bidirectional Algorithm (UAX #9, https://www.unicode.org/reports/tr9/), implementing
    /// P2-P3 (paragraph level), X1-X8 (explicit levels/isolates - a full stack model, not a narrowed
    /// subset, since CSS's own <c>unicode-bidi: embed/isolate/bidi-override/isolate-override/plaintext</c>
    /// values are defined by the same control characters; a host names them as an <see cref="EmbeddingSpan"/>),
    /// X9/§5.2 (retaining BN/explicit-formatting characters rather than physically removing them, so string
    /// indices into the original text stay stable throughout), X10/BD13 (isolating run sequences), W1-W7
    /// (weak types), N0-N2 (neutral/bracket-pair types), I1-I2 (implicit levels), and L1 clauses 1-3
    /// (embedding-level resets for separators and the whitespace/isolate-formatting runs preceding them).
    /// L2 (visual reordering) is exposed separately as <see cref="ReorderLine"/>, since it is an inherently
    /// line-scoped operation that can only run once a layout engine has decided where lines break -
    /// <see cref="Resolve"/> itself produces paragraph-wide levels only. L1 clause 4 (the *trailing*
    /// whitespace/isolate-formatting run on each line) is likewise line-scoped, but is applied by each
    /// caller at its own granularity instead of from here - see
    /// <c>CssLayoutEngine.ApplyBidiReordering</c>'s own word-granularity clause-4 reset.
    /// <para>
    /// Validated end to end against Unicode's own conformance suite (Unicode 18.0.0), both
    /// <c>BidiCharacterTest.txt</c> (~91.7k cases covering P2-P3/X1-X9/X10/W1-W7/N0-N2/I1-I2/L1/L2) and
    /// <c>BidiTest.txt</c> (~770k cases, every sequence of up to four Bidi_Class values) - see
    /// <c>BidiResolverConformanceTests</c> - with a 100% pass rate, including BD16's canonical-equivalence
    /// note (U+2329/U+232A treated as equivalent to U+3008/U+3009 for bracket-pairing purposes, see
    /// <see cref="CanonicalBracketForm"/>) and N0's sub-rule (c) (NSM characters immediately following a
    /// bracket N0 resolved take that bracket's type too, see <see cref="ApplyNsmAfterBracket"/>) - both
    /// found to matter for real conformance cases while validating, not just theoretical edge cases. The
    /// one known, deliberate simplification: BD16's 63-element bracket stack cap stops ALL further bracket
    /// pairing for the rest of the sequence once hit (matching the spec's own intent), rather than
    /// resuming after the overflow clears - correct behavior for the 64+-nested-brackets-on-one-line case
    /// the spec itself treats as a give-up condition.
    /// </para>
    /// </summary>
    internal static class BidiResolver
    {
        private const int MaxDepth = 125;

        private struct StackEntry
        {
            public byte Level;
            public BidiClass Override; // ON = no override in effect
            public bool IsolateInitiator;
        }

        public static BidiAnalysis Resolve(string text, BaseDirection paragraphDirection, IReadOnlyList<EmbeddingSpan>? spans = null)
        {
            if (spans is null || spans.Count == 0) return ResolveText(text, paragraphDirection);

            // A span stands for its control characters, and what they do reaches beyond it: to the text around it an isolate is a neutral character, also where that text
            // begins or ends with it, and nothing joins two isolates that stand next to each other. So they are put into the text, and the answer leaves them out.
            var marked = new StringBuilder(text.Length + 2 * spans.Count);
            var positions = AppendWithControlCharacters(marked, text, spans);
            var analysis = ResolveText(marked.ToString(), paragraphDirection);

            return new BidiAnalysis(Array.ConvertAll(positions, position => analysis.Levels[position]), analysis.ParagraphLevel);
        }

        /// <summary>Appends the text with the control characters of its spans, and returns the place of every character of the text.</summary>
        private static int[] AppendWithControlCharacters(StringBuilder marked, string text, IReadOnlyList<EmbeddingSpan> spans)
        {
            // Of the spans that share a start the longest is the outermost, and of those that share both ends the first one.
            var inOrder = spans.Where(static span => span.Length > 0).OrderBy(static span => span.Start).ThenByDescending(static span => span.End).ToList();
            var open = new Stack<EmbeddingSpan>();
            var positions = new int[text.Length];
            var next = 0;

            for (var i = 0; i < text.Length; i++)
            {
                CloseThoseEndingBy(i);

                for (; next < inOrder.Count && inOrder[next].Start <= i; next++)
                {
                    open.Push(inOrder[next]);
                    marked.Append(ControlCharacterOf(inOrder[next].Push));
                }

                positions[i] = marked.Length;
                marked.Append(text[i]);
            }

            CloseThoseEndingBy(int.MaxValue);
            return positions;

            void CloseThoseEndingBy(int index)
            {
                while (open.TryPeek(out var span) && span.End <= index)
                    marked.Append(open.Pop().Push is ExplicitPush.Lri or ExplicitPush.Rli or ExplicitPush.Fsi ? '\u2069' : '\u202C'); // PDI, PDF
            }
        }

        private static char ControlCharacterOf(ExplicitPush push) => push switch
        {
            ExplicitPush.Lre => '\u202A',
            ExplicitPush.Rle => '\u202B',
            ExplicitPush.Lro => '\u202D',
            ExplicitPush.Rlo => '\u202E',
            ExplicitPush.Lri => '\u2066',
            ExplicitPush.Rli => '\u2067',
            ExplicitPush.Fsi => '\u2068',
            _ => throw new ArgumentOutOfRangeException(nameof(push))
        };

        private static BidiAnalysis ResolveText(string text, BaseDirection paragraphDirection)
        {
            var n = text.Length;
            var originalTypes = new BidiClass[n];
            FillOriginalTypes(text, originalTypes);

            var paragraphLevel = paragraphDirection switch
            {
                BaseDirection.Ltr => (byte)0,
                BaseDirection.Rtl => (byte)1,
                _ => ComputeAutoParagraphLevel(originalTypes, 0, n)
            };

            var levels = new byte[n];
            var resolvedTypes = (BidiClass[])originalTypes.Clone();

            ResolveExplicitLevels(originalTypes, resolvedTypes, levels, paragraphLevel);

            var matchingPdi = ComputeMatchingPdi(originalTypes, n);
            var sequences = ComputeIsolatingRunSequences(originalTypes, levels, matchingPdi, n);

            // Rule X10 compares the levels rules X1-X8 gave, which the resolution of the sequence before must not have changed.
            var explicitLevels = (byte[])levels.Clone();
            foreach (var sequence in sequences)
            {
                var (sos, eos) = EdgesOf(sequence, originalTypes, explicitLevels, matchingPdi, paragraphLevel);
                ResolveSequence(text, resolvedTypes, levels, sequence, sos, eos);
            }

            // §5.2's "retained BN/explicit-formatting character takes the level of the character before
            // it" guidance is only meaningful once that preceding character's FINAL level is known -
            // ResolveExplicitLevels could only assign the PRE-resolution (X-stage) level, since I1/I2 (via
            // ResolveSequence above) haven't run yet at that point. Re-stamp now so a retained character
            // never leaves a spurious level-run boundary between two significant characters that actually
            // resolved to the same final level (confirmed by a real conformance failure - a ZWJ sitting
            // between two bracket characters that both resolved to R was splitting one level-1 run into
            // three, changing the line's visual order).
            for (var i = 0; i < n; i++)
            {
                if (IsRemoved(originalTypes[i]))
                {
                    levels[i] = i > 0 ? levels[i - 1] : paragraphLevel;
                }
            }

            ApplyL1(originalTypes, levels, n, paragraphLevel);

            return new BidiAnalysis(levels, paragraphLevel);
        }

        /// <summary>
        /// L2: reorders one line's already-resolved levels into visual (left-to-right paint) order,
        /// returning the line's level runs - each a maximal same-level span of the ORIGINAL text - listed in
        /// visual rather than logical order. Characters within one run stay in logical order; only whole
        /// runs are reordered/reversed, from the highest level present down to the lowest odd level.
        /// </summary>
        public static List<BidiRun> ReorderLine(byte[] levels, int lineStart, int lineLength)
        {
            var runs = new List<BidiRun>();
            var i = 0;
            while (i < lineLength)
            {
                var j = i + 1;
                while (j < lineLength && levels[lineStart + j] == levels[lineStart + i]) j++;
                runs.Add(new BidiRun(lineStart + i, j - i, levels[lineStart + i]));
                i = j;
            }

            if (runs.Count <= 1) return runs;

            var maxLevel = 0;
            var minOddLevel = int.MaxValue;
            foreach (var r in runs)
            {
                if (r.Level > maxLevel) maxLevel = r.Level;
                if ((r.Level & 1) == 1 && r.Level < minOddLevel) minOddLevel = r.Level;
            }

            if (minOddLevel == int.MaxValue) return runs;

            for (var level = maxLevel; level >= minOddLevel; level--)
            {
                var k = 0;
                while (k < runs.Count)
                {
                    if (runs[k].Level >= level)
                    {
                        var l = k;
                        while (l < runs.Count && runs[l].Level >= level) l++;
                        runs.Reverse(k, l - k);
                        k = l;
                    }
                    else k++;
                }
            }

            return runs;
        }

        private static void FillOriginalTypes(string text, BidiClass[] types)
        {
            var i = 0;
            while (i < text.Length)
            {
                System.Text.Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var consumed);
                var cls = BidiClassTable.Of(rune);
                types[i] = cls;
                if (consumed == 2) types[i + 1] = cls;
                i += consumed;
            }
        }

        /// <summary>
        /// The characters rule X9 removes. They are kept (§5.2), at the level of the character before them, and the rules after X9 have to look past them.
        /// </summary>
        private static bool IsRemoved(BidiClass type) =>
            type is BidiClass.BN or BidiClass.RLE or BidiClass.LRE or BidiClass.RLO or BidiClass.LRO or BidiClass.PDF;

        // ----- P2/P3 -----

        /// <summary>
        /// P2/P3: the first character of type L/AL/R, skipping any characters between an isolate
        /// initiator and its matching PDI.
        /// </summary>
        private static byte ComputeAutoParagraphLevel(BidiClass[] types, int start, int endExclusive)
        {
            var isolateDepth = 0;
            var i = start;
            while (i < endExclusive)
            {
                var t = types[i];
                if (t is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI)
                {
                    isolateDepth++;
                    i++;
                    continue;
                }
                if (t == BidiClass.PDI)
                {
                    if (isolateDepth > 0) isolateDepth--;
                    i++;
                    continue;
                }
                if (isolateDepth > 0)
                {
                    i++;
                    continue;
                }

                if (t == BidiClass.L) return 0;
                if (t is BidiClass.AL or BidiClass.R) return 1;
                i++;
            }
            return 0;
        }

        private static int FindMatchingPdiForFsi(BidiClass[] types, int start, int n)
        {
            var depth = 1;
            for (var i = start; i < n; i++)
            {
                var t = types[i];
                if (t is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI) depth++;
                else if (t == BidiClass.PDI)
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return n;
        }

        // ----- X1-X8 (explicit levels), X9/§5.2 (retain BN/explicit-formatting) -----

        private static byte NextLevel(byte level, bool rtl)
        {
            if (rtl) return (byte)(level % 2 == 0 ? level + 1 : level + 2);
            return (byte)(level % 2 == 0 ? level + 2 : level + 1);
        }

        private static void ResolveExplicitLevels(
            BidiClass[] originalTypes,
            BidiClass[] resolvedTypes,
            byte[] levels,
            byte paragraphLevel)
        {
            var n = originalTypes.Length;
            var stack = new List<StackEntry>(16)
            {
                new() { Level = paragraphLevel, Override = BidiClass.ON, IsolateInitiator = false }
            };
            var overflowIsolateCount = 0;
            var overflowEmbeddingCount = 0;
            var validIsolateCount = 0;

            byte PrevLevel(int i) => i > 0 ? levels[i - 1] : paragraphLevel;

            for (var i = 0; i < n; i++)
            {
                var cls = originalTypes[i];
                var top = stack[^1];

                switch (cls)
                {
                    case BidiClass.RLE:
                    case BidiClass.LRE:
                    case BidiClass.RLO:
                    case BidiClass.LRO:
                    {
                        levels[i] = PrevLevel(i);
                        var rtl = cls is BidiClass.RLE or BidiClass.RLO;
                        var newLevel = NextLevel(top.Level, rtl);
                        if (newLevel <= MaxDepth && overflowIsolateCount == 0 && overflowEmbeddingCount == 0)
                        {
                            stack.Add(new StackEntry
                            {
                                Level = newLevel,
                                Override = cls == BidiClass.RLO ? BidiClass.R : cls == BidiClass.LRO ? BidiClass.L : BidiClass.ON,
                                IsolateInitiator = false
                            });
                        }
                        else if (overflowIsolateCount == 0)
                        {
                            overflowEmbeddingCount++;
                        }
                        break;
                    }

                    case BidiClass.RLI:
                    case BidiClass.LRI:
                    case BidiClass.FSI:
                    {
                        levels[i] = top.Level;
                        if (top.Override != BidiClass.ON) resolvedTypes[i] = top.Override;
                        var rtl = cls == BidiClass.RLI ||
                                  (cls == BidiClass.FSI &&
                                   ComputeAutoParagraphLevel(originalTypes, i + 1, FindMatchingPdiForFsi(originalTypes, i + 1, n)) == 1);
                        var newLevel = NextLevel(top.Level, rtl);
                        if (newLevel <= MaxDepth && overflowIsolateCount == 0 && overflowEmbeddingCount == 0)
                        {
                            validIsolateCount++;
                            stack.Add(new StackEntry { Level = newLevel, Override = BidiClass.ON, IsolateInitiator = true });
                        }
                        else
                        {
                            overflowIsolateCount++;
                        }
                        break;
                    }

                    case BidiClass.PDI:
                    {
                        if (overflowIsolateCount > 0)
                        {
                            overflowIsolateCount--;
                        }
                        else if (validIsolateCount > 0)
                        {
                            overflowEmbeddingCount = 0;
                            while (!stack[^1].IsolateInitiator) stack.RemoveAt(stack.Count - 1);
                            stack.RemoveAt(stack.Count - 1);
                            validIsolateCount--;
                        }
                        levels[i] = stack[^1].Level;
                        if (stack[^1].Override != BidiClass.ON) resolvedTypes[i] = stack[^1].Override;
                        break;
                    }

                    case BidiClass.PDF:
                    {
                        levels[i] = PrevLevel(i);
                        if (overflowIsolateCount > 0)
                        {
                            // matched an overflowed isolate scope - do nothing
                        }
                        else if (overflowEmbeddingCount > 0)
                        {
                            overflowEmbeddingCount--;
                        }
                        else if (stack.Count >= 2 && !stack[^1].IsolateInitiator)
                        {
                            stack.RemoveAt(stack.Count - 1);
                        }
                        break;
                    }

                    case BidiClass.B:
                    {
                        levels[i] = paragraphLevel;
                        stack.Clear();
                        stack.Add(new StackEntry { Level = paragraphLevel, Override = BidiClass.ON, IsolateInitiator = false });
                        overflowIsolateCount = 0;
                        overflowEmbeddingCount = 0;
                        validIsolateCount = 0;
                        break;
                    }

                    case BidiClass.BN:
                        levels[i] = PrevLevel(i);
                        break;

                    default:
                        levels[i] = top.Level;
                        if (top.Override != BidiClass.ON)
                            resolvedTypes[i] = top.Override;
                        break;
                }
            }
        }

        // ----- X10/BD13 (isolating run sequences) -----

        private static Dictionary<int, int> ComputeMatchingPdi(BidiClass[] types, int n)
        {
            var result = new Dictionary<int, int>();
            var stack = new Stack<int>();
            for (var i = 0; i < n; i++)
            {
                var t = types[i];
                if (t is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI)
                {
                    stack.Push(i);
                }
                else if (t == BidiClass.PDI && stack.Count > 0)
                {
                    result[stack.Pop()] = i;
                }
            }
            return result;
        }

        private static List<int[]> ComputeIsolatingRunSequences(
            BidiClass[] types, byte[] levels, Dictionary<int, int> matchingPdi, int n)
        {
            var sequences = new List<int[]>();
            if (n == 0) return sequences;

            var runs = new List<(int Start, int End)>();
            var i = 0;
            while (i < n)
            {
                var j = i + 1;
                while (j < n && levels[j] == levels[i]) j++;
                runs.Add((i, j));
                i = j;
            }

            var runStartIndex = new Dictionary<int, int>();
            for (var r = 0; r < runs.Count; r++)
                runStartIndex[runs[r].Start] = r;

            var isContinuation = new bool[runs.Count];
            foreach (var kv in matchingPdi)
            {
                if (runStartIndex.TryGetValue(kv.Value, out var runIdx))
                    isContinuation[runIdx] = true;
            }

            var visited = new bool[runs.Count];
            for (var r = 0; r < runs.Count; r++)
            {
                if (visited[r] || isContinuation[r]) continue;

                var positions = new List<int>();
                var cur = r;
                while (true)
                {
                    visited[cur] = true;
                    var (s, e) = runs[cur];
                    for (var p = s; p < e; p++) positions.Add(p);

                    var lastPos = e - 1;
                    while (lastPos > s && IsRemoved(types[lastPos])) lastPos--;

                    if (types[lastPos] is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI
                        && matchingPdi.TryGetValue(lastPos, out var pdiPos)
                        && runStartIndex.TryGetValue(pdiPos, out var nextRun)
                        && !visited[nextRun])
                    {
                        cur = nextRun;
                        continue;
                    }

                    break;
                }
                sequences.Add([.. positions]);
            }

            return sequences;
        }

        // ----- W1-W7, N0-N2, I1-I2, applied per isolating run sequence -----

        /// <summary>
        /// X10: the types at the start and at the end of a sequence, from the higher of its own level and the one of the text beside it there.
        /// </summary>
        private static (BidiClass Sos, BidiClass Eos) EdgesOf(int[] sequence, BidiClass[] types, byte[] explicitLevels, Dictionary<int, int> matchingPdi, byte paragraphLevel)
        {
            var level = explicitLevels[sequence[0]];
            var before = sequence[0] > 0 ? explicitLevels[sequence[0] - 1] : paragraphLevel;

            var last = sequence.Length - 1;
            while (last > 0 && IsRemoved(types[sequence[last]])) last--;

            var next = sequence[last] + 1;
            while (next < types.Length && IsRemoved(types[next])) next++;

            // An isolate that is never closed reaches to the end of the paragraph.
            var isOpenIsolate = types[sequence[last]] is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI && !matchingPdi.ContainsKey(sequence[last]);
            var after = next < types.Length && !isOpenIsolate ? explicitLevels[next] : paragraphLevel;

            return (DirectionOf(Math.Max(level, before)), DirectionOf(Math.Max(level, after)));
        }

        private static BidiClass DirectionOf(byte level) => (level & 1) == 1 ? BidiClass.R : BidiClass.L;

        private static void ResolveSequence(string text, BidiClass[] resolvedTypes, byte[] levels, int[] sequence, BidiClass sos, BidiClass eos)
        {
            var significant = new List<int>(sequence.Length);
            foreach (var pos in sequence)
            {
                if (!IsRemoved(resolvedTypes[pos])) significant.Add(pos);
            }
            if (significant.Count == 0) return;

            var m = significant.Count;
            var work = new BidiClass[m];
            for (var k = 0; k < m; k++) work[k] = resolvedTypes[significant[k]];

            // N0 sub-rule (c) needs to know which positions were NSM BEFORE W1 folded them into their
            // preceding character's type, so it can re-override a bracket-adjacent run of them once the
            // bracket itself resolves - snapshot that here, before W1 mutates work[] in place.
            var wasNsm = new bool[m];
            for (var k = 0; k < m; k++) wasNsm[k] = work[k] == BidiClass.NSM;

            ApplyW1ToW7(work, sos);

            var e = DirectionOf(levels[significant[0]]);
            var o = e == BidiClass.R ? BidiClass.L : BidiClass.R;
            ApplyN0(work, significant, text, e, o, sos, wasNsm);
            ApplyN1N2(work, sos, eos, e);

            for (var k = 0; k < m; k++)
            {
                var pos = significant[k];
                levels[pos] = ApplyImplicit(levels[pos], work[k]);
            }
        }

        private static void ApplyW1ToW7(BidiClass[] work, BidiClass sos)
        {
            var m = work.Length;

            // W1
            var prev = sos;
            for (var i = 0; i < m; i++)
            {
                if (work[i] == BidiClass.NSM)
                {
                    work[i] = prev is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI or BidiClass.PDI
                        ? BidiClass.ON
                        : prev;
                }
                prev = work[i];
            }

            // W2
            var lastStrong = sos;
            for (var i = 0; i < m; i++)
            {
                var t = work[i];
                if (t is BidiClass.L or BidiClass.R or BidiClass.AL) lastStrong = t;
                else if (t == BidiClass.EN && lastStrong == BidiClass.AL) work[i] = BidiClass.AN;
            }

            // W3
            for (var i = 0; i < m; i++)
                if (work[i] == BidiClass.AL) work[i] = BidiClass.R;

            // W4
            for (var i = 1; i < m - 1; i++)
            {
                if (work[i] == BidiClass.ES && work[i - 1] == BidiClass.EN && work[i + 1] == BidiClass.EN)
                {
                    work[i] = BidiClass.EN;
                }
                else if (work[i] == BidiClass.CS)
                {
                    if (work[i - 1] == BidiClass.EN && work[i + 1] == BidiClass.EN) work[i] = BidiClass.EN;
                    else if (work[i - 1] == BidiClass.AN && work[i + 1] == BidiClass.AN) work[i] = BidiClass.AN;
                }
            }

            // W5
            {
                var i = 0;
                while (i < m)
                {
                    if (work[i] != BidiClass.ET) { i++; continue; }
                    var j = i;
                    while (j < m && work[j] == BidiClass.ET) j++;
                    var before = i > 0 ? work[i - 1] : sos;
                    var after = j < m ? work[j] : sos;
                    if (before == BidiClass.EN || after == BidiClass.EN)
                    {
                        for (var k = i; k < j; k++) work[k] = BidiClass.EN;
                    }
                    i = j;
                }
            }

            // W6
            for (var i = 0; i < m; i++)
                if (work[i] is BidiClass.ES or BidiClass.ET or BidiClass.CS) work[i] = BidiClass.ON;

            // W7
            lastStrong = sos;
            for (var i = 0; i < m; i++)
            {
                var t = work[i];
                if (t is BidiClass.L or BidiClass.R) lastStrong = t;
                else if (t == BidiClass.EN && lastStrong == BidiClass.L) work[i] = BidiClass.L;
            }
        }

        private static BidiClass NumbersAsR(BidiClass t) => t is BidiClass.EN or BidiClass.AN ? BidiClass.R : t;

        private static void ApplyN0(
            BidiClass[] work, List<int> significantPositions, string text, BidiClass e, BidiClass o, BidiClass sos,
            bool[] wasNsm)
        {
            var pairs = IdentifyBracketPairs(text, significantPositions, work);

            foreach (var (openIdx, closeIdx) in pairs)
            {
                var foundE = false;
                var foundO = false;
                for (var k = openIdx + 1; k < closeIdx; k++)
                {
                    var t = NumbersAsR(work[k]);
                    if (t == e) { foundE = true; break; }
                    if (t == o) foundO = true;
                }

                BidiClass? resolved = null;
                if (foundE)
                {
                    resolved = e;
                }
                else if (foundO)
                {
                    var context = sos;
                    for (var k = openIdx - 1; k >= 0; k--)
                    {
                        var t = NumbersAsR(work[k]);
                        if (t is BidiClass.L or BidiClass.R) { context = t; break; }
                    }
                    resolved = context == o ? o : e;
                }
                // else: no strong type inside - leave as ON for N1/N2, and rule (c) below doesn't apply
                // either (only a bracket that actually changed to L or R carries its type onto following
                // originally-NSM characters).

                if (resolved is not { } value) continue;

                work[openIdx] = value;
                work[closeIdx] = value;

                // N0 rule (c): any originally-NSM characters immediately following EITHER bracket of this
                // pair (in the isolating run sequence, i.e. skipping only the BN/explicit-formatting
                // characters already excluded from `work`) take the bracket's newly resolved type too,
                // rather than being left for W1/N1/N2 to resolve independently.
                ApplyNsmAfterBracket(work, wasNsm, openIdx, value);
                ApplyNsmAfterBracket(work, wasNsm, closeIdx, value);
            }
        }

        private static void ApplyNsmAfterBracket(BidiClass[] work, bool[] wasNsm, int bracketIdx, BidiClass value)
        {
            var k = bracketIdx + 1;
            while (k < work.Length && wasNsm[k])
            {
                work[k] = value;
                k++;
            }
        }

        // BD16's own canonical-equivalence note: for pairing purposes only, U+2329/U+232A (the deprecated
        // "Bidi_Paired_Bracket"-only angle brackets) are treated as equivalent to their canonical-
        // decomposition targets U+3008/U+3009 (the CJK angle brackets) - the only such equivalence in the
        // whole bracket set, so a small hardcoded normalization covers it without a general canonical-
        // decomposition lookup.
        private static char CanonicalBracketForm(char c) => c switch
        {
            '\u2329' => '\u3008', // LEFT-POINTING ANGLE BRACKET -> canonical CJK LEFT ANGLE BRACKET
            '\u232A' => '\u3009', // RIGHT-POINTING ANGLE BRACKET -> canonical CJK RIGHT ANGLE BRACKET
            _ => c
        };

        private static List<(int Open, int Close)> IdentifyBracketPairs(
            string text, List<int> significantPositions, BidiClass[] work)
        {
            var pairs = new List<(int, int)>();
            var stack = new List<(int ExpectedClose, int Idx)>();

            for (var k = 0; k < significantPositions.Count; k++)
            {
                if (work[k] != BidiClass.ON) continue;

                var pos = significantPositions[k];
                if (pos >= text.Length) continue; // defensive: shouldn't happen, brackets are BMP
                var cp = text[pos];
                if (!BidiBrackets.TryGetBracket(cp, out var paired, out var type)) continue;

                if (type == BidiBracketType.Open)
                {
                    // BD16: once the stack is full, stop processing BD16 entirely for the rest of the
                    // sequence (not just further opens) - an extraordinarily rare case (64+ levels of
                    // nested brackets on one line) the spec deliberately gives up on rather than half-pair.
                    if (stack.Count >= 63) break;
                    stack.Add((CanonicalBracketForm((char)paired), k));
                }
                else
                {
                    var closeForm = CanonicalBracketForm(cp);
                    for (var s = stack.Count - 1; s >= 0; s--)
                    {
                        if (stack[s].ExpectedClose == closeForm)
                        {
                            pairs.Add((stack[s].Idx, k));
                            stack.RemoveRange(s, stack.Count - s);
                            break;
                        }
                    }
                }
            }

            pairs.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return pairs;
        }

        private static bool IsNi(BidiClass t) =>
            t is BidiClass.B or BidiClass.S or BidiClass.WS or BidiClass.ON
                or BidiClass.FSI or BidiClass.LRI or BidiClass.RLI or BidiClass.PDI;

        private static void ApplyN1N2(BidiClass[] work, BidiClass sos, BidiClass eos, BidiClass e)
        {
            var m = work.Length;
            var i = 0;
            while (i < m)
            {
                if (!IsNi(work[i])) { i++; continue; }
                var j = i;
                while (j < m && IsNi(work[j])) j++;

                var before = i > 0 ? NumbersAsR(work[i - 1]) : sos;
                var after = j < m ? NumbersAsR(work[j]) : eos;
                var resolved = before == after ? before : e;
                for (var k = i; k < j; k++) work[k] = resolved;
                i = j;
            }
        }

        private static byte ApplyImplicit(byte level, BidiClass t)
        {
            var isEven = (level & 1) == 0;
            if (isEven)
            {
                return t switch
                {
                    BidiClass.R => (byte)(level + 1),
                    BidiClass.AN or BidiClass.EN => (byte)(level + 2),
                    _ => level
                };
            }

            return t switch
            {
                BidiClass.L or BidiClass.EN or BidiClass.AN => (byte)(level + 1),
                _ => level
            };
        }

        // ----- L1 (clauses 1-3; clause 4 is line-scoped, applied by each caller separately) -----

        private static void ApplyL1(BidiClass[] originalTypes, byte[] levels, int n, byte paragraphLevel)
        {
            for (var i = 0; i < n; i++)
            {
                var t = originalTypes[i];
                if (t != BidiClass.S && t != BidiClass.B) continue;

                levels[i] = paragraphLevel;
                var j = i - 1;
                while (j >= 0 && IsWhitespaceOrIsolateFormatting(originalTypes[j]))
                {
                    levels[j] = paragraphLevel;
                    j--;
                }
            }
        }

        private static bool IsWhitespaceOrIsolateFormatting(BidiClass t) =>
            t is BidiClass.WS or BidiClass.FSI or BidiClass.LRI or BidiClass.RLI or BidiClass.PDI
                or BidiClass.RLE or BidiClass.LRE or BidiClass.RLO or BidiClass.LRO or BidiClass.PDF or BidiClass.BN;
    }
}
