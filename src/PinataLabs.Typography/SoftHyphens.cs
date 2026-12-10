// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;
using static PinataLabs.Typography.TextLayout;

namespace PinataLabs.Typography;

/// <summary>
/// The soft hyphens (U+00AD) of a text, the places in its words that <see cref="Hyphens.Auto"/> adds, and the hyphens
/// that <see cref="Hyphens.Manual"/> and <see cref="Hyphens.Auto"/> draw at the end of the lines that break there, as
/// CSS Text 3 <c>hyphens: manual</c> and <c>hyphens: auto</c> do.
/// <para>
/// The hyphen is a glyph of the font of the word before the break: U+2010, or U+002D when the font lacks U+2010.
/// It is shaped alone, as a browser shapes it, with the script, direction, features, language and text attributes of
/// that word, so a right-to-left word and vertical text take their own glyph and position. After a soft hyphen it
/// takes the place of the soft hyphen in the line, with its offset, grapheme and cluster, so its text index is that of
/// the soft hyphen. At a break that <see cref="Hyphens.Auto"/> adds there is no soft hyphen, so its text index is that
/// of the last letter of the word before it.
/// </para>
/// </summary>
internal sealed class SoftHyphens
{
    private const int SoftHyphen = 0x00AD;

    // U+2010 HYPHEN, else U+002D HYPHEN-MINUS.
    private static readonly char[] HyphenCharacters = ['\u2010', '-'];

    // Where a line may break and end with a hyphen, by the code point index of the break.
    private readonly Dictionary<int, HyphenPoint> points;

    // The code point indices where Hyphens.Auto allows a break, in ascending order.
    private readonly List<int> autoBreaks;
    private readonly Dictionary<StreamFontMetrics, Font> fonts;
    private readonly TextOptions options;
    private readonly sbyte[] levels;
    private readonly bool isHorizontal;
    private readonly bool isVerticalMixed;
    private readonly Dictionary<(StreamFontMetrics Font, TextRun Run, TextDirection Direction, ScriptClass? Script), ShapedHyphen?> shaped = [];

    private SoftHyphens(
        Dictionary<int, HyphenPoint> points,
        List<int> autoBreaks,
        Dictionary<StreamFontMetrics, Font> fonts,
        TextOptions options,
        sbyte[] levels)
    {
        this.points = points;
        this.autoBreaks = autoBreaks;
        this.fonts = fonts;
        this.options = options;
        this.levels = levels;
        this.isHorizontal = options.LayoutMode.IsHorizontal();
        this.isVerticalMixed = options.LayoutMode.IsVerticalMixed();
    }

    /// <summary>
    /// Gets the places where a line can break and end with a hyphen: the soft hyphens of the text, and with
    /// <see cref="Hyphens.Auto"/> the places that the hyphenation patterns of the language of each word allow. It gets
    /// <see langword="null"/> when the options draw no hyphen or the text has no such place.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The options of the text.</param>
    /// <param name="textRuns">The text runs of the text, as <see cref="TextLayout.BuildTextRuns"/> gives them.</param>
    /// <param name="fonts">The fonts that the glyphs of the text can come from.</param>
    /// <param name="levels">The bidi level of each code point of the text, before rule L1.</param>
    /// <param name="positionings">The positioned glyphs of the text.</param>
    /// <returns>The places, or <see langword="null"/>.</returns>
    public static SoftHyphens? Create(
        ReadOnlySpan<char> text,
        TextOptions options,
        IReadOnlyList<TextRun> textRuns,
        IEnumerable<Font> fonts,
        sbyte[] levels,
        GlyphPositioningCollection positionings)
    {
        // Text that does not wrap has no line to end with a hyphen.
        bool isAuto = options.Hyphens == Hyphens.Auto && options.HyphenationPatterns.Count > 0 && options.WrappingLength > 0;
        if (options.Hyphens is not (Hyphens.Manual or Hyphens.Auto) || (!isAuto && text.IndexOf((char)SoftHyphen) < 0))
        {
            return null;
        }

        // The UTF-16 index and the grapheme index of each code point, by its code point index.
        List<int> stringIndices = [];
        List<int> graphemeIndices = [];
        Dictionary<int, HyphenPoint> points = [];
        int stringIndex = 0;
        int graphemeIndex = 0;
        SpanGraphemeEnumerator graphemes = new(text);
        while (graphemes.MoveNext())
        {
            SpanCodePointEnumerator codePoints = new(graphemes.Current);
            while (codePoints.MoveNext())
            {
                // A hyphen after a soft hyphen takes its place and its text index. The key is the code point index where
                // the line breaks, after the soft hyphen.
                if (codePoints.Current.Value == SoftHyphen)
                {
                    points[stringIndices.Count + 1] = new(stringIndices.Count, stringIndex, graphemeIndex);
                }

                stringIndices.Add(stringIndex);
                graphemeIndices.Add(graphemeIndex);
                stringIndex += codePoints.Current.Utf16SequenceLength;
            }

            graphemeIndex++;
        }

        List<int> autoBreaks = isAuto ? FindAutoBreaks(text, options, textRuns, stringIndices, graphemeIndices) : [];
        if (autoBreaks.Count > 0)
        {
            // A line breaks before a glyph, so a place where no glyph starts, inside a ligature, is no place to break. Nor
            // is a place inside a cluster of the shaper, where the glyph joins the one before it.
            HashSet<(int Offset, int Cluster)> clusterStarts = positionings.GetOffsetsAndClusters();
            autoBreaks.RemoveAll(position => !clusterStarts.Contains((position, stringIndices[position])));
        }

        foreach (int position in autoBreaks)
        {
            // The hyphen follows the last character of the word and has its text index.
            points[position] = new(position - 1, stringIndices[position - 1], graphemeIndices[position - 1]);
        }

        if (points.Count == 0)
        {
            return null;
        }

        Dictionary<StreamFontMetrics, Font> byMetrics = [];
        foreach (Font font in fonts)
        {
            byMetrics.TryAdd(font.FontMetrics.StreamMetrics, font);
        }

        return new(points, autoBreaks, byMetrics, options, levels);
    }

    /// <summary>
    /// Adds the places where <see cref="Hyphens.Auto"/> breaks words to the line breaks of the text, which are in
    /// ascending order. A place that is already a line break stays as it is.
    /// </summary>
    /// <param name="lineBreaks">The line breaks of the text.</param>
    public void AddAutoBreaks(List<LineBreak> lineBreaks)
    {
        if (this.autoBreaks.Count == 0)
        {
            return;
        }

        List<LineBreak> merged = new(lineBreaks.Count + this.autoBreaks.Count);
        int next = 0;
        foreach (LineBreak lineBreak in lineBreaks)
        {
            while (next < this.autoBreaks.Count && this.autoBreaks[next] <= lineBreak.PositionWrap)
            {
                if (this.autoBreaks[next] < lineBreak.PositionWrap)
                {
                    merged.Add(new(this.autoBreaks[next], this.autoBreaks[next]));
                }

                next++;
            }

            merged.Add(lineBreak);
        }

        lineBreaks.Clear();
        lineBreaks.AddRange(merged);
    }

    // The code point indices where a hyphen may follow the character before, by the patterns of the language of each
    // word, at grapheme boundaries. A word with a soft hyphen or a digit has none.
    private static List<int> FindAutoBreaks(ReadOnlySpan<char> text, TextOptions options, IReadOnlyList<TextRun> textRuns, List<int> stringIndices, List<int> graphemeIndices)
    {
        List<int> breaks = [];
        WordBreakEnumerator words = new(text);
        while (words.MoveNext())
        {
            WordSegment word = words.Current;
            if (word.Kind != WordBreakKind.Letter)
            {
                continue;
            }

            ReadOnlySpan<char> segment = text.Slice(word.Start, word.Length);
            if (segment.IndexOf((char)SoftHyphen) >= 0 || ContainsDigit(segment))
            {
                continue;
            }

            // A part of the word is its letters and their marks: the apostrophe of "can't" ends one.
            int partStart = -1;
            int i = 0;
            while (i <= segment.Length)
            {
                int count = 1;
                bool isLetter = false;
                if (i < segment.Length)
                {
                    CodePoint codePoint = CodePoint.DecodeFromUtf16At(segment, i, out count);
                    isLetter = CodePoint.IsLetter(codePoint) || CodePoint.IsMark(codePoint);
                }

                if (isLetter && partStart < 0)
                {
                    partStart = i;
                }
                else if (!isLetter && partStart >= 0)
                {
                    AddPart(text, options, textRuns, stringIndices, graphemeIndices, word.Start + partStart, i - partStart, breaks);
                    partStart = -1;
                }

                i += count;
            }
        }

        return breaks;

        static bool ContainsDigit(ReadOnlySpan<char> segment)
        {
            SpanCodePointEnumerator codePoints = new(segment);
            while (codePoints.MoveNext())
            {
                if (CodePoint.IsDigit(codePoints.Current))
                {
                    return true;
                }
            }

            return false;
        }

        static void AddPart(ReadOnlySpan<char> text, TextOptions options, IReadOnlyList<TextRun> textRuns, List<int> stringIndices, List<int> graphemeIndices, int start, int length, List<int> breaks)
        {
            // The language of the text run of the word, as shaping takes it: the run that sets none has that of the options.
            int grapheme = graphemeIndices[stringIndices.BinarySearch(start)];
            Tag? language = options.Language;
            foreach (TextRun run in textRuns)
            {
                if (run.Start <= grapheme && grapheme < run.End)
                {
                    language = run.Language ?? options.Language;
                    break;
                }
            }

            if (language is not Tag tag || !options.HyphenationPatterns.TryGetValue(tag, out HyphenationPatterns? patterns) || patterns is null)
            {
                return;
            }

            foreach (int point in patterns.Hyphenate(text.Slice(start, length)))
            {
                // A hyphen goes between graphemes.
                int position = stringIndices.BinarySearch(start + point);
                if (position > 0 && graphemeIndices[position] != graphemeIndices[position - 1])
                {
                    breaks.Add(position);
                }
            }
        }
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
    /// Ends each line that wraps after a soft hyphen, or at a place that <see cref="Hyphens.Auto"/> adds, with a hyphen,
    /// at the break that the line breaker fitted it at. A line that a mandatory break or the end of the text ends takes
    /// none.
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

    // The hyphen that a break at the position adds to the line, if the position is after a soft hyphen of the line or at a
    // place that Auto adds, and the font of its word has a hyphen. The hyphen has the text index of the soft hyphen, or
    // of the last letter of the word where there is none.
    private bool TryGetHyphen(TextLine line, int position, [NotNullWhen(true)] out TextLine.GlyphLayoutData[]? hyphen)
    {
        hyphen = null;
        if (!this.points.TryGetValue(position, out HyphenPoint point))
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
                [point.StringIndex],
                data.PointSize,
                advance,
                lineHeight,
                ascender,
                descender,
                point.GraphemeIndex,
                point.Offset,
                isRotated,
                false,
                point.StringIndex,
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
    /// A place where a line can break and end with a hyphen.
    /// </summary>
    /// <param name="Offset">The code point index of the hyphen: that of the soft hyphen it replaces, or of the last character of the word.</param>
    /// <param name="StringIndex">The UTF-16 index of the hyphen.</param>
    /// <param name="GraphemeIndex">The grapheme index of the hyphen.</param>
    private readonly record struct HyphenPoint(int Offset, int StringIndex, int GraphemeIndex);

    /// <summary>
    /// The glyphs of a hyphen, in font units, and whether they stand upright in vertical mixed text.
    /// </summary>
    /// <param name="Metrics">The glyphs, in logical order.</param>
    /// <param name="IsInUprightRun">Whether the glyphs stand upright in vertical mixed text.</param>
    private sealed record ShapedHyphen(GlyphMetrics[] Metrics, bool IsInUprightRun);
}
