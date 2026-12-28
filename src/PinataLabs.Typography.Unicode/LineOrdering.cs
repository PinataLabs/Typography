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
    /// Gives each U+200C ZERO WIDTH NON-JOINER and U+200D ZERO WIDTH JOINER of a line the level of the character it goes
    /// with. That is the character before it, unless there is none, rule X9 removes it, or the character after the joiner
    /// joins to the one before it (the Arabic joining type R, D or C). Then it is the character after it. Rule X9 removes
    /// a joiner, so UAX #9 leaves its place to the implementation.
    /// </summary>
    /// <param name="types">The bidi type of each code point of the line.</param>
    /// <param name="lineLevels">The level of each code point of the line, after rule L1. This changes those of the joiners.</param>
    /// <param name="codePoints">The code points of the line.</param>
    public static void MoveJoiners(ReadOnlyArraySlice<BidiCharacterType> types, Span<sbyte> lineLevels, ReadOnlySpan<CodePoint> codePoints)
    {
        for (int start = 0; start < codePoints.Length; start++)
        {
            if (!IsJoiner(codePoints[start]))
            {
                continue;
            }

            int end = start + 1;
            while (end < codePoints.Length && IsJoiner(codePoints[end]))
            {
                end++;
            }

            bool followsCharacter = start > 0 && !BidiAlgorithm.IsRemovedByX9(types[start - 1]);
            bool joinsNext = end < codePoints.Length && !BidiAlgorithm.IsRemovedByX9(types[end]) && JoinsToPrevious(codePoints[end]);
            if (followsCharacter && !joinsNext)
            {
                lineLevels[start..end].Fill(lineLevels[start - 1]);
            }
            else if (end < codePoints.Length)
            {
                lineLevels[start..end].Fill(lineLevels[end]);
            }

            start = end;
        }
    }

    /// <summary>
    /// Gets a value indicating whether a code point is U+200C ZERO WIDTH NON-JOINER or U+200D ZERO WIDTH JOINER.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns><see langword="true"/> if the code point is a joiner.</returns>
    public static bool IsJoiner(CodePoint codePoint)
        => CodePoint.IsZeroWidthNonJoiner(codePoint) || CodePoint.IsZeroWidthJoiner(codePoint);

    /// <summary>
    /// Gets the runs of the items of a line in visual order, leftmost first. They cover the line, and two neighbours
    /// differ in level. The items are code points, or the glyphs of a caller that gives glyphs levels of their own.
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

    private static bool JoinsToPrevious(CodePoint codePoint)
        => CodePoint.GetArabicJoiningClass(codePoint).JoiningType
            is ArabicJoiningType.RightJoining or ArabicJoiningType.DualJoining or ArabicJoiningType.JoinCausing;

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
