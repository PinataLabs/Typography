---
title: Fallback fonts
description: Use fallback font families to show characters that the main font does not have, such as emoji, symbols and other scripts.
---

No font has every character. When the main font has no glyph for a character, the library can take
the glyph from another font. You list those fonts in `TextOptions.FallbackFontFamilies`.

## Set fallback families

```csharp
using PinataLabs.Typography;

FontCollection fonts = new();
Font latin = fonts.Add("fonts/OpenSans-Regular.ttf").CreateFont(16);
FontFamily emoji = fonts.Add("fonts/TwemojiMozilla.ttf");
FontFamily japanese = fonts.Add("fonts/NotoSansJP-Regular.otf");

TextOptions options = new(latin)
{
    FallbackFontFamilies = [japanese, emoji],
};

FontRectangle size = TextMeasurer.MeasureSize("Hello 世界 😀", options);
```

The library uses the font of the run for each character that it has a glyph for. The font of the
run is `TextOptions.Font`, or the `Font` of the [`TextRun`](./rich-text.md) that the character is
in. For the other characters, the library tries each family in `FallbackFontFamilies`, in list
order.

The library makes each fallback font at the same size and the same requested style as
`TextOptions.Font`.

Each fallback font is shaped with its own metrics and its own OpenType tables, so a Japanese
fallback font gets correct Japanese shaping inside Latin text.

## One font for a grapheme cluster

A [grapheme cluster](../unicode/code-points-and-graphemes.md) is what a reader sees as one
character: a letter with its accents, an emoji sequence, or a conjunct of an Indic script. When the
font of the run lacks a character of a grapheme cluster, the whole grapheme cluster goes to the
first fallback font that has a glyph for each of its characters. The characters that the font of
the run has go to that fallback font too. Browsers pick a font for a grapheme cluster in the same
way.

One font can then shape the grapheme cluster:

- `❤️‍🔥` is a heart, a variation selector, a zero width joiner and a fire. A text font can have
  the heart and lack the fire. The emoji font draws all four characters, so its glyph for the
  sequence shows.
- `x́` is a letter and a combining acute. If the font of the run has the acute and lacks the
  letter, the fallback font draws the letter and the acute, and attaches the acute with its own
  anchors.
- A Devanagari conjunct stays in one font, so the font can use its half forms and ligatures.

Invisible characters, such as the zero width joiner and the variation selectors, do not count. A
fallback font can draw a grapheme cluster without a glyph for them.

The font of the run keeps a grapheme cluster that one of its ligatures joins to a grapheme cluster
that it draws whole. The missing characters of that grapheme cluster follow the rule of the next
section. So a missing accent does not change how the letters around it are drawn. For example, if
the font of the run ligates `a` and `b` and lacks the acute, `áb` keeps the ligature, and the acute
of the fallback font goes on its `a` part. A browser shapes each font run alone, so it breaks the
ligature there. For a ligature that a script requires, such as the Arabic lam-alef, a broken
ligature is a wrong letter form.

## When no font has the whole grapheme cluster

Sometimes no fallback font has every character of the grapheme cluster. Then the library uses
single characters. Each character that the font of the run lacks takes the first fallback font
that has a glyph for it. The other characters stay in the font of the run. This also follows the
browsers, which match the characters one at a time when no font has the whole grapheme cluster. A
grapheme cluster in two fonts shows more of the text than a missing-glyph box does.

A base and its marks then come from different fonts. The main font can have a letter and lack an
accent on it, and the fallback font can have the accent and lack the letter. The library places
the marks of such a cluster after every font has positioned its own glyphs:

- A mark of the fallback font goes over or under the base of the main font, not after the base
  on the baseline.
- Each mark stacks on the marks before it in the cluster, where they are, whichever font drew them.
- A mark on a ligature of the main font goes on the component of the ligature that the mark
  follows.

## When no font has the character

If no font in the list has the character, the library uses the missing-glyph box (glyph 0) of the
main font. The glyph comes to your renderer with `GlyphType.Fallback`, so you can find characters
that the text cannot show:

```csharp
public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
{
    if (parameters.GlyphType == GlyphType.Fallback)
    {
        Console.WriteLine($"No font has {parameters.CodePoint}");
    }

    return true;
}
```

## Choose fallback fonts

- Put the font that covers the most missing characters first. The library checks the list in
  order for each grapheme cluster.
- Prefer fonts that are made to work together, such as the Noto family. Their sizes and baselines
  match, so the mixed text looks even.
- For emoji, use a color font such as Twemoji or Noto Color Emoji with COLR glyphs. See
  [Color fonts](../rendering/color-fonts.md).
- On a server, ship the fallback fonts with your application. Do not rely on the fonts installed
  on the machine. See [System fonts](../fonts/system-fonts.md#containers-and-servers).
