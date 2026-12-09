---
title: Vertical text
description: Lay out text in vertical columns for Chinese, Japanese and Korean, with upright or rotated Latin text, using LayoutMode.
---

`TextOptions.LayoutMode` sets the direction of the lines. Horizontal text is the default. The
vertical modes lay out text from top to bottom in columns, as Chinese, Japanese and Korean text is
often set.

## Layout modes

| `LayoutMode` | Lines | Glyphs |
| --- | --- | --- |
| `HorizontalTopBottom` (default) | Horizontal lines, stacked from top to bottom. | Upright. |
| `HorizontalBottomTop` | Horizontal lines, stacked from bottom to top. | Upright. |
| `VerticalLeftRight` | Vertical columns, from left to right. | Upright. |
| `VerticalRightLeft` | Vertical columns, from right to left. | Upright. |
| `VerticalMixedLeftRight` | Vertical columns, from left to right. | East Asian glyphs upright. Latin and other horizontal glyphs turned 90° clockwise. |
| `VerticalMixedRightLeft` | Vertical columns, from right to left. | As for `VerticalMixedLeftRight`. |

Traditional Chinese and Japanese books use columns from right to left. Use
`VerticalMixedRightLeft` for that, so that Latin words and numbers in the text lie on their side as
they do in print.

```csharp
using PinataLabs.Typography;

TextOptions options = new(japaneseFont)
{
    LayoutMode = LayoutMode.VerticalMixedRightLeft,
    WrappingLength = 400, // The height of a column.
};

FontRectangle size = TextMeasurer.MeasureSize("縦書きのテキストと English の混在", options);
```

The library decides which glyphs stay upright from the Unicode vertical orientation property
([UAX #50](https://www.unicode.org/reports/tr50/)). You can read that property with
`CodePoint.GetVerticalOrientationType`.

## How the options change in vertical text

The options keep their meaning, but along the other axis:

- `WrappingLength` is the **height** of a column.
- `TextAlignment` places each column from the top (`Start`), the bottom (`End`) or the centre.
- `LineSpacing` sets the distance between columns.
- `MeasureAdvance` gives the column height in the vertical direction.

## Vertical glyph forms

In vertical text the library applies the font's `vert` feature. It replaces glyphs with their
vertical forms, for example brackets and the long vowel mark `ー` turned for vertical text.
Horizontal-only features such as ligatures and `kern` are not applied to vertical glyphs. The
font's vertical kerning feature (`vkrn`) is not applied by default either. Add it to
[`FeatureTags`](./opentype-features.md#turn-on-more-features) if you want it. The older `kern`
table of a font kerns rotated glyphs only, as HarfBuzz does, even with `vkrn` turned on.

In `VerticalMixedLeftRight` and `VerticalMixedRightLeft`, the library applies the font's `vrtr`
feature to the glyphs that it turns. The feature replaces a glyph with a form that the font designed
to be turned, and the library still turns it. A font without `vrtr` turns its horizontal glyphs.

The font must have vertical metrics (`vhea` and `vmtx` tables) for good results. Fonts made for
Chinese, Japanese and Korean have them. For other fonts the library makes vertical metrics from the
horizontal ones.

## Where an upright glyph sits

An upright glyph has a vertical origin, as in HarfBuzz. The library puts that point on the middle of
the column, at the top of the advance height of the glyph:

- Across the column, the origin is at half the advance width of the glyph. It is not the middle of
  the outline. For example, the vertical form of the ideographic comma `、` stays in the upper right
  of its column.
- Along the column, the origin is the top side bearing (`vmtx`) above the top of the outline. A font
  with CFF outlines and a `VORG` table gives the origin in that table, and the library uses it. In a
  variable font, `VVAR` can change that origin for each instance, and the library applies the change.
- A font without `vmtx` gives no origin. The library centres the outline between the ascender and
  the descender, as HarfBuzz does.

The library differs from HarfBuzz 15.0.0 in two cases, and follows the OpenType specification:

- A font with CFF outlines, `vmtx` and no `VORG` table. The library uses the top side bearing.
  HarfBuzz centres the outline.
- A font with TrueType outlines and a `VORG` table. The library ignores the table. HarfBuzz uses it.

## Marks of a font without GPOS

A font with GPOS attaches a mark to its base, and the library follows the attachment in vertical
text as HarfBuzz does. A font without GPOS has no attachment, so each mark stays at its own vertical
origin on the middle of the column, with no advance. This differs from HarfBuzz 15.0.0, which places
such a mark from the boxes of the glyphs (`hb-ot-shape-fallback`). In vertical text it takes the
horizontal frame of the base without the half advance width of the base, and drops the vertical
origin of the mark. The mark lands off the edge of the column and about 960 font units above its
base for a font of 2000 units to the em. The library keeps the mark in the column. Horizontal text
matches HarfBuzz.

## Render vertical text

The `GlyphRendererParameters.LayoutMode` of each glyph tells you how it was placed:

| `GlyphLayoutMode` | Meaning |
| --- | --- |
| `Horizontal` | The glyph is in horizontal text. |
| `Vertical` | The glyph is upright in vertical text. |
| `VerticalRotated` | The glyph is turned 90° clockwise in vertical text. |

The outline points that your renderer gets are already turned. You do not need to rotate them
yourself.
