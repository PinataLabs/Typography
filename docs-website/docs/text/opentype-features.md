---
title: OpenType features
description: Turn OpenType layout features such as small capitals, ligatures and stylistic sets on or off, for all of the text or a span, set the language system, and control kerning.
---

An OpenType font can have optional typographic features in its GSUB (glyph substitution) and GPOS
(glyph positioning) tables. Each feature has a four-letter tag, such as `smcp` for small capitals.

## Features that are always on

The library applies the features that correct text needs, for every run of text:

| Tag | Feature |
| --- | --- |
| `rvrn` | Required variation alternates |
| `ltra`, `ltrm`, `rtla`, `rtlm` | Left-to-right and right-to-left alternates and mirrored forms |
| `ccmp` | Glyph composition and decomposition |
| `locl` | Localized forms |
| `rlig` | Required ligatures |
| `mark`, `mkmk` | Mark positioning (accents) |
| `calt` | Contextual alternates |
| `clig` | Contextual ligatures |
| `liga` | Standard ligatures, such as *fi* and *fl* |
| `rclt` | Required contextual alternates |
| `curs` | Cursive positioning |
| `kern` | Kerning |

In vertical text, `vert` replaces the horizontal-only features `calt`, `clig`, `liga`, `rclt`,
`curs` and `kern`. The [complex-script shapers](./international-text.md#complex-scripts) add the
features their scripts need, for example `init`, `medi` and `fina` for Arabic.

A feature has an effect only if the font has it. Most fonts have only some of them.

## Turn on more features

Add tags to `TextOptions.FeatureTags`. The `FeatureTags` enumeration names the registered features,
and `Tag.Parse` makes a tag from its four letters:

```csharp
using PinataLabs.Typography;
using PinataLabs.Typography.Tables.AdvancedTypographic;

TextOptions options = new(font)
{
    FeatureTags =
    [
        FeatureTags.SmallCapitals,   // smcp
        FeatureTags.OldstyleFigures, // onum
        Tag.Parse("ss01"),           // Stylistic set 1
    ],
};
```

`FeatureTags` values convert to `Tag` without a cast. Use `Tag.Parse` for tags that the enumeration
does not have, such as the stylistic sets `ss01` to `ss20` and the character variants `cv01` to
`cv99`.

The features apply to the whole text. To apply a feature to only part of the text, see
[Features for part of the text](#features-for-part-of-the-text).

Some features that are often useful:

| `FeatureTags` value | Tag | Effect |
| --- | --- | --- |
| `SmallCapitals` | `smcp` | Lower-case letters as small capitals. |
| `SmallCapitalsFromCapitals` | `c2sc` | Capital letters as small capitals. |
| `OldstyleFigures` | `onum` | Figures that rise and fall like lower-case letters. |
| `LiningFigures` | `lnum` | Figures that are all the height of capitals. |
| `TabularFigures` | `tnum` | Figures that are all the same width, for tables of numbers. |
| `ProportionalFigures` | `pnum` | Figures with their natural widths. |
| `SlashedZero` | `zero` | A zero with a slash, to tell it from the letter O. |
| `Fractions` | `frac` | Fractions such as 1/2 set as one fraction glyph or a built-up fraction. |
| `Ordinals` | `ordn` | Ordinal forms, such as the *o* in 1º. |
| `DiscretionaryLigatures` | `dlig` | Decorative ligatures, such as *ct* and *st*. |
| `HistoricalLigatures` | `hlig` | Historical ligatures. |
| `Swash` | `swsh` | Swash forms. |
| `CaseSensitiveForms` | `case` | Punctuation moved up to fit capital letters. |

The full list of registered tags is in the
[OpenType feature registry](https://learn.microsoft.com/typography/opentype/spec/featurelist).

### Fractions

When you turn on `frac`, the library finds the digits on each side of a slash (`/`) or a fraction
slash (U+2044). It applies the numerator (`numr`) feature to the digits before the slash and the
denominator (`dnom`) feature to the digits after it. Other digits are not changed.

```csharp
options.FeatureTags = [FeatureTags.Fractions];
TextMeasurer.MeasureSize("Add 3/4 cup of flour", options);
```

## Turn features on or off

`TextOptions.Features` takes a list of `ShapingFeature` values. Each one names a tag and turns it on
or off. It can turn off a feature that is always on, such as `liga`:

```csharp
TextOptions options = new(font)
{
    Features =
    [
        new ShapingFeature(Tag.Parse("liga"), false), // no standard ligatures
        new ShapingFeature(Tag.Parse("tnum"), true),  // tabular figures
    ],
};
```

The features of the text are `FeatureTags`, each turned on, and then `Features`. When a tag is in the
list more than once, the last entry counts. A complex-script shaper still turns on the features its
script needs, unless `Features` turns them off.

## Features for part of the text

`TextRun.Features` turns features on or off for a range of graphemes. The features of the run merge
with those of the options by tag, and the entry of the run wins. `null`, the default, keeps the
features of the options.

```csharp
TextOptions options = new(font)
{
    Features = [new ShapingFeature(Tag.Parse("liga"), false)],
    TextRuns =
    [
        // Graphemes 4 to 8 have ligatures, and old-style figures too.
        new TextRun
        {
            Start = 4,
            End = 9,
            Features =
            [
                new ShapingFeature(Tag.Parse("liga"), true),
                new ShapingFeature(Tag.Parse("onum"), true),
            ],
        },
    ],
};
```

The library shapes the text in separate pieces where the features or the language change, as a
caller of HarfBuzz shapes a buffer for each. A ligature does not form across that boundary.

## Language system

A font can have features for a language, such as Turkish forms of *i* in `locl`. Set
`TextOptions.Language` to the OpenType language system tag, which is four characters with trailing
spaces. `TextRun.Language` sets it for a range of graphemes:

```csharp
options.Language = Tag.Parse("TRK ");
options.TextRuns = [new TextRun { Start = 0, End = 5, Language = Tag.Parse("ROM ") }];
```

`null`, the default, uses the default language system of the font. A run with a `null` language uses
the language of the options. When a font has no language system for the tag, the default language
system applies.

## Kerning

Kerning adjusts the space between pairs of glyphs, for example to move `A` and `V` closer together.
The library uses the GPOS `kern` feature. If the font has no GPOS kerning, the library uses the
older `kern` table.

| `KerningMode` | Effect |
| --- | --- |
| `Standard` (default) | Apply kerning from the font. |
| `Auto` | Apply kerning when the layout engine chooses. At present this has the same effect as `Standard`. |
| `None` | Do not apply kerning. |

```csharp
options.KerningMode = KerningMode.None;
```

A `kern` entry in `Features` overrides `KerningMode`, as `font-feature-settings` overrides
`font-kerning` in CSS. `-kern` turns kerning off, the `kern` table too, and `+kern` turns it on when
`KerningMode` is `None`. Put the entry in `TextRun.Features` to change kerning for part of the text.
A `kern` tag in `FeatureTags` does not override `KerningMode`.
