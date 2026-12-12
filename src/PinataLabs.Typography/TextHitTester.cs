// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Finds the grapheme edge nearest to a point in laid-out text (ADR 0003, decision 6). It works on the lines and on the
/// grapheme edges that <see cref="LaidOutText.GetCaretPosition(int, bool)"/> uses, so a hit and a caret agree.
/// </summary>
internal static class TextHitTester
{
    /// <summary>
    /// Finds the nearest edge of a grapheme to a point.
    /// </summary>
    /// <param name="point">The point, in pixels in the space of <see cref="GlyphBounds.Bounds"/>.</param>
    /// <param name="lines">The lines of the text. The text is not empty.</param>
    /// <param name="edges">The edges of each grapheme.</param>
    /// <param name="graphemeStarts">The UTF-16 index of the start of each grapheme, and the length of the text after the last one.</param>
    /// <param name="text">The text.</param>
    /// <param name="isHorizontal">Whether the lines are rows, which the layout mode says.</param>
    /// <param name="lineAfterBreak">The caret on the empty line after a hard line break at the end of the text, or <see langword="null"/> when the text does not end in one.</param>
    /// <returns>The hit.</returns>
    public static TextHit HitTest(
        Vector2 point,
        ReadOnlySpan<LineMetrics> lines,
        GraphemeEdges edges,
        int[] graphemeStarts,
        string text,
        bool isHorizontal,
        CaretPosition? lineAfterBreak)
    {
        float across = isHorizontal ? point.Y : point.X;
        float along = isHorizontal ? point.X : point.Y;

        // A coordinate that is not a number is nowhere on its axis, so it picks the start: the first line across, and the
        // grapheme where the line begins to read along.
        bool acrossIsKnown = !float.IsNaN(across);
        bool alongIsKnown = !float.IsNaN(along);

        // Step 1: the line whose box holds the point on the cross axis, or else the nearest one. A box is half open, so a
        // point on the edge between two lines is in the second. Lines are not always in the order of their position, as
        // the lines of a bottom-to-top layout are not, so each is measured by its own box. The empty line after a hard
        // line break at the end of the text is the last of them. It holds no grapheme, so a point in it, or nearest to it,
        // is at the caret that GetCaretPosition gives for the end of the text.
        int count = lines.Length + (lineAfterBreak.HasValue ? 1 : 0);
        int lineIndex = 0;
        bool inLine = false;
        if (acrossIsKnown)
        {
            // A point is moved to just outside the lines, so that its distance to each of them is exact, whatever its
            // size. Infinity is as far as any other point past the first or the last line, and is no farther from one of
            // them than from the rest. Where a float steps by more than 1 the moved point can be on a line, so whether the
            // point is in a line is decided before the move.
            float lowest = float.PositiveInfinity;
            float highest = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                (float low, float high) = GetBox(i, lines, lineAfterBreak, isHorizontal);
                lowest = Math.Min(lowest, low);
                highest = Math.Max(highest, high);
            }

            float moved = Math.Clamp(across, lowest - 1, highest + 1);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                (float low, float high) = GetBox(i, lines, lineAfterBreak, isHorizontal);
                if (across >= low && across < high)
                {
                    lineIndex = i;
                    inLine = true;
                    break;
                }

                float distance = moved < low ? low - moved : moved - high;
                if (distance < nearest)
                {
                    nearest = distance;
                    lineIndex = i;
                }
            }
        }

        if (lineIndex == lines.Length)
        {
            return new TextHit(graphemeStarts[^1], false, false, lines.Length);
        }

        // Step 2 and 3: the grapheme of the line whose box holds the point along it, or else the first or last of the line
        // in visual order, and the edge of it that the point is nearer to. A grapheme with no width, such as a line break,
        // has no box to hit.
        LineMetrics line = lines[lineIndex];
        int firstGrapheme = line.GraphemeIndex;
        int lastGrapheme = line.GraphemeIndex + line.GraphemeCount - 1;
        if (line.GraphemeCount == 0)
        {
            return new TextHit(line.StringIndex, false, false, lineIndex);
        }

        int containing = -1;
        int nearestGrapheme = -1;
        float nearestDistance = float.PositiveInfinity;
        int first = -1;
        int last = -1;
        int readingStart = -1;
        float minimum = float.PositiveInfinity;
        float maximum = float.NegativeInfinity;
        for (int g = firstGrapheme; g <= lastGrapheme; g++)
        {
            GraphemeEdges.Edge edge = edges[g];
            float low = Math.Min(edge.Leading, edge.Trailing);
            float high = Math.Max(edge.Leading, edge.Trailing);
            if (!(high > low))
            {
                continue;
            }

            if (readingStart < 0)
            {
                readingStart = g;
            }

            if (low < minimum)
            {
                minimum = low;
                first = g;
            }

            if (high > maximum)
            {
                maximum = high;
                last = g;
            }

            if (containing < 0 && along >= low && along < high)
            {
                containing = g;
            }

            float distance = along < low ? low - along : along > high ? along - high : 0;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestGrapheme = g;
            }
        }

        if (first >= 0 && !alongIsKnown)
        {
            return new TextHit(graphemeStarts[readingStart], false, false, lineIndex);
        }

        // A hard line break at the end of the line has no box, and both its edges are at the end of the line. A point past
        // the end that the paragraph reads to hits the break, before its edge, so a caret goes before the break and not on
        // the next line. The edge of the break is not that end of the line when the line has runs of both directions, and the
        // break is hit past the end that the line reads to all the same. A point past the other end hits the grapheme there.
        bool lastIsBreak = CodePoint.IsNewLine(new CodePoint(text[graphemeStarts[lastGrapheme]]));
        if (lastIsBreak && (first < 0 || (edges.IsLineRightToLeft(lineIndex) ? along < minimum : along >= maximum)))
        {
            return new TextHit(graphemeStarts[lastGrapheme], false, false, lineIndex);
        }

        if (first < 0)
        {
            // No grapheme of the line has a width.
            return new TextHit(graphemeStarts[firstGrapheme], false, false, lineIndex);
        }

        // The boxes of a line do not always meet, as the boxes of two runs of different directions do not, and the hyphen that
        // a break adds is no grapheme's. A point between them is inside the line, and hits the nearest box. A box that is past
        // the extent of the line, as the white space that a soft break keeps is, is inside the line too.
        float lineStart = isHorizontal ? line.Start.X : line.Start.Y;
        bool isInside = inLine && (containing >= 0 || (along >= lineStart && along < lineStart + line.Extent));
        int hit = containing >= 0 ? containing : nearestGrapheme;
        float clamped = along;
        if (!alongIsKnown)
        {
            hit = readingStart;
            clamped = edges[hit].Leading;
        }
        else if (along < minimum)
        {
            hit = first;
            clamped = minimum;
        }
        else if (along >= maximum)
        {
            hit = last;
            clamped = maximum;
        }

        GraphemeEdges.Edge hitEdge = edges[hit];
        float middle = (hitEdge.Leading + hitEdge.Trailing) / 2;
        bool isTrailing = hitEdge.Leading < hitEdge.Trailing ? clamped > middle : clamped < middle;
        return new TextHit(graphemeStarts[hit], isTrailing, isInside, lineIndex);
    }

    // The part of the cross axis that a line takes, which is its box. The line after the last one is the empty line after a
    // hard line break, whose box the caret on it spans.
    private static (float Low, float High) GetBox(int lineIndex, ReadOnlySpan<LineMetrics> lines, CaretPosition? lineAfterBreak, bool isHorizontal)
    {
        if (lineIndex < lines.Length)
        {
            float low = isHorizontal ? lines[lineIndex].Start.Y : lines[lineIndex].Start.X;
            return (low, low + lines[lineIndex].LineHeight);
        }

        CaretPosition caret = lineAfterBreak!.Value;
        return isHorizontal
            ? (Math.Min(caret.Start.Y, caret.End.Y), Math.Max(caret.Start.Y, caret.End.Y))
            : (Math.Min(caret.Start.X, caret.End.X), Math.Max(caret.Start.X, caret.End.X));
    }
}
