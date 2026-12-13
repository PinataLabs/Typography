---
title: Color fonts
description: Render color emoji and other color glyphs from COLR and CPAL tables, with IColorGlyphRenderer for COLR version 0 layers and IPaintGlyphRenderer for COLR version 1 paint graphs.
---

Some fonts, mostly emoji fonts, have glyphs in color. The library supports color glyphs from the
OpenType **COLR** and **CPAL** tables, in two versions:

- A COLR version 0 glyph is a stack of ordinary outlines, each with one solid color. The library
  sends each layer to your renderer as a glyph of its own. See
  [Get the colors of COLR version 0 layers](#get-the-colors-of-colr-version-0-layers).
- A COLR version 1 glyph is a graph of paints: clips to glyph outlines, solid fills, gradients,
  transforms and composited groups. The library sends the whole glyph to a renderer that implements
  `IPaintGlyphRenderer`. See [Paint COLR version 1 glyphs](#paint-colr-version-1-glyphs).

## Turn color glyphs on or off

`TextOptions.ColorFontSupport` is a flags enumeration that controls color glyphs:

| Value | Effect |
| --- | --- |
| `MicrosoftColrFormat \| ColrV1` (default) | Use the version 1 paint graph of a glyph when the font has one, and the version 0 layers otherwise. |
| `MicrosoftColrFormat` | Use the version 0 layers, and ignore the version 1 records. Version 1.0.x of the library did this. |
| `ColrV1` | Use the version 1 paint graphs, and ignore the version 0 layers. |
| `None` | Use the plain, one-color outline of each glyph. |

```csharp
TextOptions options = new(emojiFont)
{
    ColorFontSupport = ColorFontSupport.None, // One outline per emoji.
};
```

## Get the colors of COLR version 0 layers

Implement `IColorGlyphRenderer` instead of `IGlyphRenderer`. It adds one method, `SetColor`. For each
color layer, the library calls `BeginGlyph`, then `SetColor`, then sends the outline of the layer:

```csharp
using System.Numerics;
using PinataLabs.Typography;

public sealed class ColorRenderer : IColorGlyphRenderer
{
    private GlyphColor? color;

    public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
    {
        this.color = null; // SetColor is called next for a color layer.
        return true;
    }

    public void SetColor(GlyphColor color) => this.color = color;

    public void EndGlyph()
    {
        // Fill the outline that you collected with this.color, or with the text color when it is null.
        string fill = this.color is { } c ? $"rgba({c.Red},{c.Green},{c.Blue},{c.Alpha / 255F})" : "black";
        // ...
    }

    // The other IGlyphRenderer members are the same as for a one-color renderer.
    public void BeginText(in FontRectangle bounds) { }
    public void EndText() { }
    public void BeginFigure() { }
    public void MoveTo(Vector2 point) { }
    public void LineTo(Vector2 point) { }
    public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) { }
    public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) { }
    public void EndFigure() { }
    public TextDecorations EnabledDecorations() => TextDecorations.None;
    public void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness) { }
}
```

The layers come in order from bottom to top. Draw them in the order you get them.

Each layer has `GlyphType.ColrLayer` and the same `CodePoint`. The color is also in
`GlyphRendererParameters.GlyphColor`, so a renderer that implements only `IGlyphRenderer` can read
it there. It is the color in the palette that `TextOptions.ColorPalette` chooses.

## Paint COLR version 1 glyphs

Implement `IPaintGlyphRenderer` to draw COLR version 1 glyphs. It extends `IGlyphRenderer` with
nine methods: three for clips, four for fills and two for groups. The library walks the paint graph
of the glyph and calls these methods. Your renderer needs no matrix stack, no palette and no COLR
parser.

A COLR version 1 glyph comes to your renderer as one glyph with `GlyphType.ColrPaint`. Its
`GlyphRendererParameters.ColorPaletteIndex` is the palette that the library resolved from
`TextOptions.ColorPalette`, so you can key a cache of painted glyphs by the parameters.

### The order of the calls

For one painted glyph, the library calls your renderer in this order:

```text
BeginGlyph(bounds, parameters)                  -> parameters.GlyphType is ColrPaint; return true to get the paint
  BeginClipPath()                                (only when the glyph has a clip box)
    the four corners of the clip box, as one figure
  EndClipPath()
    the paint graph: nested clips, groups and fills
  PopClip()                                      (only when the glyph has a clip box)
  EnabledDecorations()
  SetDecoration(...)                             (once for each decoration you asked for)
EndGlyph()                                       (even when BeginGlyph returned false)
```

Two kinds of glyph differ from this order:

- For a default-ignorable code point, such as a zero-width joiner, the library makes no call at
  all. It returns before `BeginGlyph`, so there is no `EndGlyph` either.
- A glyph that is whitespace only gets `BeginGlyph`, the decoration calls and `EndGlyph`, with no
  paint calls between them.

| Method | What to do |
| --- | --- |
| `BeginClipPath` | Start a clip path. The figure callbacks that follow, `BeginFigure` to `EndFigure`, give the path in device space. |
| `EndClipPath` | Intersect the current clip with the path, and push the result. |
| `PopClip` | Restore the clip that was current before the last `EndClipPath`. |
| `FillSolid` | Fill the current clip with one color. |
| `FillLinearGradient` | Fill the current clip with a gradient from `p0` to `p1`. The color lines are at right angles to the line between the two points. |
| `FillRadialGradient` | Fill the current clip with a gradient between the circle at `c0` with radius `r0` and the circle at `c1` with radius `r1`. A variable font instance can give a negative radius, which is passed on as it is, as HarfBuzz does. |
| `FillSweepGradient` | Fill the current clip with a gradient that sweeps around `center`, from `startAngle` to `endAngle`, in degrees counter-clockwise. |
| `PushGroup` | Start an empty, transparent group. Draw the calls that follow into it. |
| `PopGroup` | End the last open group, and composite it onto what lies below it with `mode`. |

Each `EndClipPath` has its `PopClip`, and each `PushGroup` has its `PopGroup`. The library closes
every clip and group that it opened, also when it stops early on a malformed font.

The library turns each paint of the COLR table into calls as follows:

| Paint | Calls |
| --- | --- |
| `PaintGlyph` | `BeginClipPath`, the outline of the glyph, `EndClipPath`, the child paint, `PopClip` |
| `PaintSolid` | `FillSolid` |
| `PaintLinearGradient`, `PaintRadialGradient`, `PaintSweepGradient` | `FillLinearGradient`, `FillRadialGradient` or `FillSweepGradient` |
| `PaintTransform`, `PaintTranslate`, `PaintScale`, `PaintRotate`, `PaintSkew` and their variants | No call. The library multiplies its current matrix, and paints the child with it. |
| `PaintComposite` | `PushGroup`, the backdrop paint, `PushGroup`, the source paint, `PopGroup(mode)`, `PopGroup(ColorCompositeMode.SourceOver)`. A composite mode above 27 gives no calls. When a limit stops the walk while it paints the backdrop, the source group and `PopGroup(mode)` are left out, and the final `PopGroup(ColorCompositeMode.SourceOver)` still comes. |
| `PaintColrLayers` | Each layer, from bottom to top |
| `PaintColrGlyph` | The paint graph of the other glyph, inside a clip to its clip box when it has one |

### Coordinates

The library owns the transform stack. It starts each glyph with the matrix that ordinary glyph
outlines use: the scale from font units to pixels, the flip of the y-axis, the pen position and,
in vertical text, the rotation.

- A clip path comes through the figure callbacks in device space, the same space as the outline of
  an ordinary glyph. Reuse your outline code for clips. Clip outlines are not hinted, because the
  paint graph can rotate or skew an outline after hinting would have fitted it to the pixel grid.
- The points, radii and angles of a gradient are in paint space, the font units of the paint graph,
  with the y-axis up. The `transform` argument maps paint space to device space. The library cannot
  map the gradient for you, because a radial gradient under a skew becomes an ellipse. Apply
  `transform` as the gradient transform of your brush.

### Colors and color stops

The library resolves every color before it calls your renderer. A `PaintColor` has two properties:

- `Color` is the CPAL color of the palette that `TextOptions.ColorPalette` chooses, with the alpha
  of the paint already multiplied in.
- `IsForeground` is `true` when the paint asks for the text color, with the palette index 0xFFFF.
  Use your own text color, and multiply its alpha by `Color.Alpha / 255`. The red, green and blue
  of `Color` are then 0. A palette index that the CPAL table does not have also gives the text
  color.

A gradient gets at least two `ColorStop` values, sorted by `Offset`, with the first offset at 0 and
the last at 1. The library normalizes the color line of the font and moves the gradient geometry to
match. A linear gradient arrives in the two-point form of SVG and PDF, because the library has
already projected the third point of the COLR gradient. A color line with one stop arrives as
`FillSolid`. A color line with no stops, or a linear gradient with no direction, draws nothing.

`GradientExtend` says how the gradient continues outside its stops. `Pad` continues the end colors,
`Repeat` starts again from the first stop, and `Reflect` runs back and forth. Its values are the
COLR `Extend` values.

`ColorCompositeMode` has the 28 COLR composite modes, with the COLR values. They are the Porter-Duff
modes from `Clear` to `Plus`, the separable blend modes from `Screen` to `Multiply`, and the
non-separable blend modes `Hue`, `Saturation`, `Color` and `Luminosity`.

### Example: a recording renderer

This renderer writes one line of text for each call. It is the smallest useful
`IPaintGlyphRenderer`, and a starting point for a renderer that draws:

```csharp title="PaintRecorder.cs"
using System;
using System.Collections.Generic;
using System.Numerics;
using PinataLabs.Typography;

/// <summary>
/// Writes one line of text for each call that the library makes for a painted glyph.
/// </summary>
public sealed class PaintRecorder : IPaintGlyphRenderer
{
    private int clipPoints;

    public List<string> Lines { get; } = [];

    public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
    {
        this.Lines.Add($"glyph {parameters.GlyphId} {parameters.GlyphType}");
        return true;
    }

    public void EndGlyph() => this.Lines.Add("end glyph");

    // The figure callbacks between BeginClipPath and EndClipPath give the clip path, in device space.
    public void BeginClipPath() => this.clipPoints = 0;

    public void EndClipPath() => this.Lines.Add($"push clip of {this.clipPoints} points");

    public void PopClip() => this.Lines.Add("pop clip");

    public void FillSolid(PaintColor color) => this.Lines.Add($"fill {Describe(color)}");

    // The points of a gradient are in paint space, and the transform maps them to device space.
    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"linear gradient, {stops.Length} stops, {extend}");

    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"radial gradient, {stops.Length} stops, {extend}");

    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"sweep gradient, {stops.Length} stops, {extend}");

    public void PushGroup() => this.Lines.Add("push group");

    public void PopGroup(ColorCompositeMode mode) => this.Lines.Add($"pop group {mode}");

    // A clip path, or the outline of a glyph that is not painted, comes through these.
    public void BeginFigure()
    {
    }

    public void MoveTo(Vector2 point) => this.clipPoints++;

    public void LineTo(Vector2 point) => this.clipPoints++;

    public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) => this.clipPoints++;

    public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) => this.clipPoints++;

    public void EndFigure()
    {
    }

    public void BeginText(in FontRectangle bounds)
    {
    }

    public void EndText()
    {
    }

    public TextDecorations EnabledDecorations() => TextDecorations.None;

    public void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness)
    {
    }

    // A foreground color takes the text color, with the alpha of the paint.
    private static string Describe(PaintColor color)
        => color.IsForeground
            ? $"text color, alpha {color.Color.Alpha}"
            : $"#{color.Color.Red:X2}{color.Color.Green:X2}{color.Color.Blue:X2}{color.Color.Alpha:X2}";
}
```

Render one glyph of a COLR version 1 font with it:

```csharp
PaintRecorder recorder = new();
TextRenderer.RenderTextTo(recorder, "\uE035", new TextOptions(colrFont));

foreach (string line in recorder.Lines)
{
    Console.WriteLine(line);
}
```

For a glyph that composites a red box over a triangle with a gradient, inside a clip box, the
output is:

```text
glyph 57 ColrPaint
push clip of 4 points
push group
push clip of 3 points
linear gradient, 2 stops, Pad
pop clip
push group
push clip of 4 points
fill #FF0000BF
pop clip
pop group SourceOver
pop group SourceOver
pop clip
end glyph
```

The test suite of the library compiles this example, runs it on a test font, and checks that this
page shows the same code.

### Bounds

The `bounds` that `BeginGlyph` gets, and the bounds that `TextMeasurer` returns, come from the
clip box of the glyph in the COLR `ClipList`. The glyph draws nothing outside that box. A clip box
whose minimum is past its maximum is used as the font gives it for the bounds, and clips away the
whole glyph, as in HarfBuzz.

The library computes the bounds of a glyph without a clip box once, from its paint graph. They are
the union of the outlines of each `PaintGlyph`, transformed and cut to the clips around them. A
fill outside any clip, inside a composite that limits it, counts as the box of the base glyph
outline. A glyph whose paint graph gives no bounds uses the box of its base glyph outline.

A glyph without a clip box paints nothing when its paint graph fills outside any clip and no
composite limits that fill, as in HarfBuzz. Your renderer gets the glyph with no clip and no fill.

In a variable font instance, the bounds are those of the instance. A variable clip box (format 2)
takes its deltas, and the computed bounds read the varied outlines of the `PaintGlyph` paints and
apply the varied transforms. The bounds, the clips and the fills of a glyph then agree. See
[Variable fonts](#variable-fonts).

`TextMeasurer.TryMeasureCharacterBounds` returns one entry for a painted glyph. A COLR version 0
glyph gives one entry for each layer.

### When a renderer gets no paint calls

The library paints a glyph only when the glyph is a `ColrPaint` glyph and the renderer implements
`IPaintGlyphRenderer`. For a `ColrPaint` glyph and any other renderer, the library draws the
glyph as follows:

1. When `ColorFontSupport` has `MicrosoftColrFormat` and the font gives the glyph COLR version 0
   layers, the renderer gets the layers, as `ColrLayer` glyphs. A font can give one glyph both
   versions for this case.
2. Otherwise, the renderer gets the outline of the base glyph, as a `Standard` glyph.

These glyphs are never `ColrPaint` glyphs, also for an `IPaintGlyphRenderer`:

- Glyph 0, the missing glyph. It stays a `Fallback` glyph, so [font fallback](../text/fallback-fonts.md)
  still looks for the character in other fonts.
- A glyph whose root paint the library cannot read, for example because its offset is outside the
  table or its format is unknown. It draws as in steps 1 and 2.
- A glyph that has only a COLR version 0 record. It keeps its layers, and gets `SetColor` when the
  renderer also implements `IColorGlyphRenderer`.

The library limits the walk of a paint graph, so a malformed or hostile font cannot make it loop or
run for a long time. It skips a paint nested deeper than 64 levels, and a paint that is already on
the path from the root. It stops after 16,384 paints and after 65,536 color stops in one glyph.
Nothing throws while the library paints a glyph.

### Variable fonts

In a variable font instance, the library applies the deltas of the COLR `ItemVariationStore` at the
normalized coordinates of the instance. This covers the 14 `Var` paint formats (including the
`VarColorLine` stops of a gradient) and the clip boxes of format 2, so the renderer gets the varied
colors, gradient geometry, transforms and clip boxes. The outlines of the clips come from the
instance as well. A clip box with deltas grows to whole font units: its minimums round down and its
maximums round up, as HarfBuzz gives it. The default instance has no deltas. The renderer never sees
a variation index or a delta.

A COLR table whose `ItemVariationStore` is missing or malformed has no deltas, so its paints draw as
the font gives them for the default instance. A `DeltaSetIndexMap` that is missing or malformed is
ignored, and the variation indexes go to the store directly.

### Note for PDF writers

The calls map to PDF operators and objects as follows:

| Call | PDF |
| --- | --- |
| `BeginClipPath` to `EndClipPath` | `q`, the path operators, then `W n` |
| `PopClip` | `Q` |
| `FillLinearGradient` | A type 2 (axial) shading with `/Domain [0 1]`, and the matrix in the `/Matrix` of the shading pattern |
| `FillRadialGradient` | A type 3 (radial) shading. PDF uses the same two-circle model as COLR version 1. |
| `FillSweepGradient` | PDF has no sweep shading. Use a type 1 (function-based) shading with a type 4 (PostScript calculator) function that computes the angle, or divide the sweep into type 6 (Coons patch) meshes. |
| `GradientExtend.Pad` | `/Extend [true true]` |
| `GradientExtend.Repeat`, `GradientExtend.Reflect` | A type 3 (stitching) function that repeats or mirrors the stops over the range that the clip covers |
| `PushGroup`, `PopGroup(mode)` | A transparency group form XObject, drawn with the blend mode |
| `ColorCompositeMode` | `SourceOver` is `/Normal`. The 15 blend modes from `Screen` to `Luminosity` have PDF blend modes of the same names. The other Porter-Duff modes and `Plus` have no PDF blend mode, and need soft masks or an approximation. |

The `/Matrix` of a PDF shading pattern maps pattern space to the default coordinate space of the
page or form, not to the current transformation matrix. Multiply the `transform` argument by your
own page matrix.

## Choose a palette

A CPAL table can hold several palettes of the same colors, for example one for a light page and one
for a dark page. `TextOptions.ColorPalette` chooses one. It works as the CSS `font-palette`
property does:

| Value | Palette |
| --- | --- |
| `ColorPalette.Default` (default) | Palette 0. |
| `ColorPalette.Light` | The first palette that the font marks as usable with a light background. |
| `ColorPalette.Dark` | The first palette that the font marks as usable with a dark background. |
| `ColorPalette.FromIndex(n)` | Palette `n`. |

Palette 0 is used when the index is past the last palette, and when no palette has the flag that
`Light` or `Dark` asks for. The flags come from CPAL version 1, so a version 0 font always uses
palette 0. The palette colors both COLR version 0 layers and COLR version 1 paints.
`ColorPalette` has no effect when `ColorFontSupport` is `None`.
An entry whose color record a palette does not have, because the records leave the table, takes the color of
the same entry in palette 0. `GetColorPalettes` lists the colors that rendering draws.

```csharp
TextOptions options = new(emojiFont)
{
    ColorPalette = ColorPalette.Dark,
};
```

To build a palette picker, list the palettes of the font. `Name` is `null` when the font gives the
palette no name, and the entry names are the same for every palette:

```csharp
foreach (FontColorPalette palette in emojiFont.FontMetrics.GetColorPalettes(culture))
{
    Console.WriteLine($"{palette.Index}: {palette.Name} {palette.Types}, {palette.Colors.Count} colors");
}

IReadOnlyList<string?> entryNames = emojiFont.FontMetrics.GetColorPaletteEntryNames(culture);
```

A name comes from the `culture`, then US English, then the first name record of the font. A null
`culture` gives US English. `FontMetrics.TryGetGlyphMetrics` and `Font.TryGetGlyphs` take no
options, so the color that `GlyphMetrics.GlyphColor` gives is from palette 0.

## Emoji in ordinary text

Text fonts seldom have emoji. Add an emoji font as a [fallback font](../text/fallback-fonts.md) so
that emoji in the text take their glyphs from it:

```csharp
TextOptions options = new(textFont)
{
    FallbackFontFamilies = [emojiFamily],
};
```

Emoji sequences, such as a thumbs-up with a skin tone or a family made of several people joined by
zero-width joiners, are shaped by the font's ligatures into one glyph when the font supports them.

## Formats that are not supported

Glyphs in these formats are drawn from their plain outline, or not at all if the font has no plain
outline:

- `SVG ` tables (SVG glyphs).
- `CBDT`/`CBLC` and `sbix` tables (bitmap glyphs, as in Noto Color Emoji's bitmap build and Apple
  Color Emoji).
