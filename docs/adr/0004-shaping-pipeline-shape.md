---
status: accepted
---

# The shape of the shaping pipeline and of bidi line ordering

Shaping is spread over several places that each rebuild the same inputs. This ADR settles four internal changes: one shaping context, one shape plan per run, one text shaper behind the three callers, and one line-ordering module. The terms are defined in `GLOSSARY.md` under Shaping. None of the changes alters output or the public API.

## Context

- The inputs of shaping come from `TextOptions`. That type also holds render settings (`Dpi`, `HintingMode`, `Font`, `ColorPalette`) that shaping never reads. Layout makes a `ForShaping` copy for each text run (`TextRun.SetShapingOptions`). `TextShaper` converts its `ShapingOptions` into a new `TextOptions` (`TextShaper.CreateTextOptions`). `SoftHyphens` clones the run's options and changes the script.
- The glyph collections hold the user's `TextOptions`, and the runs hold their own copies. Some code reads the user's options where it means the run's: `DefaultShaper` for the fractions language, `ShapingRunEnumerator` for the script override, and `FallbackMarkPositioner` for the whole options.
- `ShapingRunEnumerator` ends a script run where the options object changes. Run splitting therefore depends on the identity of the per-run copy.
- `ShaperFactory.Create` runs at six places for one run: `StreamFontMetrics`, `GPosTable`, `GSubTable` twice, `FallbackMarkPositioner` and `KerningTable`. GSUB and GPOS each build a shaper and call `Plan` on it.
- `DefaultShaper.AddFeature` does two jobs in one call: it tags glyphs with a feature, and it adds the feature to the stage list. It has about 108 call sites in 7 shapers. A feature that is already planned is tagged and not staged again, so a second `Plan` on the same shaper only tags. Planning does not change the glyph buffer; the stage actions that do run during GSUB.
- Layout (`TextLayout.ProcessText` with `FontRunShaper.Shape`), `TextShaper.Shape` and `SoftHyphens` each drive shaping with their own copy of the cursor, fallback and post-pass order (`UpdatePositions`, `HideDefaultIgnorables`, `ApplyStretch`). They differ in what they pass: directions, runs, fallback fonts and colour font support. `LayoutFeaturesTests` pins the difference between layout and `TextShaper`.
- Bidi line ordering exists twice. `BidiParagraph` orders UTF-16 runs and has conformance tests against `BidiTest.txt` and `BidiCharacterTest.txt`. `TextLine.OrderVisually` orders glyphs with its own L1 call and `LinearReOrder`, and has no conformance test. The two disagree on a joiner between two levels: `BidiParagraph` moves it to the run after it when the next character joins backward, and layout keeps it with the run before it.

## Decision summary

- A **shaping context** holds what shaping reads, and nothing that only rendering reads. The collections and the shapers take it in place of `TextOptions`.
- A **shape plan** is the shaper after its first `Plan` call. One is made for each run and shared by GSUB, GPOS, kern and fallback mark placement.
- A **text shaper** is the one internal step behind layout, `TextShaper` and `SoftHyphens`.
- **Line ordering** is one module in `PinataLabs.Typography.Unicode`, in code points, behind `BidiParagraph` and `TextLine`.
- All four are internal. The `PublicAPI` files do not change, `known-failures.txt` does not change, and the full suite passes at each commit on Release net10.0 and Debug net8.0. A divergence that the work finds becomes an issue, not a fix inside the refactor.

## Decisions

### 1. The shaping context

- It holds the resolved features (enabled, disabled, kerning mode), the run's language, the script override, the layout mode, whether fallback fonts exist, and the colour font support. Glyph creation during shaping reads the last two, so they are in the same object.
- Layout makes one per text run and keeps the dedupe of `SetShapingOptions` on language and resolved features. A context is the same object exactly where today's copy is, so runs split where they split today. Equality by value would merge runs and is out of scope.
- `TextShaper` makes one from `ShapingOptions`. `SoftHyphens` takes the context of the word's run and replaces the script.
- `TextOptions.ForShaping`, `TextRun.ShapingOptions` and `TextShaper.CreateTextOptions` are deleted in the same change.
- The reads of the user's options in `ShapingRunEnumerator` and `FallbackMarkPositioner` move to the run's context. The fractions read in `DefaultShaper` is a bug, fixed first in its own change with a test, so the context carries only the run's language.

### 2. The shape plan

- The plan is the shaper after its first `Plan` call. Later calls on the same run only tag the glyphs that GSUB produced. A debug assert fails if a feature would start a new stage after planning, so the plan cannot change by accident.
- **We do not split `AddFeature`** into a planning half and a tagging half as HarfBuzz splits its plan from its masks. The split touches every shaper. Reuse of plans between texts does not need it, because a plan that is used again only tags.
- A font keeps the plans of earlier texts for the next ones (`ShapePlanPool`). Until this was added, a plan was made once for each run. The benchmark that this needed shows that a short word takes about a quarter less time with it.
  - **A plan is lent, not shared.** The shaper holds state while it shapes, so a call takes a plan out of the pool and puts it back when the text is shaped. Two threads that need the same plan at once each have their own. A call that throws does not put its plans back.
  - **The key** is the font, the script, the direction, the upright flag, the language, the layout mode, and the resolved features in order. The font is in the key because each font, and each instance of a variable font, has its own pool. The script tag of the GSUB table follows from the font and the script. Fallback fonts and color font support are not in the key, because a shaper reads them from the glyph collection and not from its plan. A shaper must not keep its shaping context, which is that of the first text. An input that a shaper starts to keep must go into the key.
  - **The pool has 16 places.** A full pool takes only one in 16 of the plans that come back. Text with many different options would otherwise replace plans all the time and seldom find one, which made it slower than no pool.
  - The plan also keeps the GSUB lookups of each stage, the GPOS lookups, and the feature lists of the glyphs, which about half of the gain comes from.
- Each GSUB and GPOS table keeps the lookups that it selected for a feature set (`LookupCache`), which is not a cache of plans. Selecting them was half the time of shaping a word (#384), and it depends only on the table and on the features, the script, the language and the required-feature flag, which are the key. A new plan takes its lookups from there.
- If GPOS runs do not line up with GSUB runs, the plan is found by its key for each GPOS run.

### 3. The text shaper

- It takes the text, the runs with their contexts, the bidi runs and the fallback fonts, and returns the positioned glyphs. It owns the cursors, font fallback, positioning for each font, marks across fonts, `HideDefaultIgnorables` and `ApplyStretch`.
- `TextShaper.Shape` passes one direction, one run, no fallback fonts and no colour font support, and keeps its reversal of RTL output. `SoftHyphens` passes one run with the user's layout mode and fallback fonts.

### 4. Line ordering

- The module takes the levels before L1, the code-point range of the line and the paragraph level. It applies L1 to a copy and returns the runs of the line in visual order, each with its code-point range and level. L2 is the reversal that `BidiParagraph` uses now; `LinearReOrder` is deleted. A caller can also run the two rules apart. `TextLine` does, because it changes the levels of some glyphs between them, and a code point without a glyph must not split a run.
- `BidiParagraph` maps UTF-16 code units to code points. `TextLine` maps glyphs and keeps the rules that only glyphs have: a ligature takes the level of its first code point, a hyphen that replaces a soft hyphen takes the level before it, an upright glyph in vertical mixed text moves up one level, caret levels are stored, and a left-to-right paragraph skips ordering.
- The joiner rule is in the module, and both adapters apply it between L1 and L2 (#358). A ZWNJ or ZWJ goes with the character before it, or with the character after it when that one joins backward. Rule X9 removes a joiner, so UAX #9 leaves its place open. We keep the rule that `BidiParagraph` already documented, because a caller of `TextItemizer` shapes each run on its own, and a ZWJ in the run before an Arabic letter does not reach the letter.
- The first commit runs the `BidiCharacterTest.txt` ordering cases through layout. Cases that fail become issues and known exceptions.

## Consequences

- Shaping reads its inputs from one type, and a new input is added in one place.
- GSUB and GPOS share one plan per run, and later texts use it again. `Plan` still runs for each of them, but after the first time it only tags.
- Layout's bidi ordering gets the conformance test that `BidiParagraph` already has.
- No tests are written against the context or plan types. `ShapePlanReuseTests` compares texts in a font that shaped other texts with the same texts in a new font. The HarfBuzz shaping suite, `LayoutFeaturesTests`, `ScriptRunContextTests` and `TextShaperTests` are the gate. Each change to shaping carries a benchmark with alternating rounds and medians.
- The work is five pull requests: the fractions fix, the context, the plan, the text shaper, and line ordering. The first four land in that order. Line ordering does not depend on them.
