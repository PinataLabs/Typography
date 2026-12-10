---
status: accepted
---

# COLR v1 paint graphs

Issue #261 asks how the library draws COLR version 1 color glyphs. A COLR v1 glyph is a graph of paint operations, not a list of solid layers. This ADR settles the renderer interface, the fallback for renderers that know only solid layers, variable paints, the limits for hostile fonts, and how clip boxes feed measurement. The implementation issues follow once the maintainer accepts it.

## Context

The library reads COLR version 0 only.

- `ColrTable` reads the header, the `BaseGlyphRecord` array and the `LayerRecord` array. It ignores the version 1 fields: `baseGlyphListOffset`, `layerListOffset`, `clipListOffset`, `varIndexMapOffset` and `itemVariationStoreOffset`. `GetLayers` scans the base glyph records linearly.
- `StreamFontMetrics.TryGetColoredMetrics` turns each layer into its own `GlyphMetrics` of type `GlyphType.ColrLayer`. Layout places each layer as a separate `GlyphLayout`, so `TextMeasurer.TryMeasureCharacterBounds` returns one entry per layer.
- `TrueTypeGlyphMetrics.RenderTo` and `CffGlyphMetrics.RenderTo` call `IColorGlyphRenderer.SetColor` with the layer color, then write the layer outline through the `IGlyphRenderer` figure callbacks. A renderer that does not implement `IColorGlyphRenderer` draws every layer in its own brush.
- #259 added `TextOptions.ColorPalette`. The cached glyph metrics keep the color of palette 0 and the CPAL entry. `RenderTo` resolves the chosen palette's color and passes it in `GlyphRendererParameters.GlyphColor`. `GlyphRendererParameters` has no palette index.
- `ColorFontSupport` is a `[Flags]` enum with one value, `MicrosoftColrFormat`. `GetCachedGlyphMetrics` compares it with `==`, so a second flag would turn color off.
- `IGlyphRenderer` receives outlines in device space. `TransformingGlyphRenderer` applies the scale, the pen location and the vertical rotation before each callback.
- ADR 0001 gave each variation instance its own `StreamFontMetrics` and normalised coordinates. The `ItemVariationStore` and `DeltaSetIndexMap` readers from #124 exist and read over `ReadOnlyMemory<byte>`.
- #209 charged nested GSUB and GPOS lookups to an operation budget, with HarfBuzz's factor and minimum. `AdvancedTypographicUtils.MaxNestingLevel` is 64.
- The fuzz project (`tests/PinataLabs.Typography.Fuzz`) has oracles for the font program, the variation stores and the subsetter. It has no COLR target.

The OpenType COLR chapter defines 32 paint formats. The 14 formats with a `Var` prefix (3, 5, 7, 9, 13, 15, 17, 19, 21, 23, 25, 27, 29 and 31) carry a `varIndexBase` for variation deltas. The formats are:

- layers and references: `PaintColrLayers` (1), `PaintColrGlyph` (11);
- fills: `PaintSolid` (2), `PaintLinearGradient` (4), `PaintRadialGradient` (6), `PaintSweepGradient` (8);
- geometry: `PaintGlyph` (10), which clips its child to a glyph outline;
- transforms: `PaintTransform` (12), `PaintTranslate` (14), `PaintScale` and its variants (16 to 23), `PaintRotate` and `PaintRotateAroundCenter` (24 to 27), `PaintSkew` and `PaintSkewAroundCenter` (28 to 31);
- composition: `PaintComposite` (32), with 28 composite modes.

The parity targets are HarfBuzz `hb_font_paint_glyph` with `hb_paint_funcs_t`, FreeType `FT_Get_Color_Glyph_Paint` with `FT_Get_Paint`, and skrifa `ColorGlyph::paint` with the `ColorPainter` trait for `ColorGlyphFormat::ColrV1`. All three hand the client a stream of push and pop calls for transforms, clips and groups, with fill calls in between. The library follows the same model. It differs in who owns the transform, as decision 2 explains.

## Decision summary

- A new interface, `IPaintGlyphRenderer`, extends `IGlyphRenderer` with clip, fill and group calls. The library calls it between `BeginGlyph` and `EndGlyph` for a glyph of the new type `GlyphType.ColrPaint`.
- The library owns the transform stack. Clip outlines arrive in device space through the existing figure callbacks. Each gradient arrives in paint space with one matrix to device space.
- A renderer that does not implement `IPaintGlyphRenderer` gets the glyph's COLR v0 layers when the font has them, and the base glyph outline otherwise.
- The library resolves palette colors, `Var` deltas, the gradient's third point and the color line. The renderer never sees a palette index or a variation delta.
- Traversal skips a paint nested deeper than 64. It stops after 16,384 paint edges and after 65,536 color stops read, and it skips any paint already on the current path. Every push is popped, even when traversal stops early.
- A glyph's bounds come from its `ClipList` box. A glyph without one gets bounds computed once from its paint graph.

## Decisions

### 1. `IPaintGlyphRenderer` is the paint renderer

```csharp
public interface IPaintGlyphRenderer : IGlyphRenderer
{
	// The figure callbacks between these two calls describe a clip path in device space.
	// EndClipPath intersects the current clip with that path and pushes the result.
	void BeginClipPath();
	void EndClipPath();
	void PopClip();

	// Each fill covers the current clip.
	void FillSolid(PaintColor color);
	void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);
	void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);
	void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);

	// PushGroup starts an empty, transparent group. PopGroup composites the group onto what lies below it.
	void PushGroup();
	void PopGroup(ColorCompositeMode mode);
}

public readonly struct PaintColor : IEquatable<PaintColor>
{
	public GlyphColor Color { get; }      // the resolved CPAL color, with the paint alpha multiplied in
	public bool IsForeground { get; }     // palette index 0xFFFF: use the renderer's text color, and multiply its alpha by Color.Alpha / 255
}

public readonly struct ColorStop : IEquatable<ColorStop>
{
	public float Offset { get; }          // 0 to 1, after decision 4 normalises the color line
	public PaintColor Color { get; }
}

public enum GradientExtend { Pad = 0, Repeat = 1, Reflect = 2 }   // the COLR Extend values

public enum ColorCompositeMode
{
	Clear = 0, Source = 1, Destination = 2, SourceOver = 3, DestinationOver = 4, SourceIn = 5, DestinationIn = 6,
	SourceOut = 7, DestinationOut = 8, SourceAtop = 9, DestinationAtop = 10, Xor = 11, Plus = 12,
	Screen = 13, Overlay = 14, Darken = 15, Lighten = 16, ColorDodge = 17, ColorBurn = 18, HardLight = 19,
	SoftLight = 20, Difference = 21, Exclusion = 22, Multiply = 23,
	Hue = 24, Saturation = 25, Color = 26, Luminosity = 27,       // the COLR CompositeMode values
}

// GlyphType gains one value.
public enum GlyphType { Fallback, Standard, ColrLayer, ColrPaint }

// GlyphRendererParameters gains the resolved palette, so a renderer's cache keys a painted glyph per palette.
public int ColorPaletteIndex { get; }
```

The call sequence for one painted glyph is:

1. `BeginGlyph(bounds, parameters)` with `parameters.GlyphType == GlyphType.ColrPaint`. A `false` return skips the glyph, as it does today.
2. A clip to the glyph's clip box from decision 5, as a four-point clip path.
3. The paint graph, as nested `BeginClipPath` and `EndClipPath` with `PopClip`, `PushGroup` with `PopGroup`, and fills.
4. `PopClip` for the clip box, then the decorations, then `EndGlyph`.

Each COLR paint maps to these calls:

| Paint | Calls |
| --- | --- |
| `PaintGlyph` | `BeginClipPath`, the glyph outline, `EndClipPath`, the child, `PopClip` |
| `PaintSolid` | `FillSolid` |
| `PaintLinearGradient`, `PaintRadialGradient`, `PaintSweepGradient` | the matching `Fill` call, with the current transform |
| the transform paints | no call. The library multiplies its current matrix and paints the child. |
| `PaintComposite` | `PushGroup`, the backdrop, `PushGroup`, the source, `PopGroup(mode)`, `PopGroup(SourceOver)` |
| `PaintColrLayers` | each layer in order |
| `PaintColrGlyph` | the referenced glyph's paint, clipped to that glyph's clip box when it has one |

`PaintComposite` uses the two-group form of HarfBuzz's `push_group` and `pop_group`. A renderer then needs one group operation, not a three-operand composite.

`ColorCompositeMode` keeps the numbering of the COLR `CompositeMode` enumeration, so the reader casts the byte. The prefix keeps the name clear of the `CompositeMode` types in drawing libraries that callers also import.

`PaintColor` carries the foreground case as a flag. `GlyphColor` has no spare value for "the text color", and a renderer must know which stops follow its brush. HarfBuzz passes the same `is_foreground` flag to its `color` callback.

Rejected alternatives:

- **One `Fill(in Brush brush)` call with a union struct, as skrifa's `Brush` enum does.** C# has no closed union. A struct with a kind field and fields that only some kinds use lets a renderer read a radius from a linear gradient. One method per brush gives each brush exactly its parameters.
- **Add the calls to `IColorGlyphRenderer`.** Every existing implementer would break. A separate interface lets a renderer opt in.
- **Pass palette indices, as skrifa's `Brush::Solid` does.** Every renderer would then need the CPAL table and the palette choice from #259. The library already resolves palette colors for COLR v0.

### 2. The library owns the transform stack

HarfBuzz, FreeType and skrifa all give the client `push_transform` and `pop_transform`, and the client composes the matrices. The library does not. It keeps the matrix stack itself, and it starts each glyph with the matrix that the existing outline path uses: the scale from font units to pixels, the flip of the y axis, the pen location and the vertical rotation.

- Clip outlines and clip boxes arrive through the figure callbacks, already in device space. That is the space `IGlyphRenderer` uses today, so a renderer reuses its outline code for clips.
- A gradient's geometry arrives in paint space, the coordinate space of the font units inside the graph. The `transform` argument maps paint space to device space. A radial gradient under a skew becomes elliptical, so the library cannot pre-transform the circles. The matrix carries that case.
- A renderer needs no matrix stack.

The clip outlines are unhinted. Hinting fits outlines to the pixel grid at one transform, and the paint graph can rotate or skew the outline after hinting would have run.

Rejected alternative:

- **Forward `PushTransform` and `PopTransform` to the renderer, as HarfBuzz does.** Every renderer would need a matrix stack and its own outline transform. The existing contract gives device-space outlines, and two coordinate spaces in one interface invite bugs in each renderer. The parity tests in decision 8 apply HarfBuzz's transforms inside the recording painter, so the comparison still holds.

### 3. A renderer without paint support gets the COLR v0 layers or the outline

Layout does not know the renderer, so the layout of a COLR v1 glyph cannot depend on it. The library makes one `GlyphMetrics` of type `GlyphType.ColrPaint` for each glyph that has a record in the `BaseGlyphList`. It has the advance of the base glyph, as #247 fixed for COLR v0, and the bounds from decision 5.

At render time, `RenderTo` picks the output:

1. The renderer implements `IPaintGlyphRenderer`. The library paints the graph.
2. Otherwise, the font has a COLR v0 `BaseGlyphRecord` for the glyph. The library renders those layers as it does today: one `BeginGlyph` and `EndGlyph` for each layer, with `GlyphType.ColrLayer`, and `SetColor` when the renderer implements `IColorGlyphRenderer`.
3. Otherwise, the library renders the base glyph outline as a `GlyphType.Standard` glyph.

The COLR chapter lets a font give one glyph both a version 0 record and a version 1 record, so that version 0 clients still draw something. A client that supports version 1 uses the version 1 record. The library does the same.

`ColorFontSupport` gains `ColrV1 = 2`. The default of `TextOptions.ColorFontSupport` becomes `MicrosoftColrFormat | ColrV1`. With `MicrosoftColrFormat` alone, the library ignores the version 1 records, which is today's output. `GetCachedGlyphMetrics` tests the flags with `HasFlag`, not `==`.

COLR v0 glyphs keep today's layout and today's calls, also for a renderer that implements `IPaintGlyphRenderer`. A renderer that wants v0 colors also implements `IColorGlyphRenderer`.

Rejected alternatives:

- **Flatten gradients to solid layers for old renderers.** A gradient has no single color. Picking the first stop, or the average, draws a different image from the font's design. The COLR v0 records are the font designer's own fallback, so the library uses them.
- **Paint COLR v0 glyphs through `IPaintGlyphRenderer` as well, as HarfBuzz does.** Layout splits a v0 glyph into layers today, and `TryMeasureCharacterBounds` returns one entry per layer. Changing that changes measurement for every COLR v0 font, and it buys nothing that the v0 path lacks.

### 4. The library resolves palettes, `Var` deltas, the third point and the color line

The renderer receives resolved values only.

- **Palette.** `PaintSolid` and each `ColorStop` give a palette index and an alpha. The library looks the index up in the palette that #259 selects, and multiplies the color's alpha by the paint's alpha. Index 0xFFFF gives `PaintColor.IsForeground`.
- **Variable paints.** Each `Var` format adds the deltas at `varIndexBase + n` to its n-th variable field, in field order. The deltas come from the COLR `ItemVariationStore`, through the `DeltaSetIndexMap` when the table has one, at the normalised coordinates of the instance from ADR 0001. The `StreamFontMetrics` of the instance computes the region scalars once, as it does for `HVAR`. A `varIndexBase` of 0xFFFFFFFF means no deltas. The default instance skips the lookups. Angles and scales in F2Dot14 take the deltas before the library converts them.
- **Linear gradient.** COLR gives three points. Point 2 sets the direction of the color lines. The library projects point 1 onto the line through point 0 that is perpendicular to the line from point 0 to point 2, as the COLR chapter's "Linear gradients" section describes. The renderer gets the two-point form that SVG, PDF axial shadings and Skia use. When point 0 equals point 2, the third point gives no direction, and the gradient runs from point 0 to point 1, as HarfBuzz's `hb_paint_reduce_linear_anchors` has it. When point 1 lies on the line through points 0 and 2, the projection is point 0 again, the gradient has no direction, and the library skips the fill.
- **Color line.** The COLR chapter allows stops in any order and at any offset. The library sorts the stops by offset, keeping the font's order for equal offsets. It then maps the first offset to 0 and the last offset to 1, and moves the gradient geometry to match. For a linear gradient it moves the two points. For a radial gradient it interpolates the two circles. For a sweep gradient it interpolates the two angles. A color line with one stop becomes a solid fill. A color line with no stops paints nothing.
- **Sweep angles.** The library converts the F2Dot14 angles to degrees with the scale and any bias that the COLR chapter defines, and passes them counter-clockwise in paint space.

Rejected alternative:

- **Pass the raw color line and three points, as HarfBuzz does.** Each renderer would then repeat the projection and the normalisation. PDF axial and radial shadings need the domain 0 to 1 and two points, so PdfPinata would do it a third time.

### 5. Clip boxes set the glyph bounds

The `ClipList` maps glyph IDs to clip boxes. Format 1 is a fixed box, and format 2 is a variable box with four deltas. A painted glyph draws nothing outside its clip box.

- When the glyph has a clip box, its `GlyphMetrics` bounds are the clip box at the instance, in font units. Measurement, `BeginGlyph`'s `bounds` argument and the root clip of decision 1 all use that box.
- When the glyph has no clip box, the library computes the bounds once and caches them on the `GlyphMetrics`. A bounds pass walks the graph with the same traversal and limits as painting. It takes the union of the transformed bounds of each `PaintGlyph` outline, intersected with the clips that enclose it. A fill outside any `PaintGlyph` is unbounded, so the pass uses the bounds of the base glyph's own outline for it. HarfBuzz computes the extents of a glyph without a clip box with a similar pass (`hb-paint-extents.cc`).
- A glyph whose bounds pass yields nothing gets the bounds of its base glyph outline.

Rejected alternative:

- **Always use the base glyph outline for bounds.** COLR v1 fonts often give the base glyph an empty or placeholder outline. Selection boxes and `MeasureBounds` would then miss the drawn glyph.

### 6. Limits for hostile fonts

The paint graph is data from the font. Offsets can point back up the graph, and `PaintColrGlyph` can name its own glyph. A graph with no cycle can still grow exponentially, when each level names the next level twice, as the #209 example did for lookups.

The traversal enforces four limits:

| Limit | Value | Source |
| --- | --- | --- |
| Nesting depth | 64 | `HB_MAX_NESTING_LEVEL` in HarfBuzz's `hb-limits.hh`, and `AdvancedTypographicUtils.MaxNestingLevel` |
| Paint edges for one glyph | 16,384 | `HB_MAX_GRAPH_EDGE_COUNT` in `hb-limits.hh`, which HarfBuzz's COLR code charges |
| Color stops read for one glyph | 65,536 | none. A gradient has up to 65,535 stops and is read at each visit, so the edge budget alone allows about a billion reads |
| Cycles | skip | a set of the paint offsets and the `PaintColrGlyph` glyph IDs on the current path |

Each paint the traversal visits counts as one edge, so each layer of a `PaintColrLayers` counts as one edge, the one of the paint it names. A paint nested deeper than 64 costs no edge. A paint already on the current path is skipped, as HarfBuzz's decycler skips it. The same paint can appear twice on separate paths, and both appearances draw.

A paint nested deeper than 64 is skipped with its children, and the paints beside it still draw, as in HarfBuzz. When the edge budget or the stop budget runs out, the library stops the traversal. It pops each open clip and group, in order, so the renderer always sees balanced calls. The parts already drawn stay. Nothing throws at glyph time.

The reader also checks each offset and count at the point of use. A paint offset outside the table, an unknown format, a `PaintColrLayers` range outside the `LayerList`, or a glyph ID outside the font skips that paint and its children. A truncated version 1 header makes the library ignore the version 1 data and keep the version 0 records, which follows the #77 policy for optional tables. A version 1 list that does not fit in the table, such as a `ClipList` or a `LayerList`, is a list that the table lacks, and the other lists stay.

The reader borrows the table bytes. It reads paints from `ReadOnlyMemory<byte>` during traversal and builds no object graph at load, as spec 002's "borrow, don't decode" rule says. An object graph built from a cyclic table would need the same cycle checks at load, and it would cost memory for glyphs that are never drawn.

Rejected alternative:

- **Validate the whole graph at load and reject the table.** One bad glyph would remove color from every glyph in the font. The cost would land at load for every font, including fonts drawn only in monochrome.

### 7. PDF output maps gradients to shadings

PdfPinata is the main consumer that is not a rasteriser. Its renderer would map the calls as follows. This ADR does not add PDF code. The mapping is here to show that the interface carries enough information.

| Call | PDF |
| --- | --- |
| `BeginClipPath` to `EndClipPath` | path operators, then `W n` inside a `q` |
| `PopClip` | `Q` |
| `FillLinearGradient` | a type 2 (axial) shading, with `/Domain [0 1]` and the matrix in the shading pattern's `/Matrix` |
| `FillRadialGradient` | a type 3 (radial) shading. PDF uses the same two-circle model as COLR v1. |
| `FillSweepGradient` | No PDF shading type sweeps. The renderer uses a type 1 (function-based) shading with a type 4 (PostScript calculator) function that computes the angle, or tessellates the sweep into type 6 (Coons patch) meshes. |
| `GradientExtend.Pad` | `/Extend [true true]` |
| `GradientExtend.Repeat`, `Reflect` | A type 3 (stitching) function that repeats or mirrors the stops over the range the clip covers |
| `PushGroup`, `PopGroup(mode)` | a transparency group form XObject, drawn with the blend mode |
| `ColorCompositeMode` | `SourceOver` is `/Normal`. The 15 separable and non-separable modes from `Screen` to `Luminosity` have PDF blend modes of the same names. The other Porter-Duff modes and `Plus` have no PDF blend mode, and need soft masks or an approximation. |

The PDF shading pattern's `/Matrix` maps pattern space to the default coordinate space of the page or form, not to the current transformation matrix. PdfPinata must combine the `transform` argument with its own page matrix.

### 8. Tests compare with HarfBuzz

A script under `tests/tools/` builds COLR v1 test fonts with fontTools' `colorLib.builder`, as the other `generate_*_font.py` scripts build their fonts. The fonts are generated, so they raise no licence question. They cover each paint format, each extend mode, each composite mode, variable paints at two instances, clip boxes in both formats, and a glyph with both v0 and v1 records.

The same script records HarfBuzz's `hb_font_paint_glyph` calls into a JSON reference. Issue B checks that the pinned uharfbuzz exposes the paint functions. If it does not, a small C program against HarfBuzz writes the same JSON. It applies HarfBuzz's transforms, its third-point projection and its color-line normalisation inside the recording, so the reference has the shape of decision 1. A recording `IPaintGlyphRenderer` in the tests produces the same JSON shape, and the test compares the two with a tolerance of 1/64 of a pixel.

## Consequences

- The changes to the public API are additive: `IPaintGlyphRenderer`, `PaintColor`, `ColorStop`, `GradientExtend`, `ColorCompositeMode`, `GlyphType.ColrPaint`, `ColorFontSupport.ColrV1` and `GlyphRendererParameters.ColorPaletteIndex`.
- Output changes for fonts with COLR v1 records, and the CHANGELOG lists each change.
  - A plain `IGlyphRenderer` that drew the base glyph outline still draws it, or now draws the v0 layers when the font has them.
  - `TryMeasureCharacterBounds` returns one entry for a COLR v1 glyph where it returned one entry per v0 layer.
  - `MeasureBounds` uses the clip box.
- `GlyphRendererParameters.Equals` and `GetHashCode` include `ColorPaletteIndex`. Two keys that differ only in palette are now unequal. This is the correct key for a cache of painted glyphs.
- A switch over `GlyphType` in caller code gets a new value to handle.
- `ColrTable` stops scanning the `BaseGlyphRecord` array linearly. Both arrays are sorted by glyph ID in the COLR chapter, so lookups use binary search.
- The renderer contract grows from 12 members to 21 for a renderer that opts in. Renderers that do not opt in see no change.

## Implementation issues

Each issue updates `PublicAPI.Unshipped.txt` and `CHANGELOG.md` where it changes the public API.

### A. COLR v1 reader and traversal

Read the version 1 header, the `BaseGlyphList`, the `LayerList` and the `ClipList` over `ReadOnlyMemory<byte>`. Read all 32 paint formats on demand during traversal. Add an internal traversal that applies the transforms, the third-point projection and the color-line normalisation, with the limits from decision 6, and that emits to an internal painter. Switch base glyph lookup to binary search. Add the `colr-paint` fuzz target and its oracle. The oracle checks that every push is popped, that traversal stays within the edge budget, and that nothing throws. Seed it with the decision 8 fonts and with hand-built fonts for a self-referencing `PaintColrGlyph`, a mutual cycle of two glyphs, an offset back to an ancestor, and a doubling chain of 60 levels.
Depends on: nothing.

### B. `IPaintGlyphRenderer` and the render path

Add the public types from decision 1, `GlyphType.ColrPaint` and `ColorFontSupport.ColrV1`. Make layout produce one `ColrPaint` glyph for a COLR v1 glyph, and make `RenderTo` choose between painting, v0 layers and the outline as decision 3 says. Fix the `==` test on `ColorFontSupport`. Add `GlyphRendererParameters.ColorPaletteIndex`. Add the decision 8 script, fonts and HarfBuzz reference for the static paint formats.
Depends on: A. The palette choice from #259 is merged.

### C. Clip boxes and computed bounds

Use format 1 clip boxes as the glyph bounds, and add the bounds pass for glyphs without a clip box. Compare the bounds with HarfBuzz's `hb_font_get_glyph_extents` on the decision 8 fonts.
Depends on: A.

### D. Variable paints and variable clip boxes

Read the COLR `ItemVariationStore` and `DeltaSetIndexMap` with the #124 readers. Apply deltas to the `Var` paint formats and to format 2 clip boxes at the instance's coordinates. Extend the HarfBuzz reference to two instances.
Depends on: A, B, C.

### E. Documentation

Document `IPaintGlyphRenderer`, the call sequence and the fallback rules on the docs website's color font page. Include a minimal recording renderer as the example, and the PDF mapping from decision 7 as a note for PDF writers.
Depends on: B.
