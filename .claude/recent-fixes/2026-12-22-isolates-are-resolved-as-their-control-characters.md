# Isolates are resolved as their control characters

`BidiResolver` had two ways to an embedding: the control characters of UAX #9, and an `EmbeddingSpan` for a CSS box, whose isolates were joined up by a chain of their own that found the ends of an isolate by its
indices. The chain was right only where text stood on both sides of the isolate:

- **An isolate at the beginning or the end of a paragraph** was taken for the letters in it. `<bdi>ab</bdi> cd <bdi>ef</bdi>` in a right-to-left paragraph was read from the left. So was a list of names
  that are each in a `<bdi>`.
- **Two isolates with nothing between them** were one isolate, and those that end together in more than two levels went on from the wrong one
  ([#576](https://github.com/jhaygood86/PeachPDF/issues/576)).

There is one way now. `Resolve` puts the control characters of the spans into the text, resolves that, and leaves them out of the answer; `CssBidiParagraphResolver` writes the ones that `unicode-bidi` stands for
(CSS Writing Modes 4 §2.2) around the text of an inline box itself, because the place of a word depends on their levels too.

With that, Unicode's second conformance file could be used, and it found three faults in the resolver, all beside characters that rule X9 removes (825 of its 770,241 cases failed):

- the edges of a sequence (sos and eos, rule X10) were taken from levels that the resolution of an earlier sequence had already changed, and from removed characters;
- an isolate initiator was not recognised as the end of its level run when a removed character followed it, which is what `<bdo>` makes (`RLI RLO`);
- the initiator and the PDI of an isolate in an override did not take its direction (X5a to X5c, X6a).

**Joining.** Arabic letters no longer join across the edge of an isolate: css-text-3 §7.3 says that shaping is broken there, and the isolate controls are non-joining characters.

**Traps.** Spans that share a start are nested by their length, and those that share both ends in the order of the list, the outer one first (`SvgRenderer.FlattenRun` puts them in that order).

**Evidence.** `BidiTest.txt` and `BidiCharacterTest.txt` of Unicode 18 pass completely; every kind of span gives the levels of its control characters in 726 texts and three paragraph directions.

Tests: `BidiResolverConformanceTests`, `BidiResolverSyntheticIsolateTests`, `CssBidiParagraphResolverTests`, `SvgTextBidiTests.ATSpanAroundAllOfAnother_IsTheOuterOneOfTheTwo`.
