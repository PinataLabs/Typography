---
title: OpenType features
description: Turn on OpenType layout features such as small capitals, old-style figures, fractions and stylistic sets, and control kerning.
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

The features apply to the whole text. To apply a feature to only part of the text, measure or render
that part with its own `TextOptions`.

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

### You cannot turn off a feature that is always on

`FeatureTags` only adds features. There is no way to turn off a feature from the table at the top of
this page, such as `liga`. Kerning is the exception: use `KerningMode`.

## List the features of a font

`FontMetrics.GetFeatures` lists the features that a font has in its GSUB and GPOS tables. For the
stylistic sets (`ss01` to `ss20`) and the character variants (`cv01` to `cv99`), it also gives the
names that the font has for them, so that you can show a menu of features:

```csharp
using System.Globalization;

foreach (OpenTypeFeature feature in font.FontMetrics.GetFeatures(CultureInfo.GetCultureInfo("fr-FR")))
{
    Console.WriteLine($"{feature.Tag} {feature.UiName}");
}
```

Each `OpenTypeFeature` has these members:

| Member | Value |
| --- | --- |
| `Tag` | The tag, such as `ss01`. |
| `InGsub`, `InGpos` | Whether the GSUB table, the GPOS table or both list the feature. |
| `UiName` | The name for a menu, from the font's `ssXX` or `cvXX` FeatureParams, or `null`. |
| `Tooltip`, `SampleText` | The tooltip and sample text of a `cvXX` feature, or `null`. |
| `ParameterLabels` | The labels of the parameters of a `cvXX` feature. A label that the font lacks is an empty string. |

The list has one entry for each tag, sorted by tag. Names come from the font's `name` table. A name
that the font does not have in the culture is the US English one, else the first Windows one, else
the first one. With no
culture, the names are as `CultureInfo.InvariantCulture` gives them. A name is `null` when the
feature has no FeatureParams, or when the table is not valid. When a table lists a tag more than once,
the names come from the first feature of that tag that has FeatureParams; with a script, from the
features that its language system refers to.

To list only the optional features that apply to text in a script and a language, pass them. The script is
chosen as the shapers choose it: the font's script for the text, else its `DFLT`, `dflt` or `latn`
script. A language is a language system tag. When the font has no system for the language, the list
is that of the default one. The required feature of a language system is always on, so it is not
listed.

```csharp
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

IReadOnlyList<OpenTypeFeature> serbian =
    font.FontMetrics.GetFeatures(ScriptClass.Cyrillic, Tag.Parse("SRB "));
```

A tag from this list works in `TextOptions.FeatureTags`.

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
