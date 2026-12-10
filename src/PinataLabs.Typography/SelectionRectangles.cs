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
        List<Box> boxes = [];
        int g = first;
        while (g < end)
        {
            // The boxes of the whole line, selected or not, so that a run of selected boxes is cut by the unselected box
            // that sits between two of them on the screen.
            int lineIndex = edges[g].LineIndex;
            LineMetrics line = lines[lineIndex];
            boxes.Clear();
            for (int i = line.GraphemeIndex; i < line.GraphemeIndex + line.GraphemeCount; i++)
            {
                bool isSelected = i >= first && i < end;
                GraphemeEdges.Edge edge = edges[i];
                float low = Math.Min(edge.Leading, edge.Trailing);
                float high = Math.Max(edge.Leading, edge.Trailing);

                // A grapheme with no width, such as a line break, has nothing to highlight and sits at the edge of its
                // neighbour, so leaving it out does not split a selection.
                if (high > low)
                {
                    boxes.Add(new Box(low, high, i, isSelected));
                }

                // The hyphen that a break adds ends the line and is highlighted with the grapheme before it.
                if (edges.TryGetHyphen(i, out float hyphenLow, out float hyphenHigh) && hyphenHigh > hyphenLow)
                {
                    boxes.Add(new Box(hyphenLow, hyphenHigh, i, isSelected));
                }
            }

            AddLineRectangles(rectangles, boxes, line, isHorizontal);
            g = line.GraphemeIndex + line.GraphemeCount;
        }

        return [.. rectangles];
    }

    // Adds a rectangle for each run of selected boxes that sit side by side on the line, in the order of the text.
    private static void AddLineRectangles(List<FontRectangle> rectangles, List<Box> boxes, LineMetrics line, bool isHorizontal)
    {
        // In mixed-direction text the boxes of the text are not in the order of the screen.
        boxes.Sort(static (a, b) => a.Low.CompareTo(b.Low));
        List<Box> runs = [];
        bool inRun = false;
        foreach (Box box in boxes)
        {
            if (!box.IsSelected)
            {
                inRun = false;
            }
            else if (inRun)
            {
                Box previous = runs[^1];
                runs[^1] = new Box(previous.Low, Math.Max(previous.High, box.High), Math.Min(previous.First, box.First), true);
            }
            else
            {
                runs.Add(box);
                inRun = true;
            }
        }

        runs.Sort(static (a, b) => a.First.CompareTo(b.First));
        foreach (Box run in runs)
        {
            rectangles.Add(isHorizontal
                ? new FontRectangle(run.Low, line.Start.Y, run.High - run.Low, line.LineHeight)
                : new FontRectangle(line.Start.X, run.Low, line.LineHeight, run.High - run.Low));
        }
    }

    // The part of a line that a grapheme takes along the line, whether it is selected, and the index of its grapheme.
    private readonly record struct Box(float Low, float High, int First, bool IsSelected);
}
