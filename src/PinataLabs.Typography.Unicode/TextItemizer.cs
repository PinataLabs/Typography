// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Cuts text into the runs that a shaper takes one at a time: each in one script and one direction, in the order they
/// are drawn.
/// </summary>
/// <remarks>
/// <para>
/// The bidi algorithm says which way each stretch of text runs, and script itemization says which script it is in. A
/// shaper needs both, so the runs are those of the bidi algorithm cut at each change of script.
/// </para>
/// <para>
/// A script is found inside each bidi run and not across the paragraph. A space takes the script of the text before
/// it, but before it in the run the space is drawn in. In a Latin word, a space and an Arabic word, the space goes
/// with the Latin when the paragraph is read as a whole, and the bidi algorithm then draws it inside the Arabic.
/// </para>
/// <para>
/// A bidi run that holds several scripts is one direction, so its pieces are drawn in that direction: when it runs
/// right to left, the piece written first is the rightmost.
/// </para>
/// <para>
/// Han, Hiragana and Katakana are one run in Japanese text, as the shaper of PinataLabs.Typography takes them, so that a
/// lookup of a Japanese font between a kanji and a kana applies. Text is Japanese when its language is Japanese, or when
/// it has no language and its paragraph has Hiragana or Katakana. A run of Han and kana has the script
/// <see cref="ScriptClass.Han"/>, and a run of Hiragana and Katakana has the script
/// <see cref="ScriptClass.KatakanaOrHiragana"/>. Text of any other language keeps a run for each of the three scripts.
/// </para>
/// </remarks>
public static class TextItemizer
{
    /// <summary>
    /// Gets the runs of a text with each of its paragraphs as one line: the runs of each paragraph in visual order,
    /// leftmost first, and the paragraphs in the order of the text.
    /// </summary>
    /// <param name="text">The text, which <see cref="BidiParagraph.ResolveAll"/> splits into paragraphs.</param>
    /// <param name="direction">
    /// The direction of every paragraph, or <see cref="BidiParagraphDirection.Auto"/> for each to read its own from its
    /// text.
    /// </param>
    /// <returns>The runs, which cover all of the text but the characters that rule X9 removes, other than U+200C and U+200D.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
    public static ItemizedRun[] Itemize(ReadOnlySpan<char> text, BidiParagraphDirection direction)
        => Itemize(text, direction, null);

    /// <summary>
    /// Gets the runs of a text of a language with each of its paragraphs as one line: the runs of each paragraph in
    /// visual order, leftmost first, and the paragraphs in the order of the text.
    /// </summary>
    /// <param name="text">The text, which <see cref="BidiParagraph.ResolveAll"/> splits into paragraphs.</param>
    /// <param name="direction">
    /// The direction of every paragraph, or <see cref="BidiParagraphDirection.Auto"/> for each to read its own from its
    /// text.
    /// </param>
    /// <param name="language">
    /// The BCP 47 language tag of the text, such as <c>ja</c> or <c>zh-Hans</c>, or <see langword="null"/> or empty for
    /// text of no language. Han, Hiragana and Katakana are one run when the primary subtag is <c>ja</c>, in any case and ended by <c>-</c> or the <c>_</c> of a POSIX locale, or
    /// when there is no language.
    /// </param>
    /// <returns>The runs, which cover all of the text but the characters that rule X9 removes, other than U+200C and U+200D.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a defined value.</exception>
    public static ItemizedRun[] Itemize(ReadOnlySpan<char> text, BidiParagraphDirection direction, string? language)
    {
        var runs = new List<ItemizedRun>();
        foreach (BidiParagraph paragraph in BidiParagraph.ResolveAll(text, direction))
        {
            runs.AddRange(Itemize(paragraph, paragraph.Start, paragraph.Length, language));
        }

        return [.. runs];
    }

    /// <summary>
    /// Gets the runs of one line of a resolved paragraph in visual order, leftmost first.
    /// </summary>
    /// <remarks>
    /// The runs are those of <see cref="BidiParagraph.GetVisualRuns"/> for the line, so rule L1 applies to the line
    /// and the characters that rule X9 removes are in no run, except U+200C and U+200D.
    /// </remarks>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="lineStart">The index of the first code unit of the line, in the text.</param>
    /// <param name="lineLength">The number of code units in the line.</param>
    /// <returns>The runs of the line.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="paragraph"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line is not inside the paragraph.</exception>
    public static ItemizedRun[] Itemize(BidiParagraph paragraph, int lineStart, int lineLength)
        => Itemize(paragraph, lineStart, lineLength, null);

    /// <summary>
    /// Gets the runs of one line of a resolved paragraph of a language in visual order, leftmost first.
    /// </summary>
    /// <remarks>
    /// The runs are those of <see cref="BidiParagraph.GetVisualRuns"/> for the line, so rule L1 applies to the line
    /// and the characters that rule X9 removes are in no run, except U+200C and U+200D.
    /// </remarks>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="lineStart">The index of the first code unit of the line, in the text.</param>
    /// <param name="lineLength">The number of code units in the line.</param>
    /// <param name="language">
    /// The BCP 47 language tag of the text, such as <c>ja</c> or <c>zh-Hans</c>, or <see langword="null"/> or empty for
    /// text of no language. Han, Hiragana and Katakana are one run when the primary subtag is <c>ja</c>, in any case and ended by <c>-</c> or the <c>_</c> of a POSIX locale, or
    /// when there is no language.
    /// </param>
    /// <returns>The runs of the line.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="paragraph"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line is not inside the paragraph.</exception>
    public static ItemizedRun[] Itemize(BidiParagraph paragraph, int lineStart, int lineLength, string? language)
    {
        ArgumentNullException.ThrowIfNull(paragraph);

        bool joinsHanAndKana = JoinsHanAndKana(language);
        BidiLevelRun[] levelRuns = paragraph.GetVisualRuns(lineStart, lineLength);
        var runs = new List<ItemizedRun>(levelRuns.Length);
        foreach (BidiLevelRun levelRun in levelRuns)
        {
            int first = runs.Count;
            foreach (ScriptRun scriptRun in ScriptItemizer.Itemize(paragraph.Text, levelRun.Start, levelRun.Length, joinsHanAndKana))
            {
                runs.Add(new ItemizedRun(scriptRun.Start, scriptRun.Length, scriptRun.Script, levelRun.Level));
            }

            if (levelRun.IsRightToLeft)
            {
                runs.Reverse(first, runs.Count - first);
            }
        }

        return [.. runs];
    }

    // A line is inside one paragraph. Two characters of Han, Hiragana or Katakana of different scripts in one paragraph
    // make it a paragraph with kana, so text of no language joins them as Japanese text does.
    private static bool JoinsHanAndKana(string? language)
        => string.IsNullOrEmpty(language)
        || (language.StartsWith("ja", StringComparison.OrdinalIgnoreCase) && (language.Length == 2 || language[2] is '-' or '_'));
}
