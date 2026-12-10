---
title: Wrapping and alignment
description: Wrap text at a width, break long words, align and justify lines, place the text box around the origin, and set line spacing and tab width.
---

`TextOptions` controls how text is broken into lines and where the lines go. This page covers the
options for paragraphs of horizontal text. The same options work for
[vertical text](./vertical-text.md), with the axes swapped.

## Wrap lines

Set `WrappingLength` to the width of the text box, in pixels. The library breaks lines at the
places that [UAX #14](https://www.unicode.org/reports/tr14/) allows, for example after a space or a
hyphen. The default is `-1`, which turns wrapping off: then the text breaks only at line breaks in
the text itself (`\n`, `\r\n`, and the other Unicode line separators).

```csharp
using PinataLabs.Typography;

TextOptions options = new(font)
{
    WrappingLength = 300,
};
```

A line ends at the last break opportunity before the character that does not fit. A grapheme stays
on one line: a break opportunity inside a grapheme, such as between a space and a combining mark
after it, moves to the end of the grapheme. A break at a character that has no glyph, such as a
variation selector after a line feed, moves to the next character that has one.

Each paragraph separator starts a new line, also when wrapping is off: a line feed, a carriage
return, CR LF, U+0085, U+2029 and U+001C to U+001E. Each paragraph has its own
[base direction](#text-direction).

To break lines in your own layout code, see [Line breaking](../unicode/line-breaking.md).

## Break long words

A word that is longer than the line does not fit. `WordBreaking` says what to do:

| Value | Behaviour |
| --- | --- |
| `Standard` (default) | Break only where the line-breaking rules allow. A long word overflows the line. |
| `BreakAll` | Break between any two characters to prevent overflow. Chinese, Japanese and Korean text uses its normal rules. |
| `KeepAll` | Do not break inside Chinese, Japanese and Korean words. Other text breaks as for `Standard`. |
| `BreakWord` | Break as for `Standard`. If a word still does not fit, break it between characters. |

```csharp
options.WordBreaking = WordBreaking.BreakWord; // Good for URLs and long identifiers.
```

These values follow the CSS `word-break` and `overflow-wrap` properties.

## Hyphens at soft hyphens

A soft hyphen (U+00AD) marks a place where a word can break. When a line breaks after a soft
hyphen, the line ends with a hyphen. Where the line does not break, the soft hyphen is not drawn.
`Hyphens` controls this, as the CSS `hyphens` property does:

| Value | Behaviour |
| --- | --- |
| `Manual` (default) | A line that breaks after a soft hyphen ends with a hyphen. |
| `None` | No hyphen is drawn. A line can still break after a soft hyphen. This is the layout of version 1.0. |

```csharp
TextOptions options = new(font)
{
    WrappingLength = 300,
};

// "hyphen-" ends the first line if "hyphenation" does not fit.
TextRenderer.RenderTextTo(renderer, "hyphen\u00ADation", options);
```

The hyphen comes from the font of the word before the soft hyphen: U+2010 HYPHEN, or U+002D
HYPHEN-MINUS when the font does not have U+2010. A font that has neither draws no hyphen. The
hyphen is shaped with the script, direction, features and language of its word. In a right-to-left
word, the hyphen is at the left end of the word. In vertical text, the hyphen gets the glyph and
the advance that the font gives for vertical text.

The hyphen is part of the line:

- The line must fit `WrappingLength` with its hyphen. If it does not, the line breaks at an earlier
  opportunity. With `WordBreaking.BreakAll` or `BreakWord`, the line breaks before the last
  character of the word instead.
- `TextMeasurer` measures the hyphen. In `TryMeasureCharacterBounds` and the other per-character
  methods, the entry of the soft hyphen gives the hyphen's code point and size. `StringIndex` and
  `GraphemeIndex` are those of the soft hyphen.
- Justification keeps the hyphen at the end of the line.

Your renderer gets the hyphen with `GlyphType.Hyphen` in `GlyphRendererParameters`. A renderer that
draws only `GlyphType.Standard` glyphs does not draw the hyphen. Code that turns glyphs back into
text can skip `GlyphType.Hyphen` glyphs to join the word again.

The library does not hyphenate words that have no soft hyphen.

## Align lines in the box

`TextAlignment` places each line inside the text box. The box is `WrappingLength` wide, or as wide as
the longest line when wrapping is off.

| Value | Left-to-right text | Right-to-left text |
| --- | --- | --- |
| `Start` (default) | Left | Right |
| `End` | Right | Left |
| `Center` | Centre | Centre |

`Start` and `End` follow the direction of the paragraph of each line, so the same options work for English and Arabic.

## Justify lines

`TextJustification` stretches lines to fill the full width of the box. It needs a `WrappingLength`.

| Value | Behaviour |
| --- | --- |
| `None` (default) | No justification. |
| `InterWord` | Add space between words. Best for languages that put spaces between words, such as English. |
| `InterCharacter` | Add space between characters. Best for languages such as Japanese. |

```csharp
TextOptions justified = new(font)
{
    WrappingLength = 300,
    TextJustification = TextJustification.InterWord,
};
```

The last line of the text is not stretched. A line that is already as wide as the box, or wider,
is not changed.

## Place the box around the origin

`Origin` is the point where the layout is anchored. `HorizontalAlignment` and `VerticalAlignment`
say which part of the text box is at the origin:

| Option | Value | The origin is at the box's |
| --- | --- | --- |
| `HorizontalAlignment` | `Left` (default) | left edge |
| | `Center` | horizontal centre |
| | `Right` | right edge |
| `VerticalAlignment` | `Top` (default) | top edge |
| | `Center` | vertical centre |
| | `Bottom` | bottom edge |

This centres a label on a point:

```csharp
using System.Numerics;

TextOptions label = new(font)
{
    Origin = new Vector2(200, 100),
    HorizontalAlignment = HorizontalAlignment.Center,
    VerticalAlignment = VerticalAlignment.Center,
};
```

`TextAlignment` and `HorizontalAlignment` are different. `TextAlignment` places lines *inside* the
box. `HorizontalAlignment` places the *box* relative to the origin. To centre a wrapped paragraph on
a point, set both to their centre values.

## Line spacing

`LineSpacing` multiplies the line height from the font. The default is `1`. It must not be `0`.

```csharp
options.LineSpacing = 1.5F; // One and a half times the font's line height.
```

## Tabs

`TabWidth` sets the width of a tab character, as a number of spaces (U+0020) in the current font.
The default, `-1`, uses the advance of the font's tab glyph. If the font has no tab glyph, that is the advance of its missing-glyph box.

A value of `0` or more gives each tab exactly that many times the advance of the space glyph, whether or not the font has a tab glyph.
The width is fixed for each tab. It does not align to tab stops.

```csharp
options.TabWidth = 4;
```

## Text direction

`TextDirection` sets the base direction of the text, as the CSS `direction` property does. The
default, `Auto`, finds the direction of each paragraph from its first strong character. Mixed English and Arabic text comes out
in the right order with all three values. `TextAlignment.Start` and `TextAlignment.End` follow the
base direction of the paragraph of each line. See
[International text](./international-text.md#right-to-left-and-bidirectional-text).
