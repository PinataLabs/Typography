---
status: accepted
---

# Laid-out text, hit testing, carets and selection

Issue #262 asks for hit testing, caret positions and selection rectangles. Each of these queries needs the finished layout of the text. This ADR settles whether a public result of one layout exists, what it holds, and how the queries behave at ligatures, at bidi boundaries and in vertical text. The implementation issues follow once the maintainer accepts it.

## Context

- Every public measuring call runs a full layout. `TextMeasurer.MeasureAdvance`, `MeasureSize`, `MeasureBounds`, the three `TryMeasureCharacter*` methods and `CountLines` each call `TextLayout.GenerateLayout`, which itemizes, runs bidi, shapes, breaks lines and positions every glyph. `TextRenderer.RenderText` runs it again. An editor that draws the text, then measures it, then answers a mouse move pays for three layouts.
- `TextLayout` is the internal static class that does the layout. The name is taken.
- `GenerateLayout` returns `IReadOnlyList<GlyphLayout>`. `GlyphLayout` is an internal struct with the glyph, its pen and box locations, its advance, its layout mode and `IsStartOfLine`. It has no text index, no bidi level and no line number.
- The internal `TextLine.GlyphLayoutData` has `GraphemeIndex` and `Offset`. `Offset` is a code-point index, not a UTF-16 index. `TextLine.OrderVisually` reads the resolved bidi levels for each glyph and then drops them.
- #254 (PR #289) adds `GraphemeIndex` and `StringIndex` to `GlyphBounds`, and `TextMeasurer.GetLineMetrics`, which returns `LineMetrics[]`. Its `LineMetrics` gives a UTF-16 range and a grapheme range for each line, the ascender, the descender, the line height, `Start` and `Extent`. `Ascender + Descender == LineHeight`, and the baseline is at `Start.Y + Ascender`. To fill `GlyphBounds`, #254 carries the two indices through `GlyphLayout`, and each glyph keeps its own cluster. This ADR builds on those fields.
- `CountLines` counts only the lines that hold a glyph, so for `"a\n\nb"` it returns 2 where `GetLineMetrics` returns 3 (#287).
- GDEF ligature carets are read only in part. `LigatureCaretList.Load` reads the coverage table and the `LigGlyph` offsets, but it passes each `LigGlyph` offset to `LigatureGlyph.Load` without adding the offset of the list. The offsets in the font are from the start of the `LigCaretList` table, so the reader seeks to the wrong place in any font whose list does not start at offset 0 of GDEF. `LigatureGlyph` keeps the `CaretValue` offsets and never reads the `CaretValue` tables. Nothing reads `GlyphDefinitionTable.LigatureCaretList`. This was found by reading the code and has not been run.
- `TextOptions` is a mutable class. `TextLayout.BuildTextRuns` already copies the caller's `TextRun` objects before it uses them.

The parity references are DirectWrite `IDWriteTextLayout` (`HitTestPoint`, `HitTestTextPosition`, `HitTestTextRange`, `GetLineMetrics`, `GetClusterMetrics`), Skia's SkParagraph (`getGlyphPositionAtCoordinate`, `getRectsForRange`, `getLineMetrics`), Core Text (`CTLineGetStringIndexForPosition`, `CTLineGetOffsetForStringIndex`) and HarfBuzz `hb_ot_layout_get_ligature_carets`.

## Decision summary

- `TextMeasurer.Layout(text, options)` returns `LaidOutText`, an immutable result. Layout runs once, and any number of queries reuse it.
- `LaidOutText` gives the measurements that the static methods give today, the line metrics from #254, and three queries: `HitTest`, `GetCaretPosition` and `GetSelectionRectangles`.
- The static `TextMeasurer` methods become one-line wrappers over `Layout`. `TextRenderer` renders a `LaidOutText` without a second layout.
- Text positions follow DirectWrite: a UTF-16 index and a flag for the leading or trailing edge. Carets stop at grapheme boundaries. Inside a ligature they use the GDEF carets, or else divide the ligature's advance evenly.
- Selection rectangles split at line breaks and wherever the selected text is not visually contiguous, which happens at bidi level changes.

## Decisions

### 1. `LaidOutText` is the public result of one layout

```csharp
public static class TextMeasurer
{
	public static LaidOutText Layout(ReadOnlySpan<char> text, TextOptions options);
	public static LaidOutText Layout(string text, TextOptions options);
	// the existing methods stay, as decision 2 says
}

public sealed class LaidOutText
{
	// No public constructor.
	public int TextLength { get; }                               // UTF-16 length of the text that was laid out

	public FontRectangle Advance { get; }                        // as TextMeasurer.MeasureAdvance
	public FontRectangle Size { get; }                           // as TextMeasurer.MeasureSize
	public FontRectangle Bounds { get; }                         // as TextMeasurer.MeasureBounds

	public ReadOnlySpan<LineMetrics> Lines { get; }              // as #254's GetLineMetrics
	public ReadOnlySpan<GlyphBounds> CharacterAdvances { get; }  // as TryMeasureCharacterAdvances
	public ReadOnlySpan<GlyphBounds> CharacterSizes { get; }     // as TryMeasureCharacterSizes
	public ReadOnlySpan<GlyphBounds> CharacterBounds { get; }    // as TryMeasureCharacterBounds

	public TextHit HitTest(Vector2 point);
	public CaretPosition GetCaretPosition(int stringIndex, bool trailing);
	public FontRectangle[] GetSelectionRectangles(int stringIndex, int length);
}

public readonly struct TextHit : IEquatable<TextHit>
{
	public int StringIndex { get; }     // UTF-16 index of the first character of the grapheme that was hit
	public bool IsTrailing { get; }     // true when the point is on the trailing half of that grapheme
	public bool IsInside { get; }       // true when the point is inside a line box and inside the line's extent
	public int LineIndex { get; }
}

public readonly struct CaretPosition : IEquatable<CaretPosition>
{
	public Vector2 Start { get; }       // the caret is the segment from Start to End
	public Vector2 End { get; }
	public int LineIndex { get; }
	public bool IsRightToLeft { get; }  // the reading direction of the grapheme the caret belongs to
}
```

Every coordinate is in pixels at `TextOptions.Dpi`, in the space of `GlyphBounds.Bounds`. `TextOptions.Origin` is already applied, as it is for `CharacterBounds` today.

The name `LaidOutText` says that the object is a result, and it avoids the internal `TextLayout`. It is not a paragraph, because one `LaidOutText` can hold many paragraphs.

The three `Character*` properties keep the names of the static methods they replace, so each wrapper maps to one property. The outline in #262 called the ink bounds `Glyphs`. This ADR uses `CharacterBounds` instead, and it adds the two siblings.

`GetCaretPosition` takes `bool trailing`, as DirectWrite's `HitTestTextPosition` takes `isTrailingHit`. `HitTest` returns the same pair, so a caller passes `hit.StringIndex` and `hit.IsTrailing` straight into `GetCaretPosition`.

`CaretPosition` is a segment, not a point and a height as the outline in #262 had it. A segment covers horizontal lines, where the caret is vertical, and vertical lines, where the caret is horizontal, with no flag for the caller to test.

Rejected alternatives:

- **Static per-call methods: `TextMeasurer.HitTest(text, options, point)` and the others.** Each call lays the text out again. An editor calls hit testing on every mouse move and caret placement on every key, so a 2,000-character paragraph would be shaped and broken into lines dozens of times a second. DirectWrite and SkParagraph keep a layout object for this reason.
- **A mutable layout object, as `IDWriteTextLayout` is, with setters for font size and other properties over ranges.** Each setter must invalidate cached results, and a shared object becomes unsafe across threads. A new `Layout` call after an edit is simpler, and layout is the expensive part either way.
- **Rename the internal `TextLayout` and call the public type `TextLayout`.** The rename touches every internal call site for a name that reads as the process, not the result.
- **Expose `IReadOnlyList<GlyphLayout>`.** `GlyphLayout` holds internal layout state such as `PenLocation` and `BoxLocation`. Making it public freezes that state as API.
- **`IReadOnlyList<T>` properties instead of `ReadOnlySpan<T>`.** The existing `TryMeasureCharacter*` methods return `ReadOnlySpan<GlyphBounds>`. Spans keep the wrappers free of copies and match the shipped API.

### 2. The existing API becomes wrappers over `LaidOutText`

```csharp
public static FontRectangle MeasureAdvance(ReadOnlySpan<char> text, TextOptions options) => Layout(text, options).Advance;
public static int CountLines(ReadOnlySpan<char> text, TextOptions options) => Layout(text, options).Lines.Length;
public static LineMetrics[] GetLineMetrics(ReadOnlySpan<char> text, TextOptions options) => Layout(text, options).Lines.ToArray();
```

Each static method keeps its signature. Each keeps its result too, except `CountLines`. It now counts blank lines between line breaks, so it equals `GetLineMetrics(...).Length`. This is the fix for #287, and the CHANGELOG records it under Changed. `TryMeasureCharacterSizes` lays out at the zero origin today, so its wrapper copies the options with `Origin` set to zero before it calls `Layout`.

`LaidOutText` computes each measurement on first use and caches it. A wrapper that reads `Advance` does not pay for `CharacterBounds`. The wrappers therefore cost one layout plus the one measurement they read, which is what the static methods cost today. The benchmark in `tests/PinataLabs.Typography.Benchmarks/MeasureTextBenchmark.cs` checks this before and after the change.

`TextRenderer` and the extension method gain overloads:

```csharp
public void RenderText(LaidOutText text);                                                    // TextRenderer
public static void RenderTextTo(IGlyphRenderer renderer, LaidOutText text);                 // TextRenderer
public static IGlyphRenderer Render(this IGlyphRenderer renderer, LaidOutText text);        // IGlyphRendererExtensions
```

`RenderText(ReadOnlySpan<char>, TextOptions)` becomes `RenderText(TextMeasurer.Layout(text, options))`. A `LaidOutText` renders with the options it was laid out with: the DPI, the hinting mode and the color font support. A caller that wants the text at another place sets `TextOptions.Origin` before layout, or transforms in its renderer.

### 3. `LaidOutText` is immutable and safe to share across threads

`Layout` copies what it keeps. It copies the text into a `string`, copies `TextOptions` with the `TextOptions(TextOptions)` constructor, and keeps the text runs that `BuildTextRuns` already copied. A caller that changes its `TextOptions` or its `TextRun` objects after `Layout` returns does not change the result.

Every field is set in the constructor except the cached measurements. Each cache is filled with `LazyInitializer.EnsureInitialized` on a reference field. Two threads that race on the first read both compute the same array, and one assignment wins. No lock is needed, and every query is a read. The font metrics that the glyphs reference are already safe across threads, as `ConcurrentRenderingTests` checks.

### 4. Memory

`LaidOutText` keeps, for each glyph:

- the `GlyphLayout` entry, which with #254's two indices and this ADR's bidi level and line index is about 90 bytes;
- after first use, one `GlyphBounds` of 28 bytes in each of the three `Character*` arrays.

It also keeps the text at 2 bytes for each UTF-16 unit, one `LineMetrics` for each line, and a reference to each `Font` the text uses. The sizes are estimated from the field lists and have not been measured. A 10,000-character document is then about 0.9 MB before any `Character*` array is read, and about 1.8 MB with all three filled.

The result holds its fonts alive. A caller that keeps many `LaidOutText` objects keeps their fonts loaded, as it would by keeping the `TextOptions`.

Rejected alternative:

- **Keep only the line table and lay out a line again on each query.** Line layout depends on the shaping of the whole paragraph, on bidi reordering and on justification, so a line cannot be rebuilt alone. The saving is small for the text sizes that an editor or a form field holds.

### 5. Carets stop at grapheme boundaries and use the GDEF ligature carets

`GetCaretPosition(stringIndex, trailing)` works in four steps.

1. **Snap.** The library moves `stringIndex` back to the start of its grapheme. An index equal to `TextLength` is the trailing edge of the last grapheme. An index below 0 or above `TextLength` throws `ArgumentOutOfRangeException`.
2. **Find the cluster.** The library finds the glyph cluster that holds the grapheme. A cluster can hold several graphemes when the font forms a ligature across them, as `f` and `i` in an `fi` ligature.
3. **Find the edge inside the cluster.** A cluster of one grapheme has its leading edge at the start of its advance in the reading direction, and its trailing edge at the end. A cluster of n graphemes needs n - 1 inner positions:
   - The library reads them from the GDEF `LigCaretList` for the cluster's ligature glyph when the font has n - 1 carets for it. Format 1 gives a coordinate. Format 2 gives a contour point of the unhinted outline. Format 3 gives a coordinate plus a device table, and the library adds the delta of a `VariationIndex` device table at the instance's coordinates, as ADR 0001 does for GPOS. It ignores device tables that give deltas for each ppem, as it does in GPOS.
   - Otherwise the library divides the ligature's advance evenly among its graphemes.
   - The GDEF chapter lists the carets of a `LigGlyph` in increasing coordinate order. In right-to-left text the first grapheme is at the right, so the library takes the carets from the right end.
4. **Make the segment.** In a horizontal line the caret runs from the top of the line box to the bottom, at the edge's x position. In a vertical line it runs across the column, at the edge's y position. The line box is `Start` and the cross-axis size from the line's `LineMetrics`.

A hard line break gives its grapheme no width, so both of its edges are at the end of its line. The caret at `TextLength` of text that ends in a hard line break is the exception. An editor types on the empty line after the break, and DirectWrite places the caret there. That line is not in `Lines`, which still ends with the line that holds the break, as #287 settled. The caret is one line height past the last line in the direction that the layout stacks lines, at the start edge of the new paragraph, which reads left to right unless `TextOptions.TextDirection` says otherwise, and its `LineIndex` is `Lines.Length`. A character that the font deletes, or the hyphen that a break adds to a word, takes no part of the width of the grapheme it follows or belongs to.

The leading and trailing edges follow DirectWrite. The leading edge of a grapheme is the edge where reading begins. In left-to-right text that is the left edge, and in right-to-left text it is the right edge.

At a bidi boundary, one logical position has two visual positions. Take "abc" followed by Hebrew "אבג" in a left-to-right paragraph. The position after "c" is the trailing edge of "c", at the right end of "abc". It is also the leading edge of "א", at the right end of the Hebrew run, which is visually further right. `GetCaretPosition(2, trailing: true)` gives the first. `GetCaretPosition(3, trailing: false)` gives the second. The library does not choose between them. The caller keeps the affinity, as Core Text's split caret and DirectWrite's trailing flag let it. A caller that wants the split caret of Core Text draws both.

### 6. `HitTest` returns the nearest grapheme edge

`HitTest(point)` works in three steps.

1. **Pick the line.** It picks the line whose box contains the point on the cross axis. Above the first line it picks the first line, and below the last line it picks the last line. Between two line boxes, when line spacing leaves a gap, it picks the nearer line.
2. **Pick the grapheme.** Along the line it picks the grapheme whose box contains the point. Before the start of the line it picks the visually first grapheme, and past the end it picks the visually last grapheme. Inside a ligature, the caret positions from decision 5 divide the cluster into grapheme boxes.
3. **Pick the edge.** `IsTrailing` is true when the point is past the middle of the grapheme box in the grapheme's reading direction.

`IsInside` is false when step 1 or step 2 had to clamp.

A line that ends in a hard line break gives the break character no box. A point past the end of such a line returns the break character with `IsTrailing` false, so the caret goes before the break. DirectWrite does the same.

Trailing white space at a soft line break keeps its advance. A point over it hits the space.

Rejected alternative:

- **Hit test on glyph boxes, as the `Character*` arrays give them.** A ligature is one glyph with several graphemes, and a mark glyph overlaps its base. Graphemes are the unit a caret moves by, so hit testing works on graphemes.

### 7. Selection rectangles split where the selection is not contiguous on screen

`GetSelectionRectangles(stringIndex, length)` snaps both ends to grapheme boundaries, as decision 5 does. Then it handles each line that the range touches:

1. It takes the graphemes of the line that fall inside the range.
2. It sorts them in visual order. That is the order `TextLine.OrderVisually` gives, which this ADR keeps on each `GlyphLayout` as the bidi level.
3. It merges visually adjacent graphemes into spans. In mixed-direction text, a logical range can cover two pieces of a line that are not next to each other.
4. It returns one rectangle for each span. A rectangle covers the full line box on the cross axis, and from the first edge of the span to the last edge on the line axis.

A grapheme inside a ligature uses the caret positions from decision 5 as its edges, so a selection that covers half of an "ffi" ligature covers part of its glyph.

The rectangles come back in logical order of their first character. A hard line break adds no rectangle. A `length` of 0 returns an empty array. A range outside the text throws `ArgumentOutOfRangeException`.

Rejected alternative:

- **One rectangle for each line, from the first selected edge to the last.** In mixed-direction text that covers characters that are not selected, which is the defect #262 asks to avoid.

### 8. Vertical text uses the same rules along the column

In `LayoutMode.VerticalLeftRight` and `VerticalRightLeft`, a line is a column. The line axis is y, and the cross axis is x.

- `HitTest` picks the column by x and the grapheme by y.
- A caret is a horizontal segment across the column.
- A selection rectangle covers the full column width and runs along y.

In the `VerticalMixed` modes, a run of rotated text, such as Latin set sideways, still advances along y. Its edges come from its advance along the column, so the same rules apply. A rotated run's reading direction runs down the column, as it does for upright text, so its leading edge is at the top.

`LayoutMode.HorizontalBottomTop` stacks lines upward. Step 1 of `HitTest` uses the line boxes as they are placed, so it needs no special case.

## Consequences

- The public API gains `TextMeasurer.Layout`, `LaidOutText`, `TextHit`, `CaretPosition` and three render overloads. Nothing is removed, and no shipped signature changes.
- The static measuring methods keep their results. Internally they call `Layout`.
- `GlyphLayout` gains a bidi level and a line index, next to #254's two indices.
- `LigatureCaretList` is fixed and finished. The `CaretValue` tables are read, and the offset of each `LigGlyph` is taken from the start of the list.
- An editor lays the text out again after each edit. Incremental layout of one changed paragraph is out of scope for this ADR. It can be added later, behind the same `LaidOutText` type.
- PdfPinata's text and comb fields can map each glyph cluster to its text through `CharacterBounds` and `Lines`, without its own layout.

## Implementation issues

Each issue updates `PublicAPI.Unshipped.txt` and `CHANGELOG.md` where it changes the public API.

### A. `LaidOutText` and the wrappers

Add `TextMeasurer.Layout`, `LaidOutText` with its measurement properties and `Lines`, and the lazy caches. Make the static `TextMeasurer` methods and `TextRenderer` wrappers over it, and add the three render overloads. Show with the benchmark that `MeasureAdvance`, `MeasureBounds` and `CountLines` cost no more than before. `CountLines` then counts blank lines, which closes #287. Test that a `LaidOutText` does not change when the caller changes its `TextOptions` or `TextRun` objects after `Layout`, and that concurrent reads of every property give equal results.
Depends on: #254.

### B. GDEF ligature carets

Fix the `LigGlyph` offset in `LigatureCaretList.Load`. Read the `CaretValue` tables in formats 1, 2 and 3, and apply `VariationIndex` deltas through the GDEF variation store from ADR 0001. Add an internal lookup that returns the carets of a glyph. Compare the carets with HarfBuzz's `hb_ot_layout_get_ligature_carets` on a font generated under `tests/tools/` that uses all three formats, in both directions, and at two variation instances.
Depends on: nothing. It can run beside A.

### C. Caret positions

Keep the bidi level and the line index on each `GlyphLayout`. Add `CaretPosition` and `GetCaretPosition`, with grapheme snapping, the ligature carets from B, the even split, the leading and trailing edges, and vertical lines. Test the bidi example of decision 5, an "ffi" ligature with and without GDEF carets, a combining mark, an emoji ZWJ sequence, and a vertical line.
Depends on: A, B.

### D. Hit testing

Add `TextHit` and `HitTest`, with the clamping rules, hard line breaks and ligature components from decision 6. Test that `GetCaretPosition` of every hit lands within half a grapheme of the hit point for points inside the text.
Depends on: C.

### E. Selection rectangles

Add `GetSelectionRectangles`, with visual spans, partial ligatures and vertical lines. Test a range across a bidi boundary that gives two rectangles on one line, a range across a line break, and a half-selected ligature.
Depends on: C.

### F. Documentation

#254 already updated `docs-website/docs/text/measuring-text.md` to map glyphs by `StringIndex`. Add a page on hit testing, carets and selection that shows the editor loop: lay out once, then hit test, place the caret and draw the selection from the same `LaidOutText`.
Depends on: D, E.
