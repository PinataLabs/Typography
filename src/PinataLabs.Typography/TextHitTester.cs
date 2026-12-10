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
        // A point that is not a number is on neither axis, so it goes to the start of the first line.
        float across = GetOrZero(isHorizontal ? point.Y : point.X);
        float along = GetOrZero(isHorizontal ? point.X : point.Y);

        // Step 1: the line whose box holds the point on the cross axis, or else the nearest one. A box is half open, so a
        // point on the edge between two lines is in the second. Lines are not always in the order of their position, as
        // the lines of a bottom-to-top layout are not, so each is measured by its own box.
        int lineIndex = 0;
        bool inLine = false;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < lines.Length; i++)
        {
            float low = isHorizontal ? lines[i].Start.Y : lines[i].Start.X;
            float high = low + lines[i].LineHeight;
            if (across >= low && across < high)
            {
                lineIndex = i;
                inLine = true;
                break;
            }

            float distance = across < low ? low - across : across - high;
            if (distance < nearest)
            {
                nearest = distance;
                lineIndex = i;
            }
        }

        // The empty line after a hard line break is a line like the others for this step. It holds no grapheme, so a point
        // that is nearest to it is at the caret that GetCaretPosition gives for the end of the text.
        if (!inLine && lineAfterBreak is { } virtualCaret)
        {
            float low = isHorizontal ? Math.Min(virtualCaret.Start.Y, virtualCaret.End.Y) : Math.Min(virtualCaret.Start.X, virtualCaret.End.X);
            float high = isHorizontal ? Math.Max(virtualCaret.Start.Y, virtualCaret.End.Y) : Math.Max(virtualCaret.Start.X, virtualCaret.End.X);
            float distance = across < low ? low - across : across >= high ? across - high : 0;
            if (distance < nearest)
            {
                return new TextHit(graphemeStarts[^1], false, false, lines.Length);
            }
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

        // A hard line break at the end of the line has no box, and both its edges are at the end of the line. A point past
        // that end hits the break, before its edge, so a caret goes before the break and not on the next line. Its edge is
        // at one end of the line, which is the end it reads to, except in a line of mixed directions where it can be inside
        // the line, and there the visual ends of the line keep to their graphemes.
        GraphemeEdges.Edge lastEdge = edges[lastGrapheme];
        if (lastEdge.Leading == lastEdge.Trailing && CodePoint.IsNewLine(new CodePoint(text[graphemeStarts[lastGrapheme]])))
        {
            float at = lastEdge.Leading;
            if (first < 0 || (at >= maximum && along > maximum) || (at <= minimum && along < minimum))
            {
                return new TextHit(graphemeStarts[lastGrapheme], false, false, lineIndex);
            }
        }

        if (first < 0)
        {
            // No grapheme of the line has a width.
            return new TextHit(graphemeStarts[firstGrapheme], false, false, lineIndex);
        }

        // The boxes of a line do not always meet, as the boxes of two runs of different directions do not, so a point between
        // them hits the nearest box and is not inside it.
        bool isInside = inLine && containing >= 0;
        int hit = containing >= 0 ? containing : nearestGrapheme;
        float clamped = along;
        if (along < minimum)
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

    private static float GetOrZero(float value) => float.IsNaN(value) ? 0 : value;
}
