---
title: TextMeasurer
description: API reference for TextMeasurer, GlyphBounds and LineMetrics.
---

Namespace: `PinataLabs.Typography`. Guide: [Measuring text](../text/measuring-text.md).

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
| `Extent` | The length of the line box along the line: the width of a horizontal line, the height of a column. |
| `LineHeight` | The size of the line box across the line, with `LineSpacing` applied: the height of a horizontal line, the width of a column. |
| `Ascender` | The distance from the top of the line box to the baseline. In vertical text the glyphs sit on the central baseline, so it is half of `LineHeight`. |
| `Descender` | The distance from the baseline to the bottom of the line box. `Ascender + Descender` is `LineHeight`. |
