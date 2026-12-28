// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// A paragraph of text that the Unicode Bidirectional Algorithm (UAX #9) has resolved: the embedding level of each
/// code unit, and the runs of a line in the order they are drawn.
/// <see href="https://unicode.org/reports/tr9/"/>
/// </summary>
/// <remarks>
/// <para>
/// Rule P1 splits text into paragraphs after each paragraph separator: LF, CR, U+0085, U+2029 and U+001C to U+001E,
/// with CR LF as one separator. The separator is the last code unit of its paragraph. <see cref="Resolve"/> resolves
/// text that is one paragraph, and <see cref="ResolveAll"/> resolves each paragraph of a text. Each paragraph is
/// resolved on its own, with its own level when the direction is <see cref="BidiParagraphDirection.Auto"/>.
/// </para>
/// <para>
/// A paragraph holds a copy of the text, which the paragraphs of one text share, so the text passed to
/// <see cref="Resolve"/> or <see cref="ResolveAll"/> need not outlive the call. All indices are UTF-16 code unit indices
/// into that text: <see cref="Start"/>, the line that <see cref="GetVisualRuns"/> takes, and the runs it gives. The two
/// code units of a surrogate pair share a level.
/// </para>
/// <para>
/// Rule X9 removes explicit embedding and override controls and every character of class BN from the ordering. Each
/// still has a level, which is that of the code unit before it after rule L1, or the paragraph level at the start of
/// the paragraph. <c>TextLayout</c> of PinataLabs.Typography applies rule L1 to each line as <see cref="GetVisualRuns"/>
/// does, and draws a removed character at the start of a line in the run of the character after it, where
/// <see cref="GetVisualRuns"/> puts a joiner.
/// </para>
/// <para>
/// U+200C ZERO WIDTH NON-JOINER and U+200D ZERO WIDTH JOINER are kept in a run, because they decide how the letters
/// on either side join and a shaper has to see them next to the letter they shape. Every other removed character is
/// in no run, and ends the run before it. A joiner is in the run of the character before it, with these exceptions.
/// Where the level changes at the joiner, and the character after it joins to the character before it (the Arabic
/// joining type of that character is right joining, dual joining or join causing), the joiner is in the run after it,
/// so that <c>a ZWJ ب</c> gives the Arabic run its joiner. A joiner at the start of a line, or after a removed
/// character that is not a joiner, is in the run of the character after it, and a joiner that no character follows
/// before the end of the line or the next removed character is a run of its own. In every case the run has the level
/// of the characters in it, which for a joiner moved to the run after it is not the entry of that joiner in
/// <see cref="Levels"/>. A run never overlaps another.
/// </para>
/// </remarks>
public sealed class BidiParagraph
{
    private readonly string text;

    // The index of the first code unit of each code point of the text, then the length of the text.
    private readonly int[] codePointStarts;

    // The bidi type and the level before rule L1 of each code point of the text.
    private readonly ReadOnlyArraySlice<BidiCharacterType> types;
    private readonly sbyte[] resolvedLevels;
    private readonly byte[] levels;

    private BidiParagraph(
        string text,
        int[] codePointStarts,
        ReadOnlyArraySlice<BidiCharacterType> types,
        sbyte[] resolvedLevels,
        byte[] levels,
        int start,
        int length,
        byte paragraphLevel)
    {
        this.text = text;
        this.codePointStarts = codePointStarts;
        this.types = types;
        this.resolvedLevels = resolvedLevels;
        this.levels = levels;
        this.Start = start;
        this.Length = length;
        this.ParagraphLevel = paragraphLevel;
    }

    /// <summary>
    /// Gets the index of the first code unit of the paragraph in the text. It is 0 for <see cref="Resolve"/>.
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// Gets the number of code units of the paragraph, its paragraph separator included.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets the embedding level of the paragraph: even when it runs left to right, odd when it runs right to left.
    /// This is the level the caller asked for, or the level that rules P2 and P3 read from the paragraph.
    /// </summary>
    public byte ParagraphLevel { get; }

    /// <summary>
    /// Gets the embedding level of each UTF-16 code unit of the paragraph, from <see cref="Start"/>, in logical order,
    /// with rule L1 applied to the whole paragraph as one line. Use <see cref="GetVisualRuns"/> for a line that is part of
    /// the paragraph.
    /// </summary>
    public ReadOnlySpan<byte> Levels => this.levels.AsSpan(this.Start, this.Length);

    internal ReadOnlySpan<char> Text => this.text;

    /// <summary>
    /// Gets whether rule X9 removes the character at an index from the ordering.
    /// </summary>
    /// <remarks>
    /// Rule X9 removes the explicit embedding and override controls (LRE, RLE, LRO, RLO and PDF) and every character of
    /// class BN, which includes U+200C ZERO WIDTH NON-JOINER and U+200D ZERO WIDTH JOINER. A removed character has an
    /// entry in <see cref="Levels"/> like any other, but it takes no part in the ordering. The two joiners count as
    /// removed here even though <see cref="GetVisualRuns"/> keeps them in a run, for the shaper. The two code units of a
    /// surrogate pair give the same answer.
    /// </remarks>
    /// <param name="index">The index of the code unit, from <see cref="Start"/> like <see cref="Levels"/>.</param>
    /// <returns><see langword="true"/> when rule X9 removes the character.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative, or not less than <see cref="Length"/>.</exception>
    public bool IsRemovedByX9(int index)
    {
        if ((uint)index >= (uint)this.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return BidiAlgorithm.IsRemovedByX9(this.types[this.GetCodePointIndex(this.Start + index)]);
    }

    /// <summary>
    /// Gets the direction of the first strong character of a text, for a caller that resolves a text of several
    /// paragraphs at one level.
    /// </summary>
    /// <remarks>
    /// Rules P2 and P3 read the direction from the first character of class L, R or AL that is not inside an isolate,
    /// but unlike <see cref="ResolveAll"/> this looks past each paragraph separator, as rule HL1 allows. Pass the result
    /// to <see cref="ResolveAll"/> to resolve every paragraph of one line of text at one level.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <returns>
    /// <see cref="BidiParagraphDirection.RightToLeft"/> when the first strong character is of class R or AL, and
    /// <see cref="BidiParagraphDirection.LeftToRight"/> when it is of class L or the text has none. It is never
    /// <see cref="BidiParagraphDirection.Auto"/>.
    /// </returns>
    public static BidiParagraphDirection GetTextDirection(ReadOnlySpan<char> text)
    {
        var data = new BidiData();
        data.Init(text, 2);
        return BidiAlgorithm.Instance.Value!.ResolveTextEmbeddingLevel(data.Types) == 1
            ? BidiParagraphDirection.RightToLeft
            : BidiParagraphDirection.LeftToRight;
    }

    /// <summary>
    /// Resolves a paragraph of text.
    /// </summary>
    /// <param name="text">The paragraph. A paragraph separator can only be its last code unit, or CR LF its last two.</param>
    /// <param name="direction">The direction of the paragraph, or <see cref="BidiParagraphDirection.Auto"/> to read it from the text.</param>
    /// <returns>The resolved paragraph.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="text"/> holds more than one paragraph. <see cref="ResolveAll"/> resolves each of them.
    /// </exception>
    public static BidiParagraph Resolve(ReadOnlySpan<char> text, BidiParagraphDirection direction)
    {
        BidiParagraph[] paragraphs = ResolveAll(text, direction);
        if (paragraphs.Length > 1)
        {
            throw new ArgumentException(
                $"The text holds {paragraphs.Length} paragraphs: a paragraph separator ends the first before code unit {paragraphs[1].Start}. ResolveAll resolves each of them.",
                nameof(text));
        }

        return paragraphs[0];
    }

    /// <summary>
    /// Resolves each paragraph of a text.
    /// </summary>
    /// <param name="text">The text, which rule P1 splits after each paragraph separator.</param>
    /// <param name="direction">
    /// The direction of every paragraph, or <see cref="BidiParagraphDirection.Auto"/> for each to read its own from its
    /// text.
    /// </param>
    /// <returns>
    /// The paragraphs in the order of the text. They cover the text, and empty text is one empty paragraph. Text that
    /// ends with a paragraph separator has no empty paragraph after it.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
    public static BidiParagraph[] ResolveAll(ReadOnlySpan<char> text, BidiParagraphDirection direction)
    {
        sbyte requestedLevel = direction switch
        {
            BidiParagraphDirection.LeftToRight => 0,
            BidiParagraphDirection.RightToLeft => 1,
            BidiParagraphDirection.Auto => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

        var data = new BidiData();
        data.Init(text, requestedLevel);

        BidiAlgorithm bidi = BidiAlgorithm.Instance.Value!;
        bidi.Process(data, resetWhitespace: false);

        string copy = text.ToString();
        sbyte[] resolvedLevels = bidi.ResolvedLevels.Span.ToArray();
        int[] codePointStarts = new int[resolvedLevels.Length + 1];
        var levels = new byte[text.Length];
        var paragraphs = new BidiParagraph[bidi.Paragraphs.Count];
        int codePointIndex = 0;
        int unit = 0;
        var enumerator = new SpanCodePointEnumerator(text);
        for (int p = 0; p < paragraphs.Length; p++)
        {
            BidiAlgorithm.Paragraph paragraph = bidi.Paragraphs[p];

            // Levels has rule L1 applied to the paragraph as one line.
            sbyte[] paragraphLevels = resolvedLevels.AsSpan(paragraph.Start, paragraph.Length).ToArray();
            BidiAlgorithm.ResetWhitespaceLevels(data.Types.Slice(paragraph.Start, paragraph.Length), paragraphLevels, paragraph.Level);

            int start = unit;
            for (; codePointIndex < paragraph.End && enumerator.MoveNext(); codePointIndex++)
            {
                codePointStarts[codePointIndex] = unit;
                int width = enumerator.Current.Utf16SequenceLength;
                levels.AsSpan(unit, width).Fill((byte)paragraphLevels[codePointIndex - paragraph.Start]);
                unit += width;
            }

            paragraphs[p] = new BidiParagraph(copy, codePointStarts, data.Types, resolvedLevels, levels, start, unit - start, (byte)paragraph.Level);
        }

        codePointStarts[^1] = text.Length;
        return paragraphs;
    }

    /// <summary>
    /// Gets the runs of one line of the paragraph in visual order, leftmost first.
    /// </summary>
    /// <remarks>
    /// Rule L1 is applied to the line, so the whitespace at its end, and before each separator in it, takes the paragraph
    /// level. Rule L2 then orders the runs. The characters inside a run are in logical order, and the caller
    /// draws them reversed when <see cref="BidiLevelRun.IsRightToLeft"/> is set.
    /// </remarks>
    /// <param name="lineStart">The index of the first code unit of the line, in the text.</param>
    /// <param name="lineLength">The number of code units in the line.</param>
    /// <returns>The runs of the line.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The line is not inside the paragraph, or starts or ends between the two code units of a surrogate pair.</exception>
    public BidiLevelRun[] GetVisualRuns(int lineStart, int lineLength)
    {
        int end = this.Start + this.Length;
        if (lineStart < this.Start || lineStart > end || this.SplitsSurrogatePair(lineStart))
        {
            throw new ArgumentOutOfRangeException(nameof(lineStart));
        }

        if (lineLength < 0 || lineLength > end - lineStart || this.SplitsSurrogatePair(lineStart + lineLength))
        {
            throw new ArgumentOutOfRangeException(nameof(lineLength));
        }

        if (lineLength == 0)
        {
            return [];
        }

        int first = this.GetCodePointIndex(lineStart);
        int last = this.GetCodePointIndex(lineStart + lineLength);
        List<BidiLevelRun> runs = [];
        foreach (LineOrdering.Run run in LineOrdering.GetVisualRuns(this.types, this.resolvedLevels, first, last - first, (sbyte)this.ParagraphLevel))
        {
            this.AddKeptRuns(runs, run, first, last);
        }

        return [.. runs];
    }

    // Gives the index of the code point that holds a code unit, or the number of code points for the end of the text.
    private int GetCodePointIndex(int index)
    {
        // Text with no surrogate pair has one code point for each code unit.
        if (this.codePointStarts.Length == this.text.Length + 1)
        {
            return index;
        }

        int codePoint = Array.BinarySearch(this.codePointStarts, index);
        return codePoint >= 0 ? codePoint : ~codePoint - 1;
    }

    private bool SplitsSurrogatePair(int index)
        => index > 0
        && index < this.text.Length
        && char.IsHighSurrogate(this.text[index - 1])
        && char.IsLowSurrogate(this.text[index]);

    // Adds the parts of a visual run that a removed character other than a joiner does not take out, in visual order,
    // once the joiners at each end of the run are in the run that they go with.
    private void AddKeptRuns(List<BidiLevelRun> runs, LineOrdering.Run run, int lineStart, int lineEnd)
    {
        int first = runs.Count;
        int end = this.MoveBoundaryOverJoiners(run.End, lineStart, lineEnd);
        int start = this.MoveBoundaryOverJoiners(run.Start, lineStart, lineEnd);
        for (int i = start; i < end; i++)
        {
            int partStart = i;
            while (i < end && this.IsKept(i))
            {
                i++;
            }

            if (i > partStart)
            {
                int unit = this.codePointStarts[partStart];
                runs.Add(new BidiLevelRun(unit, this.codePointStarts[i] - unit, (byte)run.Level));
            }
        }

        if (run.IsRightToLeft)
        {
            runs.Reverse(first, runs.Count - first);
        }
    }

    // Moves the boundary between two runs to the start or to the end of the joiners around it. They go with the
    // character before them, except when there is none, or when the character after them joins to it.
    private int MoveBoundaryOverJoiners(int boundary, int lineStart, int lineEnd)
    {
        if (boundary == lineStart || boundary == lineEnd)
        {
            return boundary;
        }

        int end = boundary;
        while (end < lineEnd && this.IsJoiningControl(end))
        {
            end++;
        }

        int start = boundary;
        while (start > lineStart && this.IsJoiningControl(start - 1))
        {
            start--;
        }

        bool followsCharacter = start > lineStart && !BidiAlgorithm.IsRemovedByX9(this.types[start - 1]);
        bool precedesCharacter = end < lineEnd && !BidiAlgorithm.IsRemovedByX9(this.types[end]);
        return followsCharacter && !(precedesCharacter && this.JoinsToPrevious(end)) ? end : start;
    }

    private bool IsKept(int codePointIndex)
        => !BidiAlgorithm.IsRemovedByX9(this.types[codePointIndex]) || this.IsJoiningControl(codePointIndex);

    private bool JoinsToPrevious(int codePointIndex)
    {
        CodePoint codePoint = CodePoint.DecodeFromUtf16At(this.text, this.codePointStarts[codePointIndex], out _);
        return CodePoint.GetArabicJoiningClass(codePoint).JoiningType
            is ArabicJoiningType.RightJoining or ArabicJoiningType.DualJoining or ArabicJoiningType.JoinCausing;
    }

    private bool IsJoiningControl(int codePointIndex)
        => this.text[this.codePointStarts[codePointIndex]] is '\u200C' or '\u200D';
}
