// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Supports a simple iteration over the sentences of a text, each one a <see cref="SentenceSegment"/>.
/// Implementation of the default sentence boundary rules of UAX #29.
/// <see href="https://www.unicode.org/reports/tr29/#Sentence_Boundary_Rules"/>
/// Methods are pattern-matched by compiler to allow using foreach pattern.
/// </summary>
/// <remarks>
/// The rules are those of Unicode 18.0.0, which SentenceBreakTest.txt checks. The segments cover the whole text with
/// no gap, and an empty text gives none. A sentence ends after its terminator, the closing punctuation and spaces that
/// follow, and a paragraph separator if there is one, so those belong to the sentence. The rules do not know
/// abbreviations: <c>Mr. Smith</c> before a capital letter is two sentences.
/// </remarks>
public ref struct SentenceBreakEnumerator
{
    private readonly ReadOnlySpan<char> source;

    // The index of the next code point to read, which is the end of the segment that was read last.
    private int position;

    // The class of the code point before the position. At the start of the text it is Sep, which is how
    // rule SB5 treats the start of text as well: nothing before it for an Extend to extend.
    private SentenceBreakClass previousRaw;

    // The class of the last unit before the position. SB5 joins an Extend or Format to the code point before it,
    // so a unit is that code point alone. The class is Other where there is no unit.
    private SentenceBreakClass previous;

    // The text before the position ends in a terminator, closing punctuation and spaces, as SB8 to SB11 read it.
    private Terminator terminator;

    // After the terminator, no closing punctuation or space yet, then closing punctuation, then a space.
    private Stage stage;

    // The unit before an ATerm is Upper or Lower, for SB7.
    private bool letterBeforeATerm;

    /// <summary>
    /// Initializes a new instance of the <see cref="SentenceBreakEnumerator"/> struct.
    /// </summary>
    /// <param name="source">The text to find the sentences of.</param>
    public SentenceBreakEnumerator(ReadOnlySpan<char> source)
        : this()
    {
        this.source = source;
        this.previousRaw = SentenceBreakClass.Sep;
    }

    private enum Terminator
    {
        None,
        ATerm,
        STerm,
    }

    private enum Stage
    {
        Terminator,
        Close,
        Space,
    }

    /// <summary>
    /// Gets the sentence the enumerator is at. It is the default value before the first
    /// <see cref="MoveNext"/> and once that has returned <see langword="false"/>.
    /// </summary>
    public SentenceSegment Current { get; private set; }

    /// <summary>
    /// Returns an enumerator that iterates through the collection.
    /// </summary>
    /// <returns>An enumerator that iterates through the collection.</returns>
    public readonly SentenceBreakEnumerator GetEnumerator() => this;

    /// <summary>
    /// Advances the enumerator to the next element of the collection.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> if the enumerator was successfully advanced to the next element;
    /// <see langword="false"/> if the enumerator has passed the end of the collection.
    /// </returns>
    public bool MoveNext()
    {
        int start = this.position;
        if (start >= this.source.Length)
        {
            this.Current = default;
            return false;
        }

        while (this.position < this.source.Length)
        {
            SentenceBreakClass current = UnicodeData.GetSentenceBreakClass(
                (uint)CodePoint.DecodeFromUtf16At(this.source, this.position, out int count).Value);

            // The first code point of a segment follows a boundary: the one before it, or the start of the text.
            if (this.position > start && this.IsBoundary(current, this.position))
            {
                break;
            }

            this.Advance(current);
            this.position += count;
        }

        this.Current = new SentenceSegment(start, this.position - start);
        return true;
    }

    private static bool IsParagraphSeparator(SentenceBreakClass sentenceBreakClass)
        => sentenceBreakClass is SentenceBreakClass.Sep or SentenceBreakClass.CR or SentenceBreakClass.LF;

    private static bool IsJoiner(SentenceBreakClass sentenceBreakClass)
        => sentenceBreakClass is SentenceBreakClass.Extend or SentenceBreakClass.Format;

    /// <summary>
    /// Decides whether a boundary falls before a code point, for the text before it that the enumerator has read.
    /// </summary>
    /// <param name="current">The class of the code point after the boundary.</param>
    /// <param name="index">The index of that code point.</param>
    /// <returns><see langword="true"/> if the text breaks there.</returns>
    private readonly bool IsBoundary(SentenceBreakClass current, int index)
    {
        // SB3: do not break within CRLF.
        if (this.previousRaw == SentenceBreakClass.CR && current == SentenceBreakClass.LF)
        {
            return false;
        }

        // SB4: break after paragraph separators.
        if (IsParagraphSeparator(this.previousRaw))
        {
            return true;
        }

        // SB5: ignore Format and Extend characters.
        if (IsJoiner(current))
        {
            return false;
        }

        // Every rule that is left forbids a break, except SB11 after a terminator, and SB998 forbids the rest.
        if (this.terminator == Terminator.None)
        {
            return false;
        }

        if (this.terminator == Terminator.ATerm && this.stage == Stage.Terminator)
        {
            // SB6: do not break after full stop before a number.
            if (current == SentenceBreakClass.Numeric)
            {
                return false;
            }

            // SB7: do not break after full stop between letters.
            if (this.letterBeforeATerm && current == SentenceBreakClass.Upper)
            {
                return false;
            }
        }

        // SB9 and SB10: a terminator takes closing punctuation, then spaces, then a paragraph separator.
        if (IsParagraphSeparator(current)
            || (current == SentenceBreakClass.Close && this.stage != Stage.Space)
            || current == SentenceBreakClass.Sp)
        {
            return false;
        }

        // SB8a: do not break after a terminator before a continuation or another terminator.
        if (current is SentenceBreakClass.SContinue or SentenceBreakClass.ATerm or SentenceBreakClass.STerm)
        {
            return false;
        }

        // SB8: do not break after a full stop that a lowercase letter follows, past anything but a letter,
        // a paragraph separator or a terminator.
        if (this.terminator == Terminator.ATerm && this.LowerFollows(index))
        {
            return false;
        }

        // SB11: break after a sentence terminator, but include closing punctuation, trailing spaces, and any
        // paragraph separator.
        return true;
    }

    /// <summary>
    /// Takes the code point at the position into the text read so far.
    /// </summary>
    /// <param name="current">The class of the code point.</param>
    private void Advance(SentenceBreakClass current)
    {
        // SB5 joins an Extend or Format to the unit before it, unless that is a paragraph separator or the start of text.
        if (!IsJoiner(current) || IsParagraphSeparator(this.previousRaw))
        {
            switch (current)
            {
                case SentenceBreakClass.ATerm:
                    this.letterBeforeATerm = this.previous is SentenceBreakClass.Upper or SentenceBreakClass.Lower;
                    this.terminator = Terminator.ATerm;
                    this.stage = Stage.Terminator;
                    break;
                case SentenceBreakClass.STerm:
                    this.terminator = Terminator.STerm;
                    this.stage = Stage.Terminator;
                    break;
                case SentenceBreakClass.Close when this.terminator != Terminator.None && this.stage != Stage.Space:
                    this.stage = Stage.Close;
                    break;
                case SentenceBreakClass.Sp when this.terminator != Terminator.None:
                    this.stage = Stage.Space;
                    break;
                default:
                    this.terminator = Terminator.None;
                    break;
            }

            this.previous = current;
        }

        this.previousRaw = current;
    }

    // Whether the first Lower that comes before an OLetter, an Upper, a paragraph separator or a terminator exists.
    private readonly bool LowerFollows(int index)
    {
        while (index < this.source.Length)
        {
            SentenceBreakClass sentenceBreakClass = UnicodeData.GetSentenceBreakClass(
                (uint)CodePoint.DecodeFromUtf16At(this.source, index, out int count).Value);
            if (sentenceBreakClass == SentenceBreakClass.Lower)
            {
                return true;
            }

            if (sentenceBreakClass is SentenceBreakClass.OLetter or SentenceBreakClass.Upper
                or SentenceBreakClass.ATerm or SentenceBreakClass.STerm
                || IsParagraphSeparator(sentenceBreakClass))
            {
                return false;
            }

            index += count;
        }

        return false;
    }
}
