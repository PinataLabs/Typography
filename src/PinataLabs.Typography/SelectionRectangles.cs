// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography;

/// <summary>
/// Works out the rectangles that highlight a range of laid-out text, from the edges of its graphemes.
/// </summary>
internal static class SelectionRectangles
{
    // Two edges that are closer than this, in pixels, are one edge. The edges of neighbouring glyphs are the same position
    // reached by two sums of floats.
    private const float Tolerance = 0.001F;

    /// <summary>
    /// Finds the rectangles of a range of the text. Each end of the range moves to the boundary of its grapheme that takes
    /// in the characters of the range, so a grapheme that the range touches is selected whole. The graphemes of a line that
    /// sit side by side on the screen share a rectangle, and a line gives one rectangle for each piece of selected text
    /// that has unselected text on either side of it.
    /// </summary>
    /// <param name="edges">The edges of each grapheme.</param>
    /// <param name="lines">The lines of the layout.</param>
    /// <param name="graphemeStarts">The UTF-16 index of the start of each grapheme, and the length of the text after the last one.</param>
    /// <param name="stringIndex">The UTF-16 index of the first character of the range.</param>
    /// <param name="length">The number of UTF-16 code units of the range. It is more than 0, and the range is inside the text.</param>
    /// <param name="isHorizontal">Whether the lines are horizontal, so that a rectangle spans a line from top to bottom.</param>
    /// <returns>The rectangles, in the order of the text.</returns>
    public static FontRectangle[] Create(
        GraphemeEdges edges,
        LineMetrics[] lines,
        int[] graphemeStarts,
        int stringIndex,
        int length,
        bool isHorizontal)
    {
        int graphemeCount = graphemeStarts.Length - 1;

        // The grapheme that holds the first character, and the grapheme after the one that holds the last.
        int found = Array.BinarySearch(graphemeStarts, 0, graphemeCount, stringIndex);
        int first = found >= 0 ? found : ~found - 1;
        found = Array.BinarySearch(graphemeStarts, 0, graphemeStarts.Length, stringIndex + length);
        int end = found >= 0 ? found : ~found;

        List<FontRectangle> rectangles = [];
        List<Span> spans = [];
        int g = first;
        while (g < end)
        {
            int lineIndex = edges[g].LineIndex;
            spans.Clear();
            for (; g < end && edges[g].LineIndex == lineIndex; g++)
            {
                GraphemeEdges.Edge edge = edges[g];
                float low = Math.Min(edge.Leading, edge.Trailing);
                float high = Math.Max(edge.Leading, edge.Trailing);

                // A grapheme with no width, such as a line break, has nothing to highlight. It sits at the edge of its
                // neighbour, so leaving it out does not split a selection.
                if (high - low > Tolerance)
                {
                    spans.Add(new Span(low, high, g));
                }
            }

            AddLineRectangles(rectangles, spans, lines[lineIndex], isHorizontal);
        }

        return [.. rectangles];
    }

    // Merges the spans of one line that touch and adds a rectangle for each that remains, in the order of the text.
    private static void AddLineRectangles(List<FontRectangle> rectangles, List<Span> spans, LineMetrics line, bool isHorizontal)
    {
        // Walk the spans from the start of the line to its end, and join a span to the one before it when they touch. In
        // mixed-direction text the spans of the text are not in this order.
        spans.Sort(static (a, b) => a.Low.CompareTo(b.Low));
        List<Span> merged = [];
        foreach (Span span in spans)
        {
            if (merged.Count > 0 && span.Low <= merged[^1].High + Tolerance)
            {
                Span previous = merged[^1];
                merged[^1] = new Span(previous.Low, Math.Max(previous.High, span.High), Math.Min(previous.First, span.First));
            }
            else
            {
                merged.Add(span);
            }
        }

        merged.Sort(static (a, b) => a.First.CompareTo(b.First));
        foreach (Span span in merged)
        {
            rectangles.Add(isHorizontal
                ? new FontRectangle(span.Low, line.Start.Y, span.High - span.Low, line.LineHeight)
                : new FontRectangle(line.Start.X, span.Low, line.LineHeight, span.High - span.Low));
        }
    }

    // A piece of a line that is selected, along the line, and the first grapheme of the text that it holds.
    private readonly record struct Span(float Low, float High, int First);
}
