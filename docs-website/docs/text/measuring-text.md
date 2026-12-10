---
title: Measuring text
description: Measure the size, advance and bounds of text, count its lines, and get the position of each glyph with TextMeasurer.
---

`TextMeasurer` lays out text with the `TextOptions` that you give it and returns measurements. It
does not draw anything. All results are in pixels at `TextOptions.Dpi`, which is 72 by default. At
72 DPI one point is one pixel.

## Size, advance and bounds

There are three ways to measure a whole string. They answer different questions.

```csharp
using PinataLabs.Typography;

TextOptions options = new(font); // Open Sans, 24pt

FontRectangle size    = TextMeasurer.MeasureSize("Hello, world!", options);
FontRectangle advance = TextMeasurer.MeasureAdvance("Hello, world!", options);
FontRectangle bounds  = TextMeasurer.MeasureBounds("Hello, world!", options);

// size    = [ X=0,       Y=0,       Width=139,       Height=25 ]
// advance = [ X=0,       Y=0,       Width=141,       Height=24 ]
// bounds  = [ X=2.34375, Y=3.07617, Width=135.96094, Height=21.32813 ]
```

| Method | Question it answers | Position | Rounded |
| --- | --- | --- | --- |
| `MeasureAdvance` | How much space does the text take in a line of type? Use it to place the next piece of text, or to size a text box. | Always `(0, 0)`. | Up, to whole pixels. |
| `MeasureSize` | How big a bitmap do I need to draw the text at the origin? It goes from the origin to the far edge of the ink. | Always `(0, 0)`. | Up, to whole pixels. |
| `MeasureBounds` | Where exactly is the ink? | The top-left corner of the ink, relative to `(0, 0)`, including `Origin` and alignment. | No. |

The advance includes the space that the font puts at each side of a glyph, and the full line height.
The bounds include only the ink, so they are smaller. An empty string measures as
`FontRectangle.Empty`.

## Count lines

`CountLines` gives the number of lines after the text is wrapped and split at line breaks:

```csharp
int lines = TextMeasurer.CountLines("one\ntwo\r\nthree", options); // 3

options.WrappingLength = 200;
int wrapped = TextMeasurer.CountLines(longText, options);
```

A blank line counts. `"a\n\nb"` has 3 lines, and so does its `GetLineMetrics` result.

## Get the metrics of each line

`GetLineMetrics` gives one `LineMetrics` for each line, in the order of the text. Each entry has the
range of the text that the line holds, and the box that the line takes in the layout:

```csharp
string text = "one\ntwo\r\nthree";
foreach (LineMetrics line in TextMeasurer.GetLineMetrics(text, options))
{
    string lineText = text.Substring(line.StringIndex, line.StringLength);
    float baseline = line.Start.Y + line.Ascender;
    Console.WriteLine($"{lineText.TrimEnd()}: x {line.Start.X}, width {line.Extent}, baseline {baseline}");
}
```

The ranges cover the whole text with no gap. A line holds the whitespace and the line break that end
it, so the first line above is `"one\n"`. `GraphemeIndex` and `GraphemeCount` give the same range
in grapheme clusters, the unit of `TextRun.Start`. Text that no line lays out, such as a lone variation
selector, gives one line that holds all of it, at `Origin`, with an `Extent` and `LineHeight` of 0.

The line box starts at `Start`, its top-left corner. It is `Extent` long along the line and
`LineHeight` across it, with `LineSpacing` applied. The baseline is `Ascender` below the top of the
box, and `Descender` above its bottom. In vertical text a line is a column: `Extent` is its height,
`LineHeight` is its width, and the baseline is down the middle of the column.

## Measure each glyph

The `TryMeasureCharacter...` methods give one `GlyphBounds` entry for each glyph in the laid-out
text. Each entry has the `Codepoint` that it came from, a `Bounds` rectangle, and the place in the
text of the characters that the glyph stands for: `StringIndex`, a UTF-16 index, and
`GraphemeIndex`, an index of grapheme clusters.

```csharp
if (TextMeasurer.TryMeasureCharacterBounds("Hi!", options, out ReadOnlySpan<GlyphBounds> glyphs))
{
    foreach (GlyphBounds glyph in glyphs)
    {
        Console.WriteLine($"{glyph.Codepoint} at {glyph.StringIndex}: {glyph.Bounds}");
    }
}
```

| Method | Gives for each glyph | Position |
| --- | --- | --- |
| `TryMeasureCharacterAdvances` | The advance width and the line height. | `(0, 0)` |
| `TryMeasureCharacterSizes` | The size from the glyph's own origin to the edge of its ink. | `(0, 0)` |
| `TryMeasureCharacterBounds` | The ink box, at its position in the layout. | The real position. |

For hit testing, caret placement and selection highlights, do not use these glyph boxes. A ligature is
one glyph for several graphemes, and a mark overlaps its base. Use the queries of `LaidOutText`
instead, which work on graphemes. [Hit testing, carets and selection](./hit-testing-and-selection.md)
shows them.

The methods return `false`, and an empty span, when the text has no glyphs.

:::note[Entries are glyphs, not characters]

There is one entry for each glyph that shaping produces. That is often one for each character, but
not always. A ligature such as *fi* in many fonts is one glyph for two characters, so
`"fi"` can give one entry. A mark can be a glyph of its own, and a COLR version 0 color glyph gives
one entry for each layer. A COLR version 1 glyph gives one entry.

Use `StringIndex` to map each entry back to the text. It is the UTF-16 index of the first character
of the glyph's cluster, as `ShapedGlyph.Cluster` gives it. The *fi* ligature has the index of *f*,
and a mark and each layer of a COLR version 0 color glyph have the index of their cluster. The glyph stands for the
characters from its index up to the next index of another cluster in the text. Right-to-left text
gives its entries in visual order, but each keeps the index of its characters in the text. Do not
map an entry back by its `Codepoint`, which fails when a character repeats.

:::

## Measure with the same options that you render with

Every option that changes the layout changes the measurement: the font, DPI, wrapping length, line
spacing, alignment, layout mode, kerning, feature tags, text runs and fallback fonts. Measure with the
same `TextOptions` object, or a copy of it, that you use to draw. To change one value without
changing the original, copy it:

```csharp
TextOptions copy = new(options) { WrappingLength = 400 };
```

## Measure spans

Every method also takes a `ReadOnlySpan<char>`, so you can measure part of a larger buffer without
making a new string:

```csharp
ReadOnlySpan<char> word = buffer.AsSpan(start, length);
FontRectangle wordSize = TextMeasurer.MeasureSize(word, options);
```

## Lay out once, read many times

Each static method lays the text out again. To read several measurements, or to measure and then render,
lay the text out once with `TextMeasurer.Layout`. The `LaidOutText` that it returns gives the same
measurements as properties (`Advance`, `Size`, `Bounds`, `Lines`, `CharacterAdvances`, `CharacterSizes` and
`CharacterBounds`) and works each one out when you first read it:

```csharp
LaidOutText laidOut = TextMeasurer.Layout(text, options);

FontRectangle size = laidOut.Size;
ReadOnlySpan<LineMetrics> lines = laidOut.Lines;

// Draws the same layout, without laying the text out again.
TextRenderer.RenderTextTo(renderer, laidOut);
```

A `LaidOutText` does not change when you change `options` or its `TextRun` objects afterward, and many threads
can read it at once. It keeps the fonts of the text loaded.

A `LaidOutText` also answers the questions of a text editor: `HitTest` finds the grapheme under a pointer,
`GetCaretPosition` places the caret and `GetSelectionRectangles` gives the selection highlight.
[Hit testing, carets and selection](./hit-testing-and-selection.md) shows the editor loop.
