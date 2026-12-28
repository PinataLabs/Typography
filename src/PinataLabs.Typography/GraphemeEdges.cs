// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// The edges of each grapheme of laid-out text along its line, which place a caret before and after it. A position is in
/// pixels at the DPI of the layout, at its origin, along x in a horizontal line and along y in a vertical one.
/// </summary>
internal sealed class GraphemeEdges
{
    private readonly Edge[] edges;
    private readonly Dictionary<int, (float Low, float High)> hyphens;
    private readonly bool[] rightToLeftLines;

    private GraphemeEdges(Edge[] edges, Dictionary<int, (float Low, float High)> hyphens, bool[] rightToLeftLines)
    {
        this.edges = edges;
        this.hyphens = hyphens;
        this.rightToLeftLines = rightToLeftLines;
    }

    /// <summary>
    /// Gets the edges of a grapheme, in the order of its position in the text.
    /// </summary>
    /// <param name="graphemeIndex">The index of the grapheme in the text.</param>
    /// <returns>The edges.</returns>
    public Edge this[int graphemeIndex] => this.edges[graphemeIndex];

    /// <summary>
    /// Gets the extent along the line of the hyphen that a break adds after a grapheme, which is no part of the grapheme.
    /// </summary>
    /// <param name="graphemeIndex">The index of the grapheme that the hyphen follows.</param>
    /// <param name="low">The low end of the hyphen along the line.</param>
    /// <param name="high">The high end of the hyphen along the line.</param>
    /// <returns>Whether a break adds a hyphen after the grapheme.</returns>
    public bool TryGetHyphen(int graphemeIndex, out float low, out float high)
    {
        bool found = this.hyphens.TryGetValue(graphemeIndex, out (float Low, float High) extent);
        (low, high) = extent;
        return found;
    }

    /// <summary>
    /// Gets whether the paragraph of a line reads from its high end to its low end, which is the end that the line reads
    /// to, wherever its runs of the other direction are.
    /// </summary>
    /// <param name="lineIndex">The index of the line.</param>
    /// <returns>Whether the line is right to left.</returns>
    public bool IsLineRightToLeft(int lineIndex) => this.rightToLeftLines[lineIndex];

    /// <summary>
    /// Finds the edges of each grapheme of the text.
    /// </summary>
    /// <param name="glyphs">The glyphs of the text, at the zero origin.</param>
    /// <param name="textBox">The lines of the text, or <see langword="null"/> when the text is empty.</param>
    /// <param name="lines">The lines of the layout.</param>
    /// <param name="graphemeCount">The number of graphemes of the text.</param>
    /// <param name="options">The options that laid the text out.</param>
    /// <returns>The edges.</returns>
    public static GraphemeEdges Create(
        IReadOnlyList<GlyphLayout> glyphs,
        TextLayout.TextBox? textBox,
        LineMetrics[] lines,
        int graphemeCount,
        TextOptions options)
    {
        bool isVertical = !options.LayoutMode.IsHorizontal();
        float dpi = options.Dpi;
        float origin = isVertical ? options.Origin.Y : options.Origin.X;

        // The hyphen that a break adds has the grapheme index of the last letter before it, and is no part of that letter.
        // The hyphen of a soft hyphen in the text has the index of the soft hyphen, which has no other glyph, and is part of it.
        // A joiner that goes with the letter after it is drawn in the run of that letter, away from its own grapheme.
        bool[] hasText = new bool[graphemeCount];
        int?[] baseLevels = new int?[graphemeCount];
        for (int i = 0; i < glyphs.Count; i++)
        {
            int g = glyphs[i].GraphemeIndex;
            if (!IsHyphenGlyph(glyphs[i]))
            {
                hasText[g] = true;
                if (!LineOrdering.IsJoiner(glyphs[i].CodePoint))
                {
                    baseLevels[g] ??= glyphs[i].BidiLevel;
                }
            }
        }

        // The extent along the line of the glyphs that a grapheme starts, which is where the grapheme is, and the level
        // that orders them.
        float[] low = new float[graphemeCount];
        float[] high = new float[graphemeCount];
        int[] levels = new int[graphemeCount];
        int[] firstGlyph = new int[graphemeCount];
        int[] lastGlyph = new int[graphemeCount];
        Array.Fill(firstGlyph, -1);
        Dictionary<int, (float Low, float High)> hyphens = [];
        for (int i = 0; i < glyphs.Count; i++)
        {
            GlyphLayout glyph = glyphs[i];
            int g = glyph.GraphemeIndex;
            (float start, float end) = GetExtent(glyph, isVertical, dpi, origin);
            if (hasText[g] && IsHyphenGlyph(glyph))
            {
                hyphens[g] = hyphens.TryGetValue(g, out (float Low, float High) known)
                    ? (Math.Min(known.Low, start), Math.Max(known.High, end))
                    : (start, end);
                continue;
            }

            if (LineOrdering.IsJoiner(glyph.CodePoint) && baseLevels[g] is int baseLevel && baseLevel != glyph.BidiLevel)
            {
                continue;
            }

            if (firstGlyph[g] < 0)
            {
                firstGlyph[g] = i;
                low[g] = start;
                high[g] = end;
                levels[g] = glyph.BidiLevel;
            }
            else
            {
                low[g] = Math.Min(low[g], start);
                high[g] = Math.Max(high[g], end);
            }

            lastGlyph[g] = i;
        }

        // The advance in pixels of the whitespace that a soft break took from the end of a line, which the layout drops
        // from the glyphs of the line. It is 0 for a grapheme that no break dropped.
        float[] trimmed = new float[graphemeCount];
        if (textBox is not null)
        {
            foreach (TextLayout.TextLine textLine in textBox.TextLines)
            {
                foreach ((int graphemeIndex, float advance) in textLine.TrimmedWhitespace)
                {
                    trimmed[graphemeIndex] += advance * dpi;
                }
            }
        }

        Edge[] edges = new Edge[graphemeCount];
        bool[] rightToLeftLines = new bool[lines.Length];
        List<int> members = [];
        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            LineMetrics line = lines[lineIndex];
            bool lineIsRightToLeft = textBox is not null
                && lineIndex < textBox.TextLines.Count
                && textBox.TextLines[lineIndex].Direction == TextDirection.RightToLeft;
            rightToLeftLines[lineIndex] = lineIsRightToLeft;

            // A grapheme that no glyph lays out is a line break, whitespace that the line keeps no glyph of, or a character
            // that the shaper drops. It takes no room, so both its edges are where the grapheme before it on the line ends,
            // or at the edge where the line starts reading when none is before it, which is at its far end in a right-to-left
            // line.
            float lineStart = isVertical ? line.Start.Y : line.Start.X;
            float lastEnd = lineIsRightToLeft ? lineStart + line.Extent : lineStart;
            bool lastIsRightToLeft = lineIsRightToLeft;
            int anchor = -1;

            // The whitespace that a break dropped follows the content of the line in the direction that the line reads, as
            // rule L1 puts the whitespace at the end of a line, so it starts at the end of the content.
            float whitespaceEnd = lineIsRightToLeft ? lineStart : lineStart + line.Extent;

            for (int g = line.GraphemeIndex; g < line.GraphemeIndex + line.GraphemeCount; g++)
            {
                if (anchor >= 0 && textBox!.LigatureComponents.Contains(g))
                {
                    // The ligature holds the grapheme, and a mark on it is placed with the ligature.
                    members.Add(g);
                }
                else if (firstGlyph[g] >= 0)
                {
                    Flush();
                    anchor = g;
                    members.Add(g);
                }
                else if (trimmed[g] > 0)
                {
                    Flush();
                    float next = lineIsRightToLeft ? whitespaceEnd - trimmed[g] : whitespaceEnd + trimmed[g];
                    edges[g] = new Edge(whitespaceEnd, next, lineIndex, lineIsRightToLeft);
                    whitespaceEnd = next;
                    lastEnd = next;
                    lastIsRightToLeft = lineIsRightToLeft;
                }
                else
                {
                    bool isRightToLeft = anchor >= 0 ? (levels[anchor] & 1) != 0 : lastIsRightToLeft;
                    float at = anchor >= 0 ? (isRightToLeft ? low[anchor] : high[anchor]) : lastEnd;
                    edges[g] = new Edge(at, at, lineIndex, isRightToLeft);
                }
            }

            Flush();

            void Flush()
            {
                if (members.Count == 0)
                {
                    return;
                }

                bool isRightToLeft = (levels[anchor] & 1) != 0;
                float start = isRightToLeft ? high[anchor] : low[anchor];
                float end = isRightToLeft ? low[anchor] : high[anchor];

                // The boundaries between the graphemes of a ligature, in the order that the text reads. A ligature of one
                // grapheme has none.
                float[] boundaries = members.Count > 1
                    ? GetBoundaries(glyphs, firstGlyph[anchor], lastGlyph[anchor], anchor, members.Count, start, end, isRightToLeft, isVertical, dpi, origin)
                    : [];

                for (int k = 0; k < members.Count; k++)
                {
                    edges[members[k]] = new Edge(
                        k == 0 ? start : boundaries[k - 1],
                        k == members.Count - 1 ? end : boundaries[k],
                        lineIndex,
                        isRightToLeft);
                }

                lastEnd = end;
                lastIsRightToLeft = isRightToLeft;
                members.Clear();
                anchor = -1;
            }
        }

        return new GraphemeEdges(edges, hyphens, rightToLeftLines);
    }

    // The glyph of a hyphen that a break adds. The hyphen of a soft hyphen of the text is the same type of glyph, which the
    // grapheme of the soft hyphen has alone.
    private static bool IsHyphenGlyph(GlyphLayout glyph) => glyph.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen;

    // The part of the line that a glyph advances over.
    private static (float Start, float End) GetExtent(GlyphLayout glyph, bool isVertical, float dpi, float origin)
    {
        float start = (isVertical ? glyph.AdvanceLocation.Y : glyph.AdvanceLocation.X) * dpi;
        float advance = (isVertical ? glyph.AdvanceY : glyph.AdvanceX) * dpi;
        return (start + origin, start + advance + origin);
    }

    // The positions between the n graphemes that a ligature glyph holds, from the first to the last in the order of the
    // text, which is from the start to the end of the ligature in its reading direction.
    private static float[] GetBoundaries(
        IReadOnlyList<GlyphLayout> glyphs,
        int firstGlyph,
        int lastGlyph,
        int graphemeIndex,
        int n,
        float start,
        float end,
        bool isRightToLeft,
        bool isVertical,
        float dpi,
        float origin)
    {
        // The carets are the ligature glyph's. A mark that the ligature holds is a glyph of the grapheme too, and in a run
        // that is drawn in reverse it comes first, but a mark has no carets of its own.
        float[]? positions = null;
        for (int i = firstGlyph; i <= lastGlyph && positions is null; i++)
        {
            GlyphLayout glyph = glyphs[i];
            if (glyph.GraphemeIndex == graphemeIndex)
            {
                positions = GetCaretPositions(glyph, n - 1, isVertical, dpi, origin);
            }
        }

        float low = Math.Min(start, end);
        float high = Math.Max(start, end);
        float[] boundaries = new float[n - 1];
        if (positions is null)
        {
            // The font has no carets for the ligature, so its graphemes share its advance evenly.
            for (int k = 1; k < n; k++)
            {
                boundaries[k - 1] = start + ((end - start) * k / n);
            }

            return boundaries;
        }

        // The font lists the carets by increasing coordinate, and the first grapheme is at the end of the ligature that
        // reading begins at, which is its high end in right-to-left text.
        Array.Sort(positions);
        for (int k = 1; k < n; k++)
        {
            boundaries[k - 1] = Math.Clamp(positions[isRightToLeft ? n - 1 - k : k - 1], low, high);
        }

        return boundaries;
    }

    // The GDEF ligature carets of a glyph, as positions along the line, or null when the font has none for a ligature of
    // this many graphemes.
    private static float[]? GetCaretPositions(GlyphLayout glyph, int count, bool isVertical, float dpi, float origin)
    {
        GlyphMetrics metrics = glyph.Glyph.GlyphMetrics;

        // An upright glyph advances along y, and its carets are y coordinates from the baseline. Sideways glyphs advance
        // along x in the space of the glyph, whichever way the line goes.
        bool isUpright = glyph.LayoutMode == GlyphLayoutMode.Vertical;
        float[] carets = metrics.FontMetrics.GetLigatureCarets(metrics.GlyphId, isUpright, alongTheOutline: true);
        if (carets.Length != count)
        {
            return null;
        }

        float scale = glyph.Glyph.PointSize / (isUpright ? metrics.ScaleFactor.Y : metrics.ScaleFactor.X) * dpi;
        float start = (isVertical ? glyph.AdvanceLocation.Y : glyph.AdvanceLocation.X) * dpi;
        float[] positions = new float[count];
        for (int i = 0; i < count; i++)
        {
            // A vertical origin is at the top of the advance, and the y axis of the glyph grows upward from it.
            float distance = isUpright ? metrics.VerticalOrigin.Y - carets[i] : carets[i];
            positions[i] = start + (distance * scale) + origin;
        }

        return positions;
    }

    /// <summary>
    /// The edges of a grapheme along its line.
    /// </summary>
    /// <param name="Leading">The position of the edge where reading the grapheme begins.</param>
    /// <param name="Trailing">The position of the edge where reading the grapheme ends.</param>
    /// <param name="LineIndex">The index of the line of the grapheme.</param>
    /// <param name="IsRightToLeft">Whether the grapheme reads from the high end of its line to the low end.</param>
    internal readonly record struct Edge(float Leading, float Trailing, int LineIndex, bool IsRightToLeft);
}
