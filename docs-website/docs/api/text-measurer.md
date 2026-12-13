---
title: TextMeasurer
description: API reference for TextMeasurer, LaidOutText, GlyphBounds, LineMetrics, CaretPosition and TextHit.
---

Namespace: `PinataLabs.Typography`. Guides: [Measuring text](../text/measuring-text.md),
[Hit testing and selection](../text/hit-testing-and-selection.md).

## TextMeasurer

`public static class TextMeasurer`

Lays out text and measures it. Every method has an overload that takes `string` and one that takes
`ReadOnlySpan<char>`. All results are in pixels at `options.Dpi`.

| Method | Returns |
| --- | --- |
| `MeasureAdvance(text, options)` | The logical size of the text: the advances of the glyphs and the line heights. The position is `(0, 0)`. Rounded up to whole pixels. |
| `MeasureSize(text, options)` | The size from the top-left of the layout to the far edge of the ink. The position is `(0, 0)`. Rounded up to whole pixels. |
| `MeasureBounds(text, options)` | The ink box of the text, at its real position, including `Origin` and alignment. Not rounded. |
| `CountLines(text, options)` | The number of lines after wrapping and line breaks. A blank line between two line breaks counts, so the result equals `GetLineMetrics(text, options).Length`. |
| `Layout(text, options)` | Lays the text out once and returns a `LaidOutText` that gives every measurement below without another layout. |
| `GetLineMetrics(text, options)` | A `LineMetrics` for each line, in the order of the text. |
| `TryMeasureCharacterAdvances(text, options, out ReadOnlySpan<GlyphBounds> advances)` | The advance of each glyph. Positions are `(0, 0)`. |
| `TryMeasureCharacterSizes(text, options, out ReadOnlySpan<GlyphBounds> sizes)` | The size of each glyph, from its origin to the edge of its ink. Positions are `(0, 0)`. |
| `TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds)` | The ink box of each glyph, at its real position. |

The `TryMeasure...` methods give one entry for each glyph after shaping, which is not always one
for each character. They return `false` and an empty span when there are no glyphs.

Empty text measures as `FontRectangle.Empty`.

Each of these methods lays the text out and reads one measurement. To read several, or to measure and then
render, call `Layout` once and use the `LaidOutText`.

## LaidOutText

`public sealed class LaidOutText`

The result of one layout. It is immutable: it keeps its own copy of the text, of the `TextOptions` and of the
`TextRun` objects, so changing them after `Layout` returns does not change it. It is safe to read from many
threads. Each property is worked out on first use, so a caller pays only for what it reads. A `LaidOutText`
keeps the fonts of its text loaded. Positions are in pixels at `options.Dpi`, as in the methods above.

| Member | Description |
| --- | --- |
| `TextLength` | The length of the text in UTF-16 code units. |
| `Advance` | As `MeasureAdvance`. |
| `Size` | As `MeasureSize`. |
| `Bounds` | As `MeasureBounds`. |
| `Lines` | As `GetLineMetrics`. A `ReadOnlySpan<LineMetrics>`. |
| `CharacterAdvances` | As `TryMeasureCharacterAdvances`. A `ReadOnlySpan<GlyphBounds>`. |
| `CharacterSizes` | As `TryMeasureCharacterSizes`. A `ReadOnlySpan<GlyphBounds>`. |
| `CharacterBounds` | As `TryMeasureCharacterBounds`. A `ReadOnlySpan<GlyphBounds>`. |
| `GetCaretPosition(int stringIndex, bool trailing)` | The `CaretPosition` at the leading or trailing edge of the grapheme at a UTF-16 index. An index inside a grapheme moves back to its start. An index of `TextLength` is the trailing edge of the last grapheme. Throws `ArgumentOutOfRangeException` for an index outside the text. |
| `HitTest(Vector2 point)` | The `TextHit` for the grapheme nearest to `point`. |
| `GetSelectionRectangles(int stringIndex, int length)` | The `FontRectangle[]` that highlight a range of the text: one or more for each line, in the order of the first character that each covers. A `length` of 0 gives an empty array. Throws `ArgumentOutOfRangeException` for a range outside the text. |

Pass a `LaidOutText` to `TextRenderer.RenderText`, `TextRenderer.RenderTextTo` or `IGlyphRenderer.Render` to draw
it without a second layout.

```csharp
LaidOutText laidOut = TextMeasurer.Layout(text, options);
Console.WriteLine($"{laidOut.Lines.Length} lines, {laidOut.Size.Width} x {laidOut.Size.Height}");
TextRenderer.RenderTextTo(renderer, laidOut);
```

## GlyphBounds

`public readonly struct GlyphBounds`

| Member | Description |
| --- | --- |
| `GlyphBounds(CodePoint codePoint, in FontRectangle bounds)` | Makes a value whose two indices are 0. |
| `GlyphBounds(CodePoint codePoint, in FontRectangle bounds, int graphemeIndex, int stringIndex)` | Makes a value with an index into the text. |
| `Codepoint` | The code point that the glyph came from. |
| `Bounds` | The rectangle that the method measured. |
| `StringIndex` | The UTF-16 index in the text of the first character of the glyph's cluster. A mark, each layer of a COLR version 0 color glyph, and each glyph of a ligature take the index of the first character of their cluster, as `ShapedGlyph.Cluster` does. |
| `GraphemeIndex` | The index in the text of the grapheme cluster that the glyph came from, as `TextRun.Start` counts. |

`GlyphBounds` does not override `Equals`, so two values are equal only when the code point, the bounds and both
indices are equal.

## LineMetrics

`public readonly struct LineMetrics`

One line of laid-out text. Lengths are in pixels at `options.Dpi`, in the same space as
`TryMeasureCharacterBounds`, so `Origin` and alignment are included. In vertical text a line is a column.

| Member | Description |
| --- | --- |
| `StringIndex` | The UTF-16 index of the first character of the line. |
| `StringLength` | The number of UTF-16 code units in the line. The lines cover the text with no gap, so a line includes the whitespace and the line break at its end. |
| `GraphemeIndex` | The index of the first grapheme cluster of the line. |
| `GraphemeCount` | The number of grapheme clusters in the line. |
| `Start` | The top-left corner of the line box. |
| `Extent` | The length of the line box along the line: the width of a horizontal line, the height of a column. For a justified line it is the justified length. |
| `LineHeight` | The size of the line box across the line, with `LineSpacing` applied: the height of a horizontal line, the width of a column. |
| `Ascender` | The distance from the top of the line box to the baseline. In vertical text the glyphs sit on the central baseline, so it is half of `LineHeight`. |
| `Descender` | The distance from the baseline to the bottom of the line box. `Ascender + Descender` is `LineHeight`. |

## CaretPosition

`public readonly struct CaretPosition : IEquatable<CaretPosition>`

A text caret, as `LaidOutText.GetCaretPosition` gives it. The caret is a segment across the line
box of a horizontal line, and across the column of a vertical one.

| Member | Description |
| --- | --- |
| `Start` | One end of the caret segment. |
| `End` | The other end of the caret segment. |
| `LineIndex` | The index of the line in `LaidOutText.Lines`. For text that ends in a hard line break, the caret at `TextLength` is on the empty line after the break, and `LineIndex` equals the length of `Lines`. |
| `IsRightToLeft` | Whether the grapheme of the caret is right-to-left. |

## TextHit

`public readonly struct TextHit : IEquatable<TextHit>`

The result of `LaidOutText.HitTest`. Pass `StringIndex` and `IsTrailing` to `GetCaretPosition` to
place the caret.

| Member | Description |
| --- | --- |
| `StringIndex` | The UTF-16 index of the grapheme that the point hit. |
| `IsTrailing` | Whether the point is on the trailing half of the grapheme. |
| `IsInside` | Whether the point is inside the text. `false` when the point had to move to a line or a grapheme. |
| `LineIndex` | The index of the line in `LaidOutText.Lines`. |
