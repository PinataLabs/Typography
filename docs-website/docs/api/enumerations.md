---
title: Enumerations
description: API reference for the option enumerations of PinataLabs.Typography, and for Tag and FeatureTags.
---

Namespace: `PinataLabs.Typography`, unless stated otherwise. The first value in each table is the
default of the matching `TextOptions` property, unless stated otherwise.

## Layout

### LayoutMode

| Value | Description |
| --- | --- |
| `HorizontalTopBottom` | Horizontal lines, from top to bottom. |
| `HorizontalBottomTop` | Horizontal lines, from bottom to top. |
| `VerticalLeftRight` | Vertical columns, from left to right. All glyphs upright. |
| `VerticalRightLeft` | Vertical columns, from right to left. All glyphs upright. |
| `VerticalMixedLeftRight` | Vertical columns, from left to right. Horizontal glyphs turned 90° clockwise. |
| `VerticalMixedRightLeft` | Vertical columns, from right to left. Horizontal glyphs turned 90° clockwise. |

`LayoutModeExtensions` adds `IsHorizontal()`, `IsVertical()` and `IsVerticalMixed()`.

### TextDirection

Default: `Auto`.

| Value | Description |
| --- | --- |
| `Auto` | Find the base direction of each paragraph from its first strong character, as CSS `unicode-bidi: plaintext` does. |
| `LeftToRight` | Use a left-to-right base direction, as CSS `direction: ltr` does. |
| `RightToLeft` | Use a right-to-left base direction, as CSS `direction: rtl` does. |

All three apply the Unicode Bidirectional Algorithm, so each run of text keeps its own direction.

### TextAlignment

| Value | Description |
| --- | --- |
| `Start` | At the start of the line: left for a line of a left-to-right paragraph, right for one of a right-to-left paragraph. |
| `End` | At the end of the line. |
| `Center` | In the centre of the line. |

### TextJustification

| Value | Description |
| --- | --- |
| `None` | Do not justify. |
| `InterWord` | Add space between words. |
| `InterCharacter` | Add space between characters. |

### HorizontalAlignment

| Value | Description |
| --- | --- |
| `Left` | The left edge of the text box is at the origin. |
| `Right` | The right edge of the text box is at the origin. |
| `Center` | The centre of the text box is at the origin. |

### VerticalAlignment

| Value | Description |
| --- | --- |
| `Top` | The top edge of the text box is at the origin. |
| `Center` | The centre of the text box is at the origin. |
| `Bottom` | The bottom edge of the text box is at the origin. |

### WordBreaking

| Value | Description |
| --- | --- |
| `Standard` | Break only where the line-breaking rules allow. |
| `BreakAll` | Break between any two characters, except in Chinese, Japanese and Korean text. |
| `KeepAll` | Do not break inside Chinese, Japanese and Korean words. |
| `BreakWord` | Use `Standard`, then break words that still do not fit. |

### Hyphens

| Value | Description |
| --- | --- |
| `None` | Draw no hyphen. A line can still break after a soft hyphen (U+00AD). |
| `Manual` | A line that breaks after a soft hyphen ends with a hyphen. This is the default. |
| `Auto` | As `Manual`. A line can also break inside a word, with a hyphen, where the `TextOptions.HyphenationPatterns` of the word's language allow. |

## Glyphs and fonts

### KerningMode

| Value | Description |
| --- | --- |
| `Standard` | Apply kerning. |
| `None` | Do not apply kerning. |
| `Auto` | Apply kerning when the layout engine chooses. At present the same as `Standard`. |

### HintingMode

| Value | Description |
| --- | --- |
| `None` | Do not hint. |
| `Standard` | Apply TrueType hinting. |

### ColorFontSupport

A flags enumeration. Default: `MicrosoftColrFormat | ColrV1`.

| Value | Description |
| --- | --- |
| `None` | Do not use color glyphs. |
| `MicrosoftColrFormat` | Use the layers of COLR version 0 color glyphs. |
| `ColrV1` | Use the paint graphs of COLR version 1 color glyphs. |

See [Color fonts](../rendering/color-fonts.md#turn-color-glyphs-on-or-off).

### TextAttributes

Default for a `TextRun`: `None`.

| Value | Description |
| --- | --- |
| `None` | Normal text. |
| `Subscript` | Smaller, below the baseline. |
| `Superscript` | Smaller, above the baseline. |

### TextDecorations

A flags enumeration. Default for a `TextRun`: `None`.

| Value | Description |
| --- | --- |
| `None` | No lines. |
| `Underline` | A line under the text. |
| `Strikeout` | A line through the text. |
| `Overline` | A line over the text. |

### GlyphType

| Value | Description |
| --- | --- |
| `Fallback` | No font had a glyph for the code point. This is the missing-glyph box. |
| `Standard` | An ordinary glyph. |
| `ColrLayer` | One layer of a color glyph. |
| `Hyphen` | A hyphen that the layout added at the end of a line that breaks after a soft hyphen. Its text index is that of the soft hyphen. |
| `ColrPaint` | A COLR version 1 color glyph. An `IPaintGlyphRenderer` gets its paint graph. See [Color fonts](../rendering/color-fonts.md#paint-colr-version-1-glyphs). |

### GradientExtend

How a COLR version 1 gradient continues outside its color stops. The values are the COLR `Extend` values.

| Value | Description |
| --- | --- |
| `Pad` | The first color continues before the first stop, and the last color after the last stop. |
| `Repeat` | The gradient starts again from the first stop after the last stop. |
| `Reflect` | The gradient runs in reverse after the last stop, then forwards again. |

### ColorCompositeMode

How `IPaintGlyphRenderer.PopGroup` composites a group onto what lies below it. The 28 values are the
COLR `CompositeMode` values, in the same order: the Porter-Duff modes `Clear`, `Source`,
`Destination`, `SourceOver`, `DestinationOver`, `SourceIn`, `DestinationIn`, `SourceOut`,
`DestinationOut`, `SourceAtop`, `DestinationAtop`, `Xor` and `Plus`, the separable blend modes
`Screen`, `Overlay`, `Darken`, `Lighten`, `ColorDodge`, `ColorBurn`, `HardLight`, `SoftLight`,
`Difference`, `Exclusion` and `Multiply`, and the non-separable blend modes `Hue`, `Saturation`,
`Color` and `Luminosity`.

### FontSlopeKind

The kind of a [`FontSlope`](./font.md#fontweight-fontwidth-and-fontslope).

| Value | Description |
| --- | --- |
| `Normal` | Upright glyphs, the CSS `font-style: normal`. |
| `Italic` | Italic glyphs, the CSS `font-style: italic`. |
| `Oblique` | Glyphs that lean at the angle of `FontSlope.ObliqueAngle`, the CSS `font-style: oblique <angle>`. |

### GlyphLayoutMode

| Value | Description |
| --- | --- |
| `Horizontal` | The glyph is in horizontal text. |
| `Vertical` | The glyph is upright in vertical text. |
| `VerticalRotated` | The glyph is turned 90° clockwise in vertical text. |

## OpenType tags

Namespace: `PinataLabs.Typography.Tables.AdvancedTypographic`.

### Tag

`public readonly struct Tag : IEquatable<Tag>`

A four-letter OpenType tag.

| Member | Description |
| --- | --- |
| `Tag(uint value)` | A tag from its 32-bit value. |
| `static Parse(string value)` | A tag from its four letters, for example `Tag.Parse("ss01")`. |
| `Value` | The 32-bit value. |
| `ToString()` | The four letters. |
| implicit conversion from `FeatureTags` | Use a `FeatureTags` value where a `Tag` is needed. |
| implicit conversion from `uint` | Use a 32-bit value where a `Tag` is needed. |

### FeatureTags

`public enum FeatureTags : uint`

The registered OpenType layout features, by name, for example `SmallCapitals` (`smcp`),
`OldstyleFigures` (`onum`), `TabularFigures` (`tnum`), `Fractions` (`frac`),
`DiscretionaryLigatures` (`dlig`) and `Kerning` (`kern`). Each value is the 32-bit value of its tag.
See [OpenType features](../text/opentype-features.md) for the common ones, and the
[OpenType feature registry](https://learn.microsoft.com/typography/opentype/spec/featurelist) for
what each feature does.

### GlyphClassDef

The glyph classes of the GDEF table: `BaseGlyph`, `LigatureGlyph`, `MarkGlyph` and
`ComponentGlyph`.
