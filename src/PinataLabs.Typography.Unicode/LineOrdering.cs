// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Puts the runs of one line in visual order from their bidi levels, with rules L1 and L2 of UAX #9. Rule L1 works
/// in code points, and each caller maps its own units to code points and back.
/// <see href="https://unicode.org/reports/tr9/#Reordering_Resolved_Levels"/>
/// </summary>
internal static class LineOrdering
{
    /// <summary>
    /// Gets the runs of a line in visual order, leftmost first. They cover the line, and two neighbours differ in level.
    /// </summary>
    /// <param name="types">The bidi type of each code point of the text.</param>
    /// <param name="levels">The level of each code point of the text, before rule L1. This does not change them.</param>
    /// <param name="start">The index of the first code point of the line.</param>
    /// <param name="length">The number of code points in the line.</param>
    /// <param name="paragraphLevel">The embedding level of the paragraph that holds the line.</param>
    /// <returns>The runs, whose indexes are those of the text.</returns>
    public static List<Run> GetVisualRuns(ReadOnlyArraySlice<BidiCharacterType> types, ReadOnlySpan<sbyte> levels, int start, int length, sbyte paragraphLevel)
        => GetVisualRuns(GetLineLevels(types, levels, start, length, paragraphLevel), start);

    /// <summary>
    /// Gets the levels of the code points of a line, with rule L1 applied. A character that rule X9 removes has the level
    /// that <see cref="BidiAlgorithm.ResetWhitespaceLevels"/> gives it.
    /// </summary>
    /// <param name="types">The bidi type of each code point of the text.</param>
    /// <param name="levels">The level of each code point of the text, before rule L1. This does not change them.</param>
    /// <param name="start">The index of the first code point of the line.</param>
    /// <param name="length">The number of code points in the line.</param>
    /// <param name="paragraphLevel">The embedding level of the paragraph that holds the line.</param>
    /// <returns>The levels, which are a copy.</returns>
    public static sbyte[] GetLineLevels(ReadOnlyArraySlice<BidiCharacterType> types, ReadOnlySpan<sbyte> levels, int start, int length, sbyte paragraphLevel)
    {
        sbyte[] lineLevels = levels.Slice(start, length).ToArray();
        BidiAlgorithm.ResetWhitespaceLevels(types.Slice(start, length), lineLevels, paragraphLevel);
        return lineLevels;
    }

    /// <summary>
    /// Gets the runs of the items of a line in visual order, leftmost first. The items are code points, or the glyphs of a
    /// caller that gives glyphs levels of their own.
    /// </summary>
    /// <param name="lineLevels">The level of each item, after rule L1.</param>
    /// <param name="start">The index of the first item.</param>
    /// <returns>The runs.</returns>
    public static List<Run> GetVisualRuns(ReadOnlySpan<sbyte> lineLevels, int start = 0)
    {
        List<Run> runs = [];
        int runStart = 0;
        for (int i = 1; i <= lineLevels.Length; i++)
        {
            if (i == lineLevels.Length || lineLevels[i] != lineLevels[runStart])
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
    /// A run of code points, or of other items of a line, of one level.
    /// </summary>
    /// <param name="Start">The index of the first item of the run, in logical order.</param>
    /// <param name="Length">The number of items in the run.</param>
    /// <param name="Level">The level of the run.</param>
    internal readonly record struct Run(int Start, int Length, sbyte Level)
    {
        /// <summary>
        /// Gets the index after the last item of the run.
        /// </summary>
        public int End => this.Start + this.Length;

        /// <summary>
        /// Gets a value indicating whether the run is drawn in the reverse of its logical order.
        /// </summary>
        public bool IsRightToLeft => (this.Level & 1) != 0;
    }
}
