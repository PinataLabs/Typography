// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using PinataLabs.Typography.Unicode;
using static PinataLabs.Typography.TextLayout;

namespace PinataLabs.Typography;

/// <summary>
/// The soft hyphens (U+00AD) of a text, and the hyphens that <see cref="Hyphens.Manual"/> draws at the end of the lines
/// that break after them, as CSS Text 3 <c>hyphens: manual</c> does.
/// <para>
/// The hyphen is a glyph of the font of the word before the soft hyphen: U+2010, or U+002D when the font lacks U+2010.
/// It is shaped alone, as a browser shapes it, with the script, direction, features, language and text attributes of
/// that word, so a right-to-left word and vertical text take their own glyph and position. It takes the place of the
/// soft hyphen in the line, with its offset, grapheme and cluster, so its text index is that of the soft hyphen.
/// </para>
/// </summary>
internal sealed class SoftHyphens
{
    private const int SoftHyphen = 0x00AD;

    // U+2010 HYPHEN, else U+002D HYPHEN-MINUS.
    private static readonly char[] HyphenCharacters = ['\u2010', '-'];

    // The UTF-16 index and the grapheme index of each soft hyphen, by its code point index.
    private readonly Dictionary<int, (int StringIndex, int GraphemeIndex)> softHyphens;
    private readonly Dictionary<StreamFontMetrics, Font> fonts;
    private readonly TextOptions options;
    private readonly sbyte[] levels;
    private readonly bool isHorizontal;
    private readonly bool isVerticalMixed;
    private readonly Dictionary<(StreamFontMetrics Font, TextRun Run, TextDirection Direction, ScriptClass? Script), ShapedHyphen?> shaped = [];

    private SoftHyphens(
        Dictionary<int, (int StringIndex, int GraphemeIndex)> softHyphens,
        Dictionary<StreamFontMetrics, Font> fonts,
        TextOptions options,
        sbyte[] levels)
    {
        this.softHyphens = softHyphens;
        this.fonts = fonts;
        this.options = options;
        this.levels = levels;
        this.isHorizontal = options.LayoutMode.IsHorizontal();
        this.isVerticalMixed = options.LayoutMode.IsVerticalMixed();
    }

    /// <summary>
    /// Gets the soft hyphens of the text, or <see langword="null"/> when the options draw no hyphen or the text has no
    /// soft hyphen.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The options of the text.</param>
    /// <param name="fonts">The fonts that the glyphs of the text can come from.</param>
    /// <param name="levels">The bidi level of each code point of the text, before rule L1.</param>
    /// <returns>The soft hyphens, or <see langword="null"/>.</returns>
    public static SoftHyphens? Create(ReadOnlySpan<char> text, TextOptions options, IEnumerable<Font> fonts, sbyte[] levels)
    {
        if (options.Hyphens != Hyphens.Manual || text.IndexOf((char)SoftHyphen) < 0)
        {
            return null;
        }

        Dictionary<int, (int, int)> softHyphens = [];
        int codePointIndex = 0;
        int stringIndex = 0;
        int graphemeIndex = 0;
        SpanGraphemeEnumerator graphemes = new(text);
        while (graphemes.MoveNext())
        {
            SpanCodePointEnumerator codePoints = new(graphemes.Current);
            while (codePoints.MoveNext())
            {
                if (codePoints.Current.Value == SoftHyphen)
                {
                    softHyphens[codePointIndex] = (stringIndex, graphemeIndex);
                }

                codePointIndex++;
                stringIndex += codePoints.Current.Utf16SequenceLength;
            }

            graphemeIndex++;
        }

        Dictionary<StreamFontMetrics, Font> byMetrics = [];
        foreach (Font font in fonts)
        {
            byMetrics.TryAdd(font.FontMetrics.StreamMetrics, font);
        }

        return new(softHyphens, byMetrics, options, levels);
    }

    /// <summary>
    /// Returns a value indicating whether the glyphs of the line before the position, with the hyphen that a break there
    /// adds, are shorter than the wrapping length. A break that adds no hyphen always fits.
    /// </summary>
    /// <param name="line">The line, in logical order.</param>
    /// <param name="position">The code point index where the line would break.</param>
    /// <param name="wrappingLength">The wrapping length, in inches.</param>
    /// <returns><see langword="true"/> if the line fits.</returns>
    public bool Fits(TextLine line, int position, float wrappingLength)
    {
        if (!this.TryGetHyphen(line, position, out TextLine.GlyphLayoutData[]? hyphen))
        {
            return true;
        }

        float advance = 0;
        for (int i = 0; i < line.Count && line[i].Offset < position; i++)
        {
            advance += line[i].ScaledAdvance;
        }

        foreach (TextLine.GlyphLayoutData glyph in hyphen)
        {
            advance += glyph.ScaledAdvance;
        }

        // The line breaker takes a glyph that reaches the wrapping length as one that overflows it.
        return advance < wrappingLength;
    }

    /// <summary>
    /// Ends each line that wraps after a soft hyphen with a hyphen, at the break that the line breaker fitted it at. A
    /// line that a mandatory break or the end of the text ends takes none.
    /// </summary>
    /// <param name="lines">The lines, each in logical order.</param>
    public void AddHyphens(List<TextLine> lines)
    {
        foreach (TextLine line in lines)
        {
            if (line.BreakPosition is int position && this.TryGetHyphen(line, position, out TextLine.GlyphLayoutData[]? hyphen))
            {
                line.EndWithHyphen(hyphen);
            }
        }
    }

    // The hyphen that a break at the position adds to the line, if the position is after a soft hyphen of the line and
    // the font of its word has a hyphen.
    private bool TryGetHyphen(TextLine line, int position, [NotNullWhen(true)] out TextLine.GlyphLayoutData[]? hyphen)
    {
        hyphen = null;
        if (!this.softHyphens.TryGetValue(position - 1, out (int StringIndex, int GraphemeIndex) softHyphen))
        {
            return false;
        }

        // The word is its last letter before the break: a glyph that is not a mark or a default ignorable code point, such
        // as a ZWJ or a soft hyphen, which can take another script, direction or fallback font. A word of those alone is
        // its last glyph that is not a soft hyphen.
        int word = -1;
        int letter = -1;
        for (int i = 0; i < line.Count && line[i].Offset < position; i++)
        {
            CodePoint codePoint = line[i].CodePoint;
            if (codePoint.Value != SoftHyphen)
            {
                word = i;
                if (!CodePoint.IsMark(codePoint) && !UnicodeUtility.IsDefaultIgnorableCodePoint((uint)codePoint.Value))
                {
                    letter = i;
                }
            }
        }

        word = letter >= 0 ? letter : word;

        if (word < 0)
        {
            return false;
        }

        TextLine.GlyphLayoutData data = line[word];
        GlyphMetrics metrics = data.Metrics[0];
        TextDirection direction = (this.levels[data.Offset] & 1) == 0 ? TextDirection.LeftToRight : TextDirection.RightToLeft;
        ScriptClass? script = CodePoint.GetScriptClass(data.CodePoint) is ScriptClass s and not (ScriptClass.Common or ScriptClass.Inherited or ScriptClass.Unknown) ? s : null;
        (StreamFontMetrics, TextRun, TextDirection, ScriptClass?) key = (metrics.FontMetrics, metrics.TextRun, direction, script);
        if (!this.shaped.TryGetValue(key, out ShapedHyphen? shape))
        {
            shape = this.Shape(metrics.FontMetrics, metrics.TextRun, direction, script);
            this.shaped.Add(key, shape);
        }

        if (shape is null)
        {
            return false;
        }

        bool isRotated = this.isVerticalMixed && !shape.IsInUprightRun;
        bool alongWidth = this.isHorizontal || isRotated;
        hyphen = new TextLine.GlyphLayoutData[shape.Metrics.Length];
        for (int i = 0; i < hyphen.Length; i++)
        {
            GlyphMetrics glyph = shape.Metrics[i];
            float advance = alongWidth
                ? glyph.AdvanceWidth * data.PointSize / glyph.ScaleFactor.X
                : glyph.AdvanceHeight * data.PointSize / glyph.ScaleFactor.Y;

            // The line height of the glyph, as the line breaker takes it for each glyph.
            float scaleY = data.PointSize / glyph.ScaleFactor.Y;
            IMetricsHeader header = alongWidth ? glyph.FontMetrics.HorizontalMetrics : glyph.FontMetrics.VerticalMetrics;
            float lineHeight = glyph.UnitsPerEm * scaleY;
            float delta = ((header.LineHeight * scaleY) - lineHeight) * .5F;
            float ascender = (header.Ascender * scaleY) - (Math.Min((short)0, glyph.TopSideBearing) * scaleY) - delta;
            float descender = Math.Abs(header.Descender * scaleY) - delta;

            hyphen[i] = new(
                [glyph],
                [softHyphen.StringIndex],
                data.PointSize,
                advance,
                lineHeight,
                ascender,
                descender,
                softHyphen.GraphemeIndex,
                position - 1,
                isRotated,
                false,
                softHyphen.StringIndex,
                false);
        }

        return true;
    }

    // Shapes the hyphen alone with the font, the run and the direction and script of its word.
    private ShapedHyphen? Shape(StreamFontMetrics fontMetrics, TextRun run, TextDirection direction, ScriptClass? script)
    {
        if (!this.fonts.TryGetValue(fontMetrics, out Font? font))
        {
            return null;
        }

        // A color glyph is drawn plain, as one glyph. A script that the options name holds for the hyphen as for its word.
        TextOptions runOptions = run.ShapingOptions ?? this.options;
        TextOptions shaping = runOptions.ForShaping(runOptions.Features, runOptions.Language, runOptions.ResolvedFeatures);
        shaping.Script = runOptions.Script ?? script;
        shaping.ColorFontSupport = ColorFontSupport.None;

        foreach (char hyphen in HyphenCharacters)
        {
            if (!fontMetrics.TryGetGlyphId(new CodePoint(hyphen), out _))
            {
                continue;
            }

            GlyphPositioningCollection positionings = FontRunShaper.Shape(font, [hyphen], shaping, direction, run);
            if (positionings.Count == 0)
            {
                return null;
            }

            GlyphMetrics[] metrics = new GlyphMetrics[positionings.Count];
            for (int i = 0; i < metrics.Length; i++)
            {
                metrics[i] = positionings.GetMetrics(i).AsHyphen(run);
            }

            return new(metrics, positionings[0].IsInUprightRun);
        }

        return null;
    }

    /// <summary>
    /// The glyphs of a hyphen, in font units, and whether they stand upright in vertical mixed text.
    /// </summary>
    /// <param name="Metrics">The glyphs, in logical order.</param>
    /// <param name="IsInUprightRun">Whether the glyphs stand upright in vertical mixed text.</param>
    private sealed record ShapedHyphen(GlyphMetrics[] Metrics, bool IsInUprightRun);
}
