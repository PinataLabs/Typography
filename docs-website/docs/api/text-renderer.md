---
title: TextRenderer and glyph renderers
description: API reference for TextRenderer, IGlyphRenderer, IColorGlyphRenderer, IPaintGlyphRenderer, PaintColor, ColorStop, GlyphRendererParameters and IGlyphRendererExtensions.
---

Namespace: `PinataLabs.Typography`. Guides: [Glyph renderers](../rendering/glyph-renderers.md),
[Color fonts](../rendering/color-fonts.md).

## TextRenderer

`public class TextRenderer`

Lays out text and sends the glyph outlines to an `IGlyphRenderer`.

| Member | Description |
| --- | --- |
| `TextRenderer(IGlyphRenderer renderer)` | Makes a text renderer that renders to `renderer`. |
| `RenderText(string text, TextOptions options)` | Lays out and renders `text`. |
| `RenderText(ReadOnlySpan<char> text, TextOptions options)` | Lays out and renders `text`. |
| `static RenderTextTo(IGlyphRenderer renderer, string text, TextOptions options)` | Lays out and renders `text` to `renderer`. |
| `static RenderTextTo(IGlyphRenderer renderer, ReadOnlySpan<char> text, TextOptions options)` | Lays out and renders `text` to `renderer`. |
| `RenderText(LaidOutText text)` | Renders a text that is already laid out, without laying it out again. It draws with the options of the layout, including `Origin`, `Dpi` and `HintingMode`. |
| `static RenderTextTo(IGlyphRenderer renderer, LaidOutText text)` | Renders a laid-out text to `renderer`. |

### IGlyphRendererExtensions

| Member | Description |
| --- | --- |
| `Render(this IGlyphRenderer renderer, ReadOnlySpan<char> text, TextOptions options)` | Renders `text` to `renderer`. Returns `renderer`. |
| `Render(this IGlyphRenderer renderer, LaidOutText text)` | Renders a laid-out text to `renderer`. Returns `renderer`. |

## IGlyphRenderer

`public interface IGlyphRenderer`

A surface that receives glyph outlines. All points are in pixels at the DPI of the layout, with the
y-axis pointing down.

| Member | Description |
| --- | --- |
| `void BeginText(in FontRectangle bounds)` | Called once, before the first glyph. `bounds` is the ink box of the text. |
| `bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)` | Called for each glyph. `bounds` is the ink box of the glyph. Return `true` to receive the outline and decorations, `false` to skip them. |
| `void BeginFigure()` | Starts a closed contour. |
| `void MoveTo(Vector2 point)` | Sets the first point of the contour. |
| `void LineTo(Vector2 point)` | Adds a straight line from the current point. |
| `void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point)` | Adds a quadratic Bézier curve from the current point. |
| `void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point)` | Adds a cubic Bézier curve from the current point. |
| `void EndFigure()` | Closes the contour. |
| `TextDecorations EnabledDecorations()` | Returns the decorations that the renderer wants for the current glyph. |
| `void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness)` | Gives one decoration line for the current glyph. `start` and `end` are on one edge of the line. |
| `void EndGlyph()` | Called after each glyph, also when `BeginGlyph` returned `false`. |
| `void EndText()` | Called once, after the last glyph. |

In each curve method, the first control point is the current point, so it is not passed. That is why
the parameters start at `secondControlPoint`.

## IColorGlyphRenderer

`public interface IColorGlyphRenderer : IGlyphRenderer`

A renderer that supports color glyphs.

| Member | Description |
| --- | --- |
| `void SetColor(GlyphColor color)` | Called after `BeginGlyph` for each layer of a color glyph, before its outline. |

## IPaintGlyphRenderer

`public interface IPaintGlyphRenderer : IGlyphRenderer`

A renderer that draws the paint graphs of COLR version 1 color glyphs. The library calls these
members between `BeginGlyph` and `EndGlyph` for a glyph with `GlyphType.ColrPaint`. See
[Color fonts](../rendering/color-fonts.md#paint-colr-version-1-glyphs) for the order of the calls.

| Member | Description |
| --- | --- |
| `void BeginClipPath()` | Starts a clip path. The figure callbacks until `EndClipPath` give the path in device space. |
| `void EndClipPath()` | Intersects the current clip with the path, and pushes the result. |
| `void PopClip()` | Removes the last clip that `EndClipPath` pushed. |
| `void FillSolid(PaintColor color)` | Fills the current clip with a color. |
| `void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)` | Fills the current clip with a linear gradient from `p0` to `p1`, in paint space. `transform` maps paint space to device space. |
| `void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)` | Fills the current clip with a radial gradient between two circles, in paint space. |
| `void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)` | Fills the current clip with a sweep gradient around `center`. The angles are in degrees, counter-clockwise from the x-axis of paint space, where y is up. |
| `void PushGroup()` | Starts an empty, transparent group. |
| `void PopGroup(ColorCompositeMode mode)` | Ends the last open group, and composites it onto what lies below it. |

Each gradient gets at least two stops, sorted by offset, from 0 to 1.

## PaintColor

`public readonly struct PaintColor : IEquatable<PaintColor>`

A color of a COLR version 1 paint, with the palette entry resolved.

| Property | Type | Description |
| --- | --- | --- |
| `Color` | `GlyphColor` | The CPAL color of the palette that `TextOptions.ColorPalette` chooses, with the alpha of the paint multiplied in. When `IsForeground` is `true`, only its alpha counts. |
| `IsForeground` | `bool` | `true` when the paint takes the text color. Multiply the alpha of the text color by `Color.Alpha / 255`. |

## ColorStop

`public readonly struct ColorStop : IEquatable<ColorStop>`

A stop of the color line of a COLR version 1 gradient.

| Property | Type | Description |
| --- | --- | --- |
| `Offset` | `float` | The place of the stop on the color line, from 0 for the first stop to 1 for the last. |
| `Color` | `PaintColor` | The color of the stop. |

## GlyphRendererParameters

`public readonly struct GlyphRendererParameters : IEquatable<GlyphRendererParameters>`

Identifies a glyph. Two values are equal when they describe the same outline at the same size, so
the value can be a cache key.

| Property | Type | Description |
| --- | --- | --- |
| `GlyphId` | `ushort` | The index of the glyph in its font. |
| `CodePoint` | `CodePoint` | The code point that the glyph came from. |
| `FontMetrics` | `FontMetrics` | The metrics that own the glyph, compared by reference. |
| `PointSize` | `float` | The size in points. |
| `Dpi` | `float` | The DPI of the layout. |
| `GlyphType` | `GlyphType` | `Standard`, `Fallback`, `ColrLayer`, `Hyphen` or `ColrPaint`. |
| `GlyphColor` | `GlyphColor` | The color of a color layer. |
| `LayoutMode` | `GlyphLayoutMode` | `Horizontal`, `Vertical` or `VerticalRotated`. |
| `TextRun` | `TextRun` | The run that the glyph is in. |
| `ColorPaletteIndex` | `int` | The CPAL palette that colors a `ColrPaint` glyph, as the library resolves `TextOptions.ColorPalette` for the font. It is 0 for other glyphs, and 0 when the font has no CPAL table. Every `PaintColor` of such a font has `IsForeground` set. |

Equality compares `GlyphId`, `FontMetrics` by reference, `PointSize`, `Dpi`, `GlyphType`, `GlyphColor`,
`ColorPaletteIndex`, `LayoutMode`, and the `TextAttributes` and `TextDecorations` of the run.
