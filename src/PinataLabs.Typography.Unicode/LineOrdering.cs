// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Puts the runs of one line in visual order from their bidi levels, with rules L1 and L2 of UAX #9. It works in code
/// points, and each caller maps its own units to code points and back.
/// <see href="https://unicode.org/reports/tr9/#Reordering_Resolved_Levels"/>
/// </summary>
internal static class LineOrdering
{
    /// <summary>
    /// Gets the runs of a line in visual order, leftmost first. They cover the line, and two neighbours differ in level.
    /// A character that rule X9 removes has the level that <see cref="BidiAlgorithm.ResetWhitespaceLevels"/> gives it.
    /// </summary>
    /// <param name="types">The bidi type of each code point of the text.</param>
    /// <param name="levels">The level of each code point of the text, before rule L1. This does not change them.</param>
    /// <param name="start">The index of the first code point of the line.</param>
    /// <param name="length">The number of code points in the line.</param>
    /// <param name="paragraphLevel">The embedding level of the paragraph that holds the line.</param>
    /// <returns>The runs.</returns>
    public static List<Run> GetVisualRuns(ReadOnlyArraySlice<BidiCharacterType> types, ReadOnlySpan<sbyte> levels, int start, int length, sbyte paragraphLevel)
    {
        sbyte[] lineLevels = levels.Slice(start, length).ToArray();
        BidiAlgorithm.ResetWhitespaceLevels(types.Slice(start, length), lineLevels, paragraphLevel);

        List<Run> runs = [];
        int runStart = 0;
        for (int i = 1; i <= length; i++)
        {
            if (i == length || lineLevels[i] != lineLevels[runStart])
            {
                runs.Add(new(start + runStart, i - runStart, lineLevels[runStart]));
                runStart = i;
            }
        }

        OrderVisually(runs);
        return runs;
    }

    // Rule L2: from the highest level to the lowest odd level, reverse each sequence of runs at that level or higher.
    private static void OrderVisually(List<Run> runs)
    {
        int highest = 0;
        int lowestOdd = int.MaxValue;
        foreach (Run run in runs)
        {
            highest = Math.Max(highest, run.Level);
            if (run.IsRightToLeft)
            {
                lowestOdd = Math.Min(lowestOdd, run.Level);
            }
        }

        for (int level = highest; level >= lowestOdd; level--)
        {
            for (int i = 0; i < runs.Count; i++)
            {
                if (runs[i].Level < level)
                {
                    continue;
                }

                int end = i;
                while (end + 1 < runs.Count && runs[end + 1].Level >= level)
                {
                    end++;
                }

                runs.Reverse(i, end - i + 1);
                i = end;
            }
        }
    }

    /// <summary>
    /// A run of code points of one level.
    /// </summary>
    /// <param name="Start">The index of the first code point of the run, in logical order.</param>
    /// <param name="Length">The number of code points in the run.</param>
    /// <param name="Level">The level of the run.</param>
    internal readonly record struct Run(int Start, int Length, sbyte Level)
    {
        /// <summary>
        /// Gets the index after the last code point of the run.
        /// </summary>
        public int End => this.Start + this.Length;

        /// <summary>
        /// Gets a value indicating whether the run is drawn in the reverse of its logical order.
        /// </summary>
        public bool IsRightToLeft => (this.Level & 1) != 0;
    }
}
