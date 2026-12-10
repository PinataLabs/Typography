# Feature opportunities for PinataLabs.Typography

Research note, 2026-12-10. Base: `main` at `e4ed1c89`. Read-only research. Nothing here is approved API.

Scope: which features are worth adding next, judged by value against cost. Each claim about the library cites a
file path or a public API name from `src/PinataLabs.Typography/PublicAPI.Shipped.txt`,
`src/PinataLabs.Typography.Unicode/PublicAPI.Shipped.txt` or the `PublicAPI.Unshipped.txt` files. Each claim about
another engine or a spec links to its primary source (see [Sources](#6-sources)). Sizes are estimates, not
measurements. A claim that could not be checked against a primary source is marked **(unverified)**.

## 1. Summary: ranked recommendations

1. **Run HarfBuzz's own shaping suites** (#252) (`in-house`, `aots`, `text-rendering-tests`) as a conformance gate. This
   checks the parity claim against data the library did not write. Do.
2. **Feature and language control in layout.** (#253) Make the internal `TextOptions.Language` and
   `TextOptions.DisabledFeatureTags` public, and let a `TextRun` carry features and a language. Today layout cannot
   turn off `liga` or apply `locl`. Do.
3. **Map glyphs back to text, and hit testing.** (#254) Add the text index to `GlyphBounds`, and add line metrics, caret
   positions (from GDEF ligature carets) and selection rectangles. Do.
4. **Hyphenation, in two steps.** (#255) First draw a hyphen at a soft-hyphen break (CSS `hyphens: manual`). Then add a
   Liang pattern engine that takes caller-supplied patterns, with no bundled pattern files. Do.
5. **Font feature discovery.** (#256) List the GSUB and GPOS features of a font for a script and language, with the
   `name`-table UI labels of `ssXX` and `cvXX`. Small. Do.
6. **UAX #29 word and sentence segmentation** (#257) in `PinataLabs.Typography.Unicode`. Do.
7. **Justification fix, then kashida.** (#258) Stop `TextJustification.InterCharacter` from opening gaps inside cursive
   scripts, as CSS Text 3 requires. Kashida and `JSTF` later. Do the fix now.
8. **COLR v1 and CPAL v1** (#259) (palette choice first, then the paint graph). Do after an API proposal.

Maybe later: shape-plan cache (measure first), unsafe-to-break glyph flags, total-fit line breaking, letter and word
spacing and tab stops, a public code-point coverage query and system fallback, synthetic bold and oblique, the
`BASE` table, subsetting from TTC and WOFF input, variable-font instancing for embedding, bitmap color glyphs,
dictionary line breaking for Thai and related scripts, vertical output from `TextShaper`.

Out of scope: rasterization and SDF, autohinting and CFF hinting, the `SVG ` table, `MATH`, AAT `morx`/`kerx`,
Graphite, ruby and emphasis marks.

## 2. What the library already covers

This inventory is here so readers can trust the gap list. Every gap below was checked by `grep` in `src/`, not only
in the docs.

| Area | Evidence |
| --- | --- |
| Font loading: TrueType, CFF, CFF2, TTC, WOFF, WOFF2 | `src/PinataLabs.Typography/FontReader.cs`, `Tables/TtcHeader.cs`, `Tables/Woff/`, `FontCollection.AddCollection` |
| System fonts | `SystemFonts`, `src/PinataLabs.Typography/SystemFontCollection.cs` (directory scan on Windows, Linux, Android; CoreText enumeration on macOS in `Native/MacSystemFontsEnumerator.cs`) |
| CSS font matching by weight, width, slope | `FontFamily.MatchFace`, `src/PinataLabs.Typography/FontStyleMatcher.cs`, `FontStyleRange` |
| Variable fonts: `fvar`, `avar`, `gvar`, `cvar`, CFF2, `HVAR`, `VVAR`, `MVAR`, GDEF deltas, FeatureVariations | `src/PinataLabs.Typography/Tables/Variations/`, `FontVariation`, `FontVariationAxis`, `FontMetrics.NamedInstances`, `docs/adr/0001-variable-font-instances.md` |
| Shaping at HarfBuzz 15 parity: Arabic, Indic, Khmer, Myanmar, Hangul, USE, Thai PUA, normalization, fallback marks | `src/PinataLabs.Typography/Tables/AdvancedTypographic/Shapers/`, `TextShaper.Shape`, `ShapingOptions`, `ShapingFeature` |
| Vertical text | `LayoutMode`, `Tables/Cff/VerticalOriginTable.cs`, `Tables/General/VerticalMetricsTable.cs` |
| Font fallback by grapheme cluster | `TextOptions.FallbackFontFamilies`, `src/PinataLabs.Typography/FallbackUnit.cs` |
| Line breaking (UAX #14) with tailoring | `LineBreakEnumerator`, `LineBreakAlgorithm.IsBreakAllowedBetween`, `LineBreakTailoring` |
| Bidi (UAX #9) | `BidiParagraph.Resolve`, `ResolveAll`, `GetVisualRuns`, `IsRemovedByX9`, `GetTextDirection` |
| Script and direction itemization | `TextItemizer.Itemize`, `ItemizedRun`, `CodePoint.GetScriptClass` |
| Grapheme clusters (UAX #29, graphemes only) | `MemoryExtensions.EnumerateGraphemes`, `SpanGraphemeEnumerator`, `tests/UnicodeTestData/GraphemeBreakTest.txt` |
| Paragraph layout: wrap, `WordBreaking`, alignment, inter-word and inter-character justification | `TextOptions`, `src/PinataLabs.Typography/TextLayout.cs` (`BreakLines` at line 765, `Justify` at line 1421) |
| Measurement | `TextMeasurer` (`MeasureSize`, `MeasureAdvance`, `MeasureBounds`, `CountLines`, `TryMeasureCharacter*`) |
| Decorations from font metrics | `TextDecorations`, `FontMetrics.UnderlinePosition`, `UnderlineThickness`, `StrikeoutPosition`, `StrikeoutSize`; applied in `src/PinataLabs.Typography/GlyphMetrics.cs` lines 426–431 |
| Color fonts: COLR v0 with CPAL palette 0 | `ColorFontSupport.MicrosoftColrFormat`, `IColorGlyphRenderer`, `src/PinataLabs.Typography/Tables/General/Colr/ColrTable.cs`, `Tables/General/CpalTable.cs` |
| TrueType hinting, including `cvar` | `HintingMode`, `src/PinataLabs.Typography/Tables/TrueType/Hinting/TrueTypeInterpreter.cs` |
| Font programs for PDF: TrueType, CFF, Type 1 | `FontProgram`, `src/PinataLabs.Typography/FontPrograms/` |
| Subsetting with glyph IDs kept: CFF and TrueType | `FontSubsetter.Subset`, `src/PinataLabs.Typography/FontSubsetting/` |
| PDF descriptor metrics and embedding permissions | `FontMetrics.DescriptorMetrics`, `FontDescriptorMetrics`, `FontEmbeddingPermissions` |
| Glyph names and PDF encodings | `AdobeGlyphList`, `GlyphNameEncodings`, `SimpleFontEncoding` |
| Tests | Unicode conformance files in `tests/UnicodeTestData/`; HarfBuzz references generated by `tests/tools/*_reference.py` with uharfbuzz; a fuzzer in `tests/PinataLabs.Typography.Fuzz/`; an AOT smoke test in `tests/PinataLabs.Typography.AotSmoke/` |

Things the docs already say are missing: COLR v1, `SVG `, `sbix`, `CBDT`/`CBLC`
(`docs-website/docs/rendering/color-fonts.md`); hyphenation, synthetic styles and turning off `liga`
(`docs-website/docs/reference/faq.md`); CFF hinting (`docs-website/docs/rendering/hinting.md`).

What PdfPinata, the main consumer, has asked for and taken: line breaking (#153), bidi (#152), itemization (#154),
shaping with clusters (#156), CFF subsetting (#155), descriptor metrics (#157), glyph names (#158). Its specs defer
hyphenation ("blocked on pattern-file licensing"), kashida justification, vertical writing and OpenType feature
control (PdfPinata `docs/specs/text-shaping-and-bidi.md`, "What this deliberately does not cover"). Its
`docs/specs/nice-to-have-inventory.md` lists pattern-based hyphenation at 2–3 weeks, blocked on "a licence decision
per pattern file". PdfPinata has no open issue that asks this library for anything today.

## 3. Candidates

### 3.1 HarfBuzz's own shaping test suites

**What it is.** HarfBuzz keeps three shaping suites in its repository. `test/shape/data/in-house/tests/*.tests` has
one test per line: `fontpath;options;unicodes;[glyph=cluster+advance|...]`. `test/shape/data/aots` is Adobe's
OpenType test suite. `test/shape/data/text-rendering-tests` is imported from Unicode's text-rendering-tests.

**Current state.** Not run. `grep -ri "aots\|in-house"` in `tests/` finds nothing. The only link to
text-rendering-tests is two files adapted from fontkit
(`tests/PinataLabs.Typography.Tests/Tables/AdvancedTypographic/GSub/GSubTableTests.Indic.cs` and
`GSubTableTests.Universal.cs`). Parity is checked instead with references the repo writes itself through uharfbuzz
(`tests/tools/harfbuzz_reference.py` and about 40 `generate_*_reference.py` scripts). Those references test the
cases the maintainers thought of.

**Other engines.** HarfBuzz runs these suites in its own CI. The format is documented in
`test/shape/README.md`.

**Who benefits.** Every user of `TextShaper` and layout. The README claims "matching HarfBuzz 15". This would test
that claim broadly.

**Size.** A runner that parses `.tests` lines, shapes with `TextShaper.Shape` and compares: about 300–500 lines of
test code, plus a script to fetch the data at a pinned HarfBuzz tag. Triage of the first failures is the unknown
cost. Tests that need AAT (`morx`, `kerx`), Graphite or features the library lacks go in a skip list with reasons.

**Risks.**
- Licences: HarfBuzz is "Old MIT" (`COPYING`). `aots` and `text-rendering-tests` each carry an Apache-2.0
  `COPYING`. Both are compatible with this repo's Apache-2.0. The `in-house` folder has no `COPYING` of its own, so
  the top-level licence covers the test files. The fonts in `test/shape/data/in-house/fonts` come from many sources,
  and their licences were not checked one by one **(unverified)**. Vendor only fonts whose licence is confirmed, or
  fetch them at test time.
- Output format: HarfBuzz prints glyph names by default. The runner should use the `--no-glyph-names` lines or map
  names through `post`.
- No public API change.

**Recommendation: do, first.** It is cheap, it has no API cost, and it measures the main claim of the library.

### 3.2 Feature and language control in layout

**What it is.** CSS `font-feature-settings` turns any feature on or off for a range of text, and the content
language selects the OpenType language system (`locl` forms, for example Serbian or Turkish).

**Current state.**
- `TextOptions.FeatureTags` only adds features. The docs say "There is no way to turn off a feature … such as
  `liga`" (`docs-website/docs/text/opentype-features.md`).
- `TextOptions.Language` and `TextOptions.DisabledFeatureTags` exist but are `internal`
  (`src/PinataLabs.Typography/TextOptions.cs` lines 236 and 241).
- `TextRun` has `Font`, `TextAttributes` and `TextDecorations` only, so features apply to the whole text.
- `TextShaper.Shape` already takes `ShapingOptions.Language` and `ShapingFeature(tag, enabled)`, so the shaper can
  do this. Only layout cannot.

**Other engines.** HarfBuzz `hb_feature_t` has a start and end per feature. CSS Fonts 4 defines
`font-feature-settings`.

**Who benefits.** Anyone who lays out text with `TextMeasurer` or `TextRenderer`: monospace code without ligatures,
`locl` for Serbian Cyrillic, Japanese versus Chinese glyph forms, tabular figures in one span. PdfPinata defers
"OpenType feature control" until its seam exposes it.

**Size.** Small: about 100–200 lines, mostly plumbing that exists. The per-run part needs the shaping run split to
respect feature boundaries.

**Risks.** Public API: needs a proposal (`CHANGELOG.md`, "Public API changes"). A `ShapingFeature` list on
`TextOptions` and `TextRun` would reuse a shipped type.

**Recommendation: do.** High value, low cost, and the internals are already there.

### 3.3 Text index, hit testing, carets and selection

**What it is.** Editors and form fields need: the text range of each glyph cluster, line metrics, the caret
position for a text index, the text index for a point, and selection rectangles that split at bidi boundaries.

**Current state.**
- `GlyphBounds` has only `Codepoint` and `Bounds`. It has no index into the text. The docs say to "use the
  `Codepoint` of each entry to map it back to the text" (`docs-website/docs/text/measuring-text.md`), which fails
  when a character repeats.
- No line metrics API. `TextMeasurer.CountLines` gives only a count.
- `src/PinataLabs.Typography/Tables/AdvancedTypographic/LigatureCaretList.cs` parses GDEF ligature carets, and
  `GlyphDefinitionTable.LigatureCaretList` holds them, but nothing else reads them (`grep LigatureCaret`).
- `ShapedGlyph.Cluster` already gives the text index for `TextShaper`. Layout keeps an offset per glyph internally
  (`GlyphLayoutData.Offset` in `TextLayout.cs`).
- No `HitTest`, `Caret` or selection API (`grep`).

**Other engines.**
- DirectWrite `IDWriteTextLayout`: `HitTestPoint`, `HitTestTextPosition`, `HitTestTextRange`, `GetLineMetrics`,
  `GetClusterMetrics`.
- Core Text: `CTLineGetStringIndexForPosition`, `CTLineGetOffsetForStringIndex`.
- Skia SkParagraph: `getRectsForRange`, `getGlyphPositionAtCoordinate`, `getWordBoundary`, `getLineMetrics`.
- Pango: `pango_layout_xy_to_index`, `pango_layout_index_to_pos`.
- cosmic-text: `Buffer::hit` and `Cursor`.
- HarfBuzz: `hb_ot_layout_get_ligature_carets` reads GDEF carets.

**Who benefits.** UI and editor users. PdfPinata's text fields (its #155, a field's appearance "does not match … a
viewer's layout") and comb fields (#206, counting code units, not characters) need cluster-to-text mapping.

**Size.** Medium. The text index on `GlyphBounds`: small. Line metrics: small to medium. Hit testing, carets with
ligature carets, and bidi selection rectangles: about 800–1500 lines with tests.

**Risks.** Public API: a new result type (a laid-out text object, as DirectWrite and SkParagraph have) is the clean
shape, but it is a large proposal. Adding a `StringIndex` to `GlyphBounds` is small but changes a shipped struct.

**Recommendation: do,** starting with the text index on `GlyphBounds` and line metrics. Carets and selection follow.

### 3.4 Hyphenation

**What it is.** CSS Text 3 `hyphens` has `none`, `manual` and `auto`. With `manual`, a word breaks only at a soft
hyphen (U+00AD), and the break shows a hyphen (`hyphenate-character` in CSS Text 4: "the string that is shown
between parts of hyphenated words"). With `auto`, the engine finds breaks from a language resource, and "must only
automatically hyphenate text for which the content language is known". Liang's algorithm (TeX patterns) is the
standard method.

**Current state.**
- Lines can break after U+00AD, but no hyphen is drawn: "soft hyphens are never drawn"
  (`docs-website/docs/reference/faq.md`). U+00AD is a default ignorable (`src/PinataLabs.Typography.Unicode/UnicodeUtility.cs`
  line 255), so the shaper removes it.
- No pattern engine. `grep -i hyphen` in `src/` finds only glyph names, line-break classes and space fallback.

**Other engines.**
- Android Minikin: `libs/minikin/Hyphenator.cpp` (pattern-based), and `LineBreaker` with
  `HYPHENATION_FREQUENCY_NONE`, `NORMAL` and `FULL`.
- Pango: `pango_attr_insert_hyphens_new`.
- Patterns: the hyph-utf8 collection (`hyphenation/tex-hyphen`).

**Who benefits.** Anyone who justifies narrow columns. PdfPinata lists it as a nice-to-have, blocked only on
pattern licences (`nice-to-have-inventory.md`, user story 10).

**Size.**
- Step 1, a visible hyphen at a chosen soft-hyphen break: about 150 lines in `TextLayout.BreakLines`. The hyphen
  glyph comes from the font (U+2010, else U+002D), shaped with the word's font.
- Step 2, a Liang engine: about 300–500 lines for the trie and the pattern loader, plus about 300 lines to offer the
  extra break points to `BreakLines`. Patterns come from the caller.

**Risks.**
- Pattern licences vary. The hyphenation.org table lists 76 languages: 35 LPPL, 5 GPL, 2 LGPL, and others. US
  English (`hyph-en-us.tex`) has a permissive notice: copying "with or without modification" is permitted "provided
  the copyright notice and this notice are preserved". Bundling GPL patterns into an Apache-2.0 package is not
  acceptable. So the engine should load patterns the caller supplies, and ship none, or ship only permissive ones
  after review.
- Text extraction: PdfPinata notes that a hyphenated word must still extract whole. The layout should report
  which glyph is an inserted hyphen (for example as a `GlyphType`).
- Public API: a `Hyphens` option and a pattern-loading type need a proposal.

**Recommendation: do.** Step 1 is a small correctness gain. Step 2 removes PdfPinata's licence blocker by moving
the choice of patterns to the caller.

### 3.5 Font feature discovery and UI labels

**What it is.** An app that offers a stylistic-set menu needs the list of features in a font and their names. The
`ssXX` FeatureParams hold a UI name ID. The `cvXX` FeatureParams hold a label, a tooltip, sample text and parameter
names.

**Current state.** No public API lists a font's features. `FeatureListTable.cs` reads `featureParamsOffset` and
drops it, with the comment `// TODO: How do we use this?` (`src/PinataLabs.Typography/Tables/AdvancedTypographic/FeatureListTable.cs`
lines 132–133). `FontDescription.GetNameById` can already read a name ID.

**Other engines.** HarfBuzz: `hb_ot_layout_table_get_feature_tags`, `hb_ot_layout_language_get_feature_tags`,
`hb_ot_layout_feature_get_name_ids`.

**Who benefits.** UI and design tools. PdfPinata only after it exposes feature control.

**Size.** Small: about 200–300 lines.

**Risks.** Public API proposal. Low technical risk.

**Recommendation: do,** together with 3.2.

### 3.6 Word and sentence segmentation (UAX #29)

**What it is.** UAX #29 defines grapheme, word and sentence boundaries. Unicode publishes `WordBreakTest.txt` and
`SentenceBreakTest.txt` in `ucd/auxiliary` for 17.0.0 and 18.0.0.

**Current state.** Graphemes only. `src/PinataLabs.Typography.UnicodeTrieGenerator/Rules/` has
`GraphemeBreakProperty.txt` but no `WordBreakProperty.txt` or `SentenceBreakProperty.txt`. No word or sentence API
in the Unicode `PublicAPI` files. `TextJustification.InterWord` finds words by whitespace only (`TakesPadding` in
`TextLayout.cs`).

**Other engines.** ICU `BreakIterator` (character, word, line, sentence). Skia `Paragraph::getWordBoundary`.

**Who benefits.** Editors (double-click a word), hyphenation (it needs words), search, PdfPinata's text extraction.
It also fits the stand-alone Unicode package, which callers can use with no fonts.

**Size.** Medium: two enumerators, two tries from the generator, and two conformance tests. About 600–900 lines,
going by `SpanGraphemeEnumerator.cs` (258 lines) and `LineBreakEnumerator.cs` (688 lines).

**Risks.** The data is under the Unicode licence, which is permissive and already covers the data in use. Public API
proposal. Dictionary-based words for Thai and CJK are separate (see 3.15).

**Recommendation: do.**

### 3.7 Justification: cursive scripts, kashida and JSTF

**What it is.** CSS Text 3 `text-justify` has `auto`, `none`, `inter-word` and `inter-character`. It says
"Justification must not introduce gaps between the joined typographic letter units of cursive scripts such as
Arabic", and allows elongation instead. The OpenType `JSTF` table lists extender glyphs such as kashida, and GSUB
and GPOS lookups to turn on or off to shrink or extend a line.

**Current state.**
- `TextLayout.Justify` gives `InterCharacter` padding to every glyph except ZWJ and ZWNJ (`TakesPadding`,
  `src/PinataLabs.Typography/TextLayout.cs` around line 1490). So Arabic text set with `InterCharacter` gets gaps
  between joined letters. This goes against CSS Text 3.
- No `JSTF` parsing and no kashida insertion (`grep -i "jstf\|kashida"` finds only a comment row in
  `Tables/IFontTables.cs`).

**Other engines.**
- DirectWrite `IDWriteTextAnalyzer1`: `GetJustificationOpportunities`, `JustifyGlyphAdvances`, and
  `GetJustifiedGlyphs`, which "fills in new glyphs … such as Arabic with kashida".
- Pango `pango_layout_set_justify` notes that some scripts such as Arabic justify by extending characters.
- HarfBuzz `hb_shape_justify` (experimental) justifies by varying a variation axis.

**Who benefits.** Arabic, Persian and Urdu users. PdfPinata defers kashida.

**Size.** The cursive fix: about 30–60 lines (skip padding inside a joined run, using the joining type the Arabic
shaper already knows). Kashida with `JSTF`: about 800–1500 lines, with many font-specific cases.

**Risks.** Behavior change for `InterCharacter` (a changelog entry, no API change). Kashida needs a design for where
to insert tatweel, which has no single standard.

**Recommendation: do the cursive fix now. Kashida and JSTF: maybe later.**

### 3.8 Color fonts: COLR v1 and CPAL v1

**What it is.** COLR v1 adds a paint graph: `PaintGlyph`, `PaintSolid`, linear, radial and sweep gradients,
transforms, `PaintComposite`, and a separate `ClipList`. CPAL v1 adds palette types (light or dark background) and
name IDs for palettes and entries.

**Current state.**
- `ColrTable.cs` reads v0 layers only (`grep PaintColrLayers|ClipList|LayerList` finds nothing).
- `CpalTable.cs` reads the v1 offsets but ignores them, and both callers ask for palette 0:
  `cpal?.GetGlyphColor(0, paletteIndex)` (`StreamFontMetrics.TrueType.cs` line 223, `StreamFontMetrics.Cff.cs`
  line 148). A caller cannot pick a palette.
- `ColorFontSupport` is a `[Flags]` enum with a comment that expects more formats, so the option has room to grow.

**Other engines.**
- HarfBuzz: `hb_ot_color_has_paint`, `hb_font_paint_glyph` with `hb_paint_funcs_t`, and the palette functions
  `hb_ot_color_palette_get_count`, `_get_name_id`, `_get_flags`. (The HarfBuzz headers do not name the table
  versions. That these map to COLR v1 and CPAL v1 is inferred from the spec.)
- FreeType: `FT_Get_Color_Glyph_Paint`, `FT_Palette_Select`.
- skrifa: `ColorPainter` and `ColorGlyphFormat::ColrV1`.
- DirectWrite: `DWRITE_GLYPH_IMAGE_FORMATS_COLR_PAINT_TREE`, marked as Windows Insider Preview only.
- CSS Fonts 4: `font-palette` and `@font-palette-values`.

**Who benefits.** Emoji and icon-font users who render to images. For PDF, gradients map to PDF shadings, which
PdfPinata would have to write.

**Size.** Palette choice: about 100 lines plus a `TextOptions` property. COLR v1: about 1500–2500 lines for the paint
formats, variable paints, clip boxes and cycle limits, plus fuzzing.

**Risks.** The paint graph needs a new renderer interface with gradients, transforms and composite modes. That is a
large public API proposal. Hostile fonts can build deep or cyclic paint graphs, so the reader needs limits, as the
lookup budget of #209 has.

**Recommendation: do palette choice soon (small). COLR v1: do, after an approved API proposal.**

### 3.9 Shape-plan cache

**What it is.** HarfBuzz caches a shape plan per face, segment properties and user features
(`hb_shape_plan_create_cached`). rustybuzz has `ShapePlan` and `shape_with_plan`. cosmic-text keeps a small queue of
recent plans (`shape_plan_cache` in `src/shape.rs`, capped at 6).

**Current state.** No plan cache (`grep -i "ShapePlan\|PlanCache"` finds nothing). Each run creates a shaper
(`ShaperFactory.Create` in `GSubTable.cs` line 150 and `GPosTable.cs` line 156), and `LookupFeatures.TryGetLookups`
builds a new lookup list for each stage of each run. Glyph metrics are cached (`StreamFontMetrics.cs` lines 51–52).
`tests/PinataLabs.Typography.Benchmarks/` has one benchmark, `MeasureTextBenchmark.cs`.

**Who benefits.** Callers that shape many short runs, such as PdfPinata, which shapes per segment.

**Size.** About 200–400 lines: a key of script, language, direction and features, and an immutable plan.

**Risks.** Thread safety (fonts are shared across threads, per `docs-website/docs/reference/platforms.md`) and
memory growth. The gain is not measured.

**Recommendation: maybe later.** First add a benchmark of many short runs and profile it. Build the cache only if
planning shows up.

### 3.10 Unsafe-to-break flags in shaping output

**What it is.** HarfBuzz sets `HB_GLYPH_FLAG_UNSAFE_TO_BREAK` and `HB_GLYPH_FLAG_UNSAFE_TO_CONCAT`, which "can be used
to optimize paragraph layout, by avoiding re-shaping of each line after line-breaking". The concat flag is produced
only with `HB_BUFFER_FLAG_PRODUCE_UNSAFE_TO_CONCAT`.

**Current state.** `ShapedGlyph` has `GlyphId`, `Cluster`, `XAdvance`, `XOffset` and `YOffset`, and no flags.

**Who benefits.** Callers with their own line breaker over `TextShaper`, such as PdfPinata's layout, which today
shapes each segment again.

**Size.** Medium: about 300–600 lines. HarfBuzz sets the flag from many places in its lookups and shapers, so parity
needs care and tests.

**Risks.** Hard to test without the HarfBuzz suites (3.1). Public API change to `ShapedGlyph`.

**Recommendation: maybe later,** after 3.1.

### 3.11 Line breaking: greedy versus total-fit

**What it is.** Knuth and Plass break a whole paragraph at once to minimise badness. CSS Text 4 has
`text-wrap-style: pretty` and `balance`. Android's `LineBreaker.BREAK_STRATEGY_HIGH_QUALITY` is "whole-paragraph
optimization", implemented in Minikin's `OptimalLineBreaker.cpp`.

**Current state.** Greedy. `BreakLines` (`TextLayout.cs` line 765) ends a line when `lineAdvance + glyphAdvance >=
wrappingLength` (line 1003).

**Who benefits.** Justified text, mainly with hyphenation. Without hyphenation the gain is small.

**Size.** About 500–800 lines.

**Risks.** Slower layout. Interacts with bidi line rule L1 and fallback fonts in `BreakLines`.

**Recommendation: maybe later,** after hyphenation (3.4).

### 3.12 Letter spacing, word spacing and tab stops

**What it is.** CSS Text 3 `letter-spacing`, `word-spacing` and `tab-size`.

**Current state.** None of these in `TextOptions` (`grep "LetterSpacing|WordSpacing|TabStop"` finds nothing).
`TextOptions.TabWidth` is a fixed width per tab: "It does not align to tab stops"
(`docs-website/docs/text/wrapping-and-alignment.md`).

**Who benefits.** UI and document users. PdfPinata already writes `Tc` and `Tw` and lays out tab stops itself
(PdfPinata `docs/specs/pdfkit-text-parity.md`, `tabbed-bidirectional-lines.md`).

**Size.** Small for spacing (about 100–200 lines; letter spacing should turn off optional ligatures, which CSS
Text 3 asks of a UA **(unverified)**). Tab stops: medium.

**Risks.** Public API. Letter spacing must not open gaps in cursive scripts (same rule as 3.7).

**Recommendation: maybe later.** Useful, but the main consumer does it already.

### 3.13 Code-point coverage and system font fallback

**What it is.** A way to find a font for a character the main font lacks. Platforms do this: Core Text
`CTFontCreateForString` and `CTFontCopyDefaultCascadeListForLanguages`, DirectWrite
`IDWriteFontFallback::MapCharacters`, Skia `SkFontMgr::matchFamilyStyleCharacter` (with BCP 47 languages).
cosmic-text keeps per-platform lists in `src/font/fallback/`. CSS Fonts 4 has `unicode-range`. The OpenType `meta`
table has `dlng` and `slng`, the design and supported languages.

**Current state.**
- Fallback uses only `TextOptions.FallbackFontFamilies`, which the caller fills.
- `FontMetrics.GetAvailableCodePoints()` exists but is `internal` (`src/PinataLabs.Typography/FontMetrics.cs` line
  258).
- Linux uses a directory scan, not fontconfig (`SystemFontCollection.cs`).
- No `meta` table reader.

**Who benefits.** Apps that render user text without a fixed font list. PdfPinata chose caller-supplied fallback
(`FontFallbackList`) and left discovery to its `IFontFallback` seam.

**Size.** A public coverage query: small. A managed fallback picker over `SystemFonts`, by script, from cmap coverage
and `meta`: about 500–800 lines. Calling platform APIs: more, and it adds native interop.

**Risks.** Loading every system font's cmap costs time and memory. Platform APIs conflict with the no-native-code
goal (the macOS enumerator already uses CoreText through `DllImport`, `Native/CoreText.cs`).

**Recommendation: maybe later.** A public coverage query is a cheap first step.

### 3.14 Synthetic bold and oblique (`font-synthesis`)

**What it is.** CSS Fonts 4 `font-synthesis` lets a UA fake bold and italic. DirectWrite has
`DWRITE_FONT_SIMULATIONS_BOLD` and `_OBLIQUE`. FreeType has `FT_Outline_Embolden`, and `ftsynth.h` declares
`FT_GlyphSlot_Embolden` and `FT_GlyphSlot_Oblique`. HarfBuzz has `hb_font_set_synthetic_bold` (which also widens
advances unless `in_place`) and `hb_font_set_synthetic_slant`. swash has `Synthesis` with `embolden` and `skew`.

**Current state.** None. The FAQ says "It does not make synthetic styles"
(`docs-website/docs/reference/faq.md`).

**Who benefits.** Image renderers. PdfPinata simulates styles in PDF itself (its font-embedding gap G3).

**Size.** About 300–500 lines: an outline offset (the hard part) and a shear, plus advance changes.

**Risks.** Outline emboldening has edge cases at sharp corners. Public API on `FontStyle` matching.

**Recommendation: maybe later.**

### 3.15 Dictionary line breaking for Thai, Lao, Khmer and Myanmar

**What it is.** UAX #14 says class SA runs need "complex context analysis, often involving dictionary lookup". ICU
has dictionary support for Chinese, Japanese, Thai, Lao, Khmer and Burmese.

**Current state.** `LineBreakTailoring.SouthEastAsianAsIdeographs` allows a break between any two SA letters, with
syllable rules for Thai and Lao. No dictionary.

**Risks.** ICU's licence is Unicode-3.0, with extra BSD-style notices for `cjdict.txt`, `laodict.txt` and
`burmesedict.txt`. The terms for the Thai and Khmer word lists were not found **(unverified)**. The dictionaries add
megabytes to a package that #151 made small on purpose.

**Recommendation: maybe later,** as an optional data package.

### 3.16 BASE table and baselines

**What it is.** The OpenType `BASE` table gives baseline positions (tags `romn`, `hang`, `ideo`, `icfb`, `icft`,
`idtp`, `math`) and extents. CSS Inline 3 `dominant-baseline` and `alignment-baseline` use the font's baseline table.
HarfBuzz has `hb_ot_layout_get_baseline` and `hb_ot_layout_get_baseline_with_fallback`, which "synthesizes it if
the font does not have it".

**Current state.** Not read (only a comment row in `Tables/IFontTables.cs`).

**Who benefits.** Mixed-script lines (CJK with Latin), and PdfPinata's `XLineAlignment.Hanging` and `Ideographic`
(`pdfkit-text-parity.md` item D4), which today use the layout box.

**Size.** About 300–400 lines for the reader and the HarfBuzz fallback rules.

**Recommendation: maybe later.** Small, but no consumer asks for it.

### 3.17 Subsetting and embedding gaps

**What it is.** Two gaps on the PDF path:
- `FontSubsetter.Subset` rejects a font collection, WOFF, WOFF2 and CFF2 (`src/PinataLabs.Typography/FontSubsetter.cs`
  lines 90–116). PdfPinata extracts TTC faces itself (its gap G4).
- A variable font cannot be made static for embedding. ADR 0001 decision 10 keeps `FontProgram` at the default
  instance because "No PDF needs it". HarfBuzz's subsetter can instance: `hb_subset_input_pin_axis_location`,
  `hb_subset_input_pin_all_axes_to_default`, `hb_subset_input_set_axis_range`.

**Who benefits.** PdfPinata, once a document uses a CJK TTC or a variable font. The loaders for TTC and WOFF/WOFF2
exist, so input support is small. Instancing is large: `gvar` applied into `glyf`, and CFF2 converted to CFF.

**Recommendation: maybe later.** A face index for TTC input is cheap. Instancing waits for a consumer.

### 3.18 Bitmap color glyphs (`sbix`, `CBDT`/`CBLC`)

**What it is.** `sbix` holds PNG, JPEG or TIFF glyphs. `CBDT` holds bitmap data (formats 17–19 are PNG) and `CBLC`
locates it. FreeType loads them with `FT_LOAD_COLOR`. HarfBuzz returns the PNG with `hb_ot_color_glyph_reference_png`.
swash has `Source::ColorBitmap`.

**Current state.** Not read. The docs list both as unsupported.

**Who benefits.** Users of Apple Color Emoji and the bitmap build of Noto Color Emoji. The library would hand the PNG
bytes and a placement to the renderer, and the renderer (or a PDF writer) would draw the image.

**Size.** About 500–800 lines for both tables, and a renderer callback.

**Risks.** Public API (an image callback). Bitmaps scale badly.

**Recommendation: maybe later.** Less useful for vector and PDF output than COLR.

### 3.19 Vertical output from `TextShaper`

**Current state.** `TextShaper.Shape` takes `ShapingOptions.Direction` (a `TextDirection`) and returns no
`YAdvance`. Vertical shaping exists inside layout only.

**Who benefits.** A PDF writer that sets CJK in `/WMode 1`. PdfPinata defers vertical writing.

**Recommendation: maybe later,** when a consumer asks.

## 4. Out of scope

| Candidate | Reason |
| --- | --- |
| Rasterization and SDF | The library "does not draw pixels" (`docs-website/docs/overview.md`). FreeType has `FT_RENDER_MODE_SDF`, but SDF needs a rasterizer, which is a different product. |
| Autohinting and CFF hinting | FreeType has an auto-hinter module ("autofitter") and skrifa has `outline::autohint`. Hinting helps small text on screens, but the main output is vector and PDF, where `docs-website/docs/rendering/hinting.md` says hinting "has little benefit". Large and hard to keep in parity. |
| `SVG ` table glyphs | Needs an SVG renderer inside or beside the library. |
| OpenType `MATH` | HarfBuzz has an API (`hb-ot-math.h`), but math layout is a separate engine. No consumer. |
| AAT `morx`, `kerx`, `trak` | HarfBuzz supports "all of the AAT tables used to implement shaping". Large; affects mostly Apple system fonts, most of which also have OpenType tables. Revisit if the HarfBuzz suite (3.1) shows many real fonts that need it. |
| Graphite (`Silf`, `Glat`, `Gloc`, `Feat`) | HarfBuzz uses the native graphite2 library. A managed port is large, for few fonts. |
| Ruby and emphasis marks | CSS Ruby 1 and `text-emphasis` (CSS Text Decoration 3) are inline layout above a line breaker. They belong in a consumer's layout engine. |
| `text-combine-upright` | CSS Writing Modes 4. Fits vertical text, but needs a layout model for an upright box inside a column. No consumer. |
| STAT style naming | HarfBuzz `hb_style_get_value` reads variation axes first, then STAT, then OS/2, `head` and `post`. The library already matches faces by weight, width and slope (`FontStyleMatcher.cs`). Revisit with 3.5 if a UI needs axis value names. |
| Core 14 AFM widths | PdfPinata #374 plans to generate its own table from Adobe's AFM files. No need here. |

## 5. Open questions for the maintainer

1. Does the HarfBuzz suite gate (3.1) run in CI, or only on demand? Some `in-house` tests need AAT or Graphite and
   will be skipped.
2. For hyphenation (3.4), should the package ship no patterns, or only permissive ones such as `hyph-en-us.tex`?
3. Should layout grow a laid-out-text object (as `IDWriteTextLayout` and SkParagraph have), or should 3.3 add
   methods to `TextMeasurer`? The first is cleaner, and is a larger API proposal.
4. Is COLR v1 wanted for PDF output, or only for image output? This decides the shape of the paint interface.
5. Does PdfPinata plan to move its line breaking, hyphenation or justification into this library? That changes the
   ranks of 3.4, 3.7, 3.10, 3.11 and 3.12.
6. Is a change of `TextJustification.InterCharacter` behavior for Arabic (3.7) a fix or a breaking change for
   release notes?

## 6. Sources

### Specifications: OpenType

- COLR: https://learn.microsoft.com/en-us/typography/opentype/spec/colr
- CPAL: https://learn.microsoft.com/en-us/typography/opentype/spec/cpal
- SVG: https://learn.microsoft.com/en-us/typography/opentype/spec/svg
- sbix: https://learn.microsoft.com/en-us/typography/opentype/spec/sbix
- CBDT: https://learn.microsoft.com/en-us/typography/opentype/spec/cbdt
- JSTF: https://learn.microsoft.com/en-us/typography/opentype/spec/jstf
- MATH: https://learn.microsoft.com/en-us/typography/opentype/spec/math
- BASE: https://learn.microsoft.com/en-us/typography/opentype/spec/base
- Baseline tags: https://learn.microsoft.com/en-us/typography/opentype/spec/baselinetags
- STAT: https://learn.microsoft.com/en-us/typography/opentype/spec/stat
- Features cv01–cv99 (FeatureParams): https://learn.microsoft.com/en-us/typography/opentype/spec/features_ae
- Features ss01–ss20 (FeatureParams): https://learn.microsoft.com/en-us/typography/opentype/spec/features_pt
- GDEF (LigCaretList): https://learn.microsoft.com/en-us/typography/opentype/spec/gdef
- post: https://learn.microsoft.com/en-us/typography/opentype/spec/post
- OS/2: https://learn.microsoft.com/en-us/typography/opentype/spec/os2
- meta: https://learn.microsoft.com/en-us/typography/opentype/spec/meta

### Specifications: Apple and Graphite

- morx: https://developer.apple.com/fonts/TrueType-Reference-Manual/RM06/Chap6morx.html
- kerx: https://developer.apple.com/fonts/TrueType-Reference-Manual/RM06/Chap6kerx.html
- trak: https://developer.apple.com/fonts/TrueType-Reference-Manual/RM06/Chap6trak.html
- Graphite: https://graphite.sil.org/ and https://graphite.sil.org/graphite_techAbout.html (the table roles were
  read from a search snippet of this page, not the page text **(unverified)**)

### Specifications: Unicode

- UAX #29: https://www.unicode.org/reports/tr29/
- UAX #14: https://www.unicode.org/reports/tr14/
- Test files: https://www.unicode.org/Public/17.0.0/ucd/auxiliary/ and https://www.unicode.org/Public/18.0.0/ucd/auxiliary/
- Unicode licence: https://www.unicode.org/license.txt

### Specifications: W3C CSS

- CSS Text 3: https://www.w3.org/TR/css-text-3/
- CSS Text 4: https://www.w3.org/TR/css-text-4/
- CSS Fonts 4: https://www.w3.org/TR/css-fonts-4/
- CSS Text Decoration 3: https://www.w3.org/TR/css-text-decor-3/
- CSS Text Decoration 4: https://www.w3.org/TR/css-text-decor-4/
- CSS Ruby 1: https://www.w3.org/TR/css-ruby-1/
- CSS Writing Modes 4: https://www.w3.org/TR/css-writing-modes-4/
- CSS Inline 3: https://www.w3.org/TR/css-inline-3/

### Papers and hyphenation data

- Liang, "Word Hy-phen-a-tion by Com-put-er", 1983: https://www.tug.org/docs/liang/liang-thesis.pdf (the server
  refused automated fetches; the URL and title were confirmed through a search of tug.org only **(unverified)**)
- Knuth and Plass, "Breaking paragraphs into lines", 1981: https://doi.org/10.1002/spe.4380111102 (details confirmed
  through https://api.crossref.org/works/10.1002/spe.4380111102)
- Pattern repository: https://github.com/hyphenation/tex-hyphen
- Licence per language: https://www.hyphenation.org/
- US English patterns: https://raw.githubusercontent.com/hyphenation/tex-hyphen/master/hyph-utf8/tex/generic/hyph-utf8/patterns/tex/hyph-en-us.tex

### HarfBuzz

- Licence: https://github.com/harfbuzz/harfbuzz/blob/main/COPYING
- Shape plans: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-shape-plan.h
- Glyph and buffer flags: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-buffer.h
- Ligature carets, feature tags and name IDs, baselines: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-ot-layout.cc
  and https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-ot-layout.h
- MATH: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-ot-math.h
- Color: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-ot-color.h and https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-paint.h
- Synthetic bold and slant: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-font.cc
- AAT: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-aat-layout.cc
- Instancing: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-subset-input.cc
- `hb_shape_justify`: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-shape.cc
- Graphite2: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-graphite2.h
- Style values: https://github.com/harfbuzz/harfbuzz/blob/main/src/hb-style.cc
- In-house tests: https://github.com/harfbuzz/harfbuzz/tree/main/test/shape/data/in-house/tests
- Test README: https://github.com/harfbuzz/harfbuzz/blob/main/test/shape/README.md
- AOTS licence: https://github.com/harfbuzz/harfbuzz/blob/main/test/shape/data/aots/COPYING
- text-rendering-tests licence: https://github.com/harfbuzz/harfbuzz/blob/main/test/shape/data/text-rendering-tests/COPYING

### Other engines

- rustybuzz `ShapePlan`: https://docs.rs/rustybuzz/latest/rustybuzz/struct.ShapePlan.html
- rustybuzz `shape_with_plan`: https://docs.rs/rustybuzz/latest/rustybuzz/fn.shape_with_plan.html
- FreeType auto-hinter: https://freetype.org/freetype2/docs/reference/ft2-auto_hinter.html
- FreeType COLR v1 paint: https://freetype.org/freetype2/docs/reference/ft2-layer_management.html
- FreeType palettes: https://freetype.org/freetype2/docs/reference/ft2-color_management.html
- FreeType SDF and `FT_LOAD_COLOR`: https://freetype.org/freetype2/docs/reference/ft2-glyph_retrieval.html and
  https://freetype.org/freetype2/docs/reference/ft2-properties.html
- FreeType emboldening: https://freetype.org/freetype2/docs/reference/ft2-outline_processing.html and
  https://raw.githubusercontent.com/freetype/freetype/master/include/freetype/ftsynth.h
- ICU boundary analysis: https://unicode-org.github.io/icu/userguide/boundaryanalysis/
- ICU licence: https://github.com/unicode-org/icu/blob/main/LICENSE
- DirectWrite `IDWriteTextLayout`: https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nn-dwrite-idwritetextlayout
- DirectWrite font fallback: https://learn.microsoft.com/en-us/windows/win32/api/dwrite_2/nn-dwrite_2-idwritefontfallback
  and https://learn.microsoft.com/en-us/windows/win32/api/dwrite_2/nn-dwrite_2-idwritefontfallbackbuilder
- DirectWrite justification: https://learn.microsoft.com/en-us/windows/win32/api/dwrite_1/nn-dwrite_1-idwritetextanalyzer1
- DirectWrite glyph image formats: https://learn.microsoft.com/en-us/windows/win32/api/dcommon/ne-dcommon-dwrite_glyph_image_formats
- DirectWrite simulations: https://learn.microsoft.com/en-us/windows/win32/api/dwrite/ne-dwrite-dwrite_font_simulations
- Core Text (`CTFontCreateForString`, `CTFontCopyDefaultCascadeListForLanguages`, `CTLineGetStringIndexForPosition`,
  `CTLineGetOffsetForStringIndex`): https://developer.apple.com/documentation/coretext (read through Apple's JSON
  documentation endpoint; only the summaries were checked)
- Skia SkParagraph: https://github.com/google/skia/blob/main/modules/skparagraph/include/Paragraph.h
- Skia font fallback: https://github.com/google/skia/blob/main/include/core/SkFontMgr.h
- Android `LineBreaker`: https://developer.android.com/reference/android/graphics/text/LineBreaker
- Minikin optimal breaker: https://android.googlesource.com/platform/frameworks/minikin/+/refs/heads/main/libs/minikin/OptimalLineBreaker.cpp
- Minikin hyphenator: https://android.googlesource.com/platform/frameworks/minikin/+/refs/heads/main/libs/minikin/Hyphenator.cpp
- Pango: https://docs.gtk.org/Pango/func.attr_insert_hyphens_new.html,
  https://docs.gtk.org/Pango/method.Layout.xy_to_index.html,
  https://docs.gtk.org/Pango/method.Layout.index_to_pos.html,
  https://docs.gtk.org/Pango/method.Layout.set_justify.html
- skrifa color: https://github.com/googlefonts/fontations/blob/main/skrifa/src/color/mod.rs
- skrifa autohint: https://github.com/googlefonts/fontations/blob/main/skrifa/src/outline/mod.rs
- swash `Synthesis`: https://docs.rs/swash/latest/swash/struct.Synthesis.html
- swash glyph sources: https://docs.rs/swash/latest/swash/scale/enum.Source.html
- cosmic-text: https://github.com/pop-os/cosmic-text/blob/main/src/buffer.rs,
  https://github.com/pop-os/cosmic-text/blob/main/src/cursor.rs,
  https://github.com/pop-os/cosmic-text/tree/main/src/font/fallback,
  https://github.com/pop-os/cosmic-text/blob/main/src/shape.rs

### This repository and its consumer

- Public API: `src/PinataLabs.Typography/PublicAPI.Shipped.txt`, `src/PinataLabs.Typography.Unicode/PublicAPI.Shipped.txt`,
  `src/PinataLabs.Typography.Unicode/PublicAPI.Unshipped.txt`
- `CHANGELOG.md`, `README.md`, `GLOSSARY.md`, `docs/adr/0001-variable-font-instances.md`, `docs/specs/`
- `docs-website/docs/` (FAQ, color fonts, hinting, OpenType features, measuring text, wrapping and alignment)
- Issues: `gh -R PinataLabs/Typography issue list --state all`
- PdfPinata specs read with `gh api repos/PinataLabs/PdfPinata/contents/docs/specs/...`: `text-shaping-and-bidi.md`,
  `typography-font-programs.md`, `nice-to-have-inventory.md`, `line-breaking.md`, `font-embedding-gaps.md`,
  `pdfkit-text-parity.md`, `tabbed-bidirectional-lines.md`; and PdfPinata issues #155, #206, #370, #374, #381, #388
