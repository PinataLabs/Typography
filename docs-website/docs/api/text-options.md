---
title: TextOptions and TextRun
description: API reference for TextOptions, the layout settings for measuring and rendering, and TextRun, which styles part of the text.
---

Namespace: `PinataLabs.Typography`. Guides: [Wrapping and alignment](../text/wrapping-and-alignment.md),
[Rich text](../text/rich-text.md).

## TextOptions

`public class TextOptions`

The settings that `TextMeasurer` and `TextRenderer` use to lay out text. A `TextOptions` object is
mutable. Do not change one while another thread uses it.

### Constructors

| Constructor | Description |
| --- | --- |
| `TextOptions(Font font)` | Options with `font` and the default value of every other property. |
| `TextOptions(TextOptions options)` | A copy of `options`. The lists in it are copied too. |

### Properties

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| `Font` | `Font` | (required) | The font of the text. Must not be `null`. |
| `FallbackFontFamilies` | `IReadOnlyList<FontFamily>` | empty | Families to take glyphs from when the font has none. See [Fallback fonts](../text/fallback-fonts.md). |
| `Dpi` | `float` | `72` | The resolution, in dots per inch. Must not be negative. At 72, one point is one pixel. |
| `Origin` | `Vector2` | `(0, 0)` | The point that the text box is placed at. |
| `WrappingLength` | `float` | `-1` | The width of the text box in pixels (the height, for vertical text). Lines wrap at this length. `-1` turns wrapping off. |
| `WordBreaking` | `WordBreaking` | `Standard` | How to break words that do not fit. |
| `Hyphens` | `Hyphens` | `Manual` | Whether a line that breaks after a soft hyphen (U+00AD) ends with a hyphen, and whether words break by hyphenation patterns, as CSS `hyphens`. See [Hyphens at soft hyphens](../text/wrapping-and-alignment.md#hyphens-at-soft-hyphens). |
| `HyphenationPatterns` | `IReadOnlyDictionary<Tag, HyphenationPatterns>` | empty | The patterns that `Hyphens.Auto` uses, by OpenType language system tag. Must not be `null`. See [Hyphenate words with patterns](../text/wrapping-and-alignment.md#hyphenate-words-with-patterns). |
| `LineSpacing` | `float` | `1` | A multiple of the font's line height. Must not be `0`. |
| `TextDirection` | `TextDirection` | `Auto` | The base direction of the text, as CSS `direction`. `Auto` finds the direction of each paragraph from its first strong character. |
| `TabWidth` | `float` | `-1` | The width of a tab, as a number of spaces. `-1` uses the font's tab glyph. |
| `TextAlignment` | `TextAlignment` | `Start` | How each line is placed in the text box. |
| `TextJustification` | `TextJustification` | `None` | How lines are stretched to the width of the box. Needs `WrappingLength`. |
| `HorizontalAlignment` | `HorizontalAlignment` | `Left` | Which part of the text box is at `Origin`, horizontally. |
| `VerticalAlignment` | `VerticalAlignment` | `Top` | Which part of the text box is at `Origin`, vertically. |
| `LayoutMode` | `LayoutMode` | `HorizontalTopBottom` | Horizontal lines or vertical columns. See [Vertical text](../text/vertical-text.md). |
| `KerningMode` | `KerningMode` | `Standard` | Whether to apply kerning. |
| `HintingMode` | `HintingMode` | `None` | Whether to apply TrueType hinting. See [Hinting](../rendering/hinting.md). |
| `ColorFontSupport` | `ColorFontSupport` | `MicrosoftColrFormat \| ColrV1` | Whether to use color glyphs. See [Color fonts](../rendering/color-fonts.md). |
| `ColorPalette` | `ColorPalette` | `Default` | The CPAL palette for color glyphs: `Default`, `Light`, `Dark` or `FromIndex(n)`. See [Color fonts](../rendering/color-fonts.md#choose-a-palette). |
| `FeatureTags` | `IReadOnlyList<Tag>` | empty | More OpenType features to apply. See [OpenType features](../text/opentype-features.md). |
| `Features` | `IReadOnlyList<ShapingFeature>` | empty | OpenType features to turn on or off. Applied after `FeatureTags`. The last entry for a tag counts. A `kern` entry overrides `KerningMode`. Must not be `null`. |
| `Language` | `Tag?` | `null` | The OpenType language system of the text, such as `Tag.Parse("TRK ")`. `null` is the default language system of the font. |
| `TextRuns` | `IReadOnlyList<TextRun>` | empty | Runs that style parts of the text. |

## TextRun

`public class TextRun`

A part of the text with its own font, decorations or attributes. You can subclass it to carry your
own data to a renderer.

| Member | Description |
| --- | --- |
| `TextRun()` | Makes an empty run. |
| `Start` | The index of the first grapheme of the run. Inclusive. |
| `End` | The index after the last grapheme of the run. Exclusive. |
| `Font` | The font of the run. `null` means `TextOptions.Font`. |
| `TextAttributes` | `None`, `Subscript` or `Superscript`. |
| `TextDecorations` | `None`, or any combination of `Underline`, `Strikeout` and `Overline`. |
| `Features` | Features to turn on or off for the run. They merge with `TextOptions.Features` by tag, and the entry of the run wins. `null` means the features of the options. |
| `Language` | The OpenType language system of the run. `null` means `TextOptions.Language`. |
| `Slice(ReadOnlySpan<char> text)` | The part of `text` that the run covers. |

`Start` and `End` count graphemes, not `char` values. Text outside every run uses
`TextOptions.Font`.

The library does not change your `TextRun` objects, so you can reuse them.
It clamps `Start` and `End` to the grapheme count and drops runs that are empty after clamping.
When runs overlap or nest, the run that is later in the list wins for the overlapping part, and the
earlier run continues after it. The order of `Start` values does not matter.

## HyphenationPatterns

`public sealed class HyphenationPatterns`

The TeX hyphenation patterns of one language, which `Hyphens.Auto` uses to find where a word may
break. The package has no patterns. Load them with `Load`.

| Member | Description |
| --- | --- |
| `static Load(TextReader reader, int leftMin = 2, int rightMin = 3)` | Reads the `\patterns{...}` and `\hyphenation{...}` commands of a TeX file, or a list of patterns separated by white space. Throws `ArgumentOutOfRangeException` when `leftMin` or `rightMin` is less than 1, and `FormatException` when a pattern is not valid. |
| `LeftMin` | The least number of letters before a hyphen. A letter with its combining marks counts once. |
| `RightMin` | The least number of letters after a hyphen. |
| `Hyphenate(ReadOnlySpan<char> word)` | The indices in `word`, in ascending order, where a hyphen may follow the character before the index. Never between a letter and its marks. |
