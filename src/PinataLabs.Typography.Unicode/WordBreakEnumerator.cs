// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Supports a simple iteration over the word segments of a text, each one a <see cref="WordSegment"/>.
/// Implementation of the default word boundary rules of UAX #29.
/// <see href="https://www.unicode.org/reports/tr29/#Word_Boundary_Rules"/>
/// Methods are pattern-matched by compiler to allow using foreach pattern.
/// </summary>
/// <remarks>
/// <para>
/// The rules are those of Unicode 18.0.0, which WordBreakTest.txt checks. The segments cover the whole text with no
/// gap, and an empty text gives none. A segment is a word, or a stretch of spaces, punctuation or symbols between
/// words: <see cref="WordSegment.Kind"/> tells which.
/// </para>
/// <para>
/// A text in a script that is written without spaces, such as Thai, is not split into words: that takes a
/// dictionary. Han characters and hiragana each come as a segment of their own, except the iteration marks
/// U+3005 and U+303B, which UAX #29 treats as letters and joins to the letters beside them.
/// </para>
/// </remarks>
public ref struct WordBreakEnumerator
{
    private readonly ReadOnlySpan<char> source;

    // The index of the next code point to read, which is the end of the segment that was read last.
    private int position;

    // The class of the code point before the position. At the start of the text it is Newline, which is how
    // rule WB4 treats the start of text as well: nothing before it for an Extend to extend.
    private WordBreakClass previousRaw;

    // The classes of the last two units before the position. WB4 joins an Extend, Format or ZWJ to the code point
    // before it, so a unit is that code point alone. The class is Other where there is no unit.
    private WordBreakClass previous;
    private WordBreakClass beforePrevious;

    // Whether the units before the position end in an odd number of regional indicators (WB15 and WB16).
    private bool oddRegionalIndicators;

    /// <summary>
    /// Initializes a new instance of the <see cref="WordBreakEnumerator"/> struct.
    /// </summary>
    /// <param name="source">The text to find the word segments of.</param>
    public WordBreakEnumerator(ReadOnlySpan<char> source)
        : this()
    {
        this.source = source;
        this.previousRaw = WordBreakClass.Newline;
    }

    /// <summary>
    /// Gets the word segment the enumerator is at. It is the default value before the first
    /// <see cref="MoveNext"/> and once that has returned <see langword="false"/>.
    /// </summary>
    public WordSegment Current { get; private set; }

    /// <summary>
    /// Returns an enumerator that iterates through the collection.
    /// </summary>
    /// <returns>An enumerator that iterates through the collection.</returns>
    public readonly WordBreakEnumerator GetEnumerator() => this;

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

        WordBreakKind kind = WordBreakKind.None;
        while (this.position < this.source.Length)
        {
            uint value = UnicodeData.GetWordBreakValue(
                (uint)CodePoint.DecodeFromUtf16At(this.source, this.position, out int count).Value);
            WordBreakClass current = TrieValueLayout.GetWordBreakClass(value);

            // The first code point of a segment follows a boundary: the one before it, or the start of the text.
            if (this.position > start && this.IsBoundary(current, value, this.position + count))
            {
                break;
            }

            if (this.Advance(current))
            {
                // The kinds are ordered as the ICU rule status is, and the highest one in the segment wins.
                kind = (WordBreakKind)Math.Max((int)kind, (int)GetKind(current, value));
            }

            this.position += count;
        }

        this.Current = new WordSegment(start, this.position - start, kind);
        return true;
    }

    private static WordBreakKind GetKind(WordBreakClass wordBreakClass, uint value)
    {
        // U+3005 and U+303B are Han with Word_Break ALetter: WB5 joins them to letters, so they count as letters.
        if (TrieValueLayout.IsIdeographic(value) && wordBreakClass != WordBreakClass.ALetter)
        {
            return WordBreakKind.Ideographic;
        }

        return wordBreakClass switch
        {
            WordBreakClass.ALetter or WordBreakClass.HebrewLetter => WordBreakKind.Letter,
            WordBreakClass.Numeric => WordBreakKind.Number,
            WordBreakClass.Katakana => WordBreakKind.Kana,
            _ => WordBreakKind.None,
        };
    }

    private static bool IsLetter(WordBreakClass wordBreakClass)
        => wordBreakClass is WordBreakClass.ALetter or WordBreakClass.HebrewLetter;

    private static bool IsLetterOrNumericOrKatakana(WordBreakClass wordBreakClass)
        => IsLetter(wordBreakClass) || wordBreakClass is WordBreakClass.Numeric or WordBreakClass.Katakana;

    private static bool IsNewline(WordBreakClass wordBreakClass)
        => wordBreakClass is WordBreakClass.CR or WordBreakClass.LF or WordBreakClass.Newline;

    // WB4 gives these no boundary of their own, unless they follow a Newline, CR or LF, or start the text.
    private static bool IsJoiner(WordBreakClass wordBreakClass)
        => wordBreakClass is WordBreakClass.Extend or WordBreakClass.Format or WordBreakClass.ZWJ;

    // MidNumLetQ
    private static bool IsMidNumLetQ(WordBreakClass wordBreakClass)
        => wordBreakClass is WordBreakClass.MidNumLet or WordBreakClass.SingleQuote;

    /// <summary>
    /// Decides whether a boundary falls before a code point, for the text before it that the enumerator has read.
    /// </summary>
    /// <param name="current">The class of the code point after the boundary.</param>
    /// <param name="value">The trie value of that code point.</param>
    /// <param name="next">The index of the code point after it.</param>
    /// <returns><see langword="true"/> if the text breaks there.</returns>
    private readonly bool IsBoundary(WordBreakClass current, uint value, int next)
    {
        WordBreakClass previousRaw = this.previousRaw;

        // WB3, WB3a and WB3b: break around newlines, except in CR LF.
        if (previousRaw == WordBreakClass.CR && current == WordBreakClass.LF)
        {
            return false;
        }

        if (IsNewline(previousRaw) || IsNewline(current))
        {
            return true;
        }

        // WB3c: do not break within emoji zwj sequences.
        if (previousRaw == WordBreakClass.ZWJ && TrieValueLayout.IsExtendedPictographic(value))
        {
            return false;
        }

        // WB3d: keep horizontal whitespace together.
        if (previousRaw == WordBreakClass.WSegSpace && current == WordBreakClass.WSegSpace)
        {
            return false;
        }

        // WB4: ignore Format and Extend characters.
        if (IsJoiner(current))
        {
            return false;
        }

        WordBreakClass previous = this.previous;
        bool currentIsLetter = IsLetter(current);

        // WB5: do not break between most letters.
        if (IsLetter(previous) && currentIsLetter)
        {
            return false;
        }

        // WB6 and WB7: do not break letters across certain punctuation.
        if (IsLetter(previous)
            && (current == WordBreakClass.MidLetter || IsMidNumLetQ(current))
            && IsLetter(this.PeekUnit(next)))
        {
            return false;
        }

        if (IsLetter(this.beforePrevious)
            && (previous == WordBreakClass.MidLetter || IsMidNumLetQ(previous))
            && currentIsLetter)
        {
            return false;
        }

        // WB7a, WB7b and WB7c: the Hebrew letter with a quote.
        if (previous == WordBreakClass.HebrewLetter && current == WordBreakClass.SingleQuote)
        {
            return false;
        }

        if (previous == WordBreakClass.HebrewLetter
            && current == WordBreakClass.DoubleQuote
            && this.PeekUnit(next) == WordBreakClass.HebrewLetter)
        {
            return false;
        }

        if (this.beforePrevious == WordBreakClass.HebrewLetter
            && previous == WordBreakClass.DoubleQuote
            && current == WordBreakClass.HebrewLetter)
        {
            return false;
        }

        // WB8, WB9 and WB10: do not break within sequences of digits, or digits adjacent to letters.
        if (previous == WordBreakClass.Numeric && (current == WordBreakClass.Numeric || currentIsLetter))
        {
            return false;
        }

        if (IsLetter(previous) && current == WordBreakClass.Numeric)
        {
            return false;
        }

        // WB11 and WB12: do not break within sequences such as 3.2 or 3,456.789.
        if (this.beforePrevious == WordBreakClass.Numeric
            && (previous == WordBreakClass.MidNum || IsMidNumLetQ(previous))
            && current == WordBreakClass.Numeric)
        {
            return false;
        }

        if (previous == WordBreakClass.Numeric
            && (current == WordBreakClass.MidNum || IsMidNumLetQ(current))
            && this.PeekUnit(next) == WordBreakClass.Numeric)
        {
            return false;
        }

        // WB13: do not break between Katakana.
        if (previous == WordBreakClass.Katakana && current == WordBreakClass.Katakana)
        {
            return false;
        }

        // WB13a and WB13b: do not break from extenders.
        if (current == WordBreakClass.ExtendNumLet && (IsLetterOrNumericOrKatakana(previous) || previous == WordBreakClass.ExtendNumLet))
        {
            return false;
        }

        if (previous == WordBreakClass.ExtendNumLet && IsLetterOrNumericOrKatakana(current))
        {
            return false;
        }

        // WB15 and WB16: do not break within emoji flag sequences, after an odd number of regional indicators.
        if (previous == WordBreakClass.RegionalIndicator && current == WordBreakClass.RegionalIndicator && this.oddRegionalIndicators)
        {
            return false;
        }

        // WB999: otherwise, break everywhere.
        return true;
    }

    /// <summary>
    /// Takes the code point at the position into the text read so far.
    /// </summary>
    /// <param name="current">The class of the code point.</param>
    /// <returns>
    /// <see langword="true"/> if the code point is a unit of its own, and <see langword="false"/> if WB4 joins it to the
    /// one before it.
    /// </returns>
    private bool Advance(WordBreakClass current)
    {
        bool isUnit = !IsJoiner(current) || IsNewline(this.previousRaw);
        if (isUnit)
        {
            this.oddRegionalIndicators = current == WordBreakClass.RegionalIndicator
                && (this.previous != WordBreakClass.RegionalIndicator || !this.oddRegionalIndicators);
            this.beforePrevious = this.previous;
            this.previous = current;
        }

        this.previousRaw = current;
        return isUnit;
    }

    // The class of the first unit that starts at or after an index: the code points that WB4 joins to the one before
    // them are skipped. It is Other at the end of the text.
    private readonly WordBreakClass PeekUnit(int index)
    {
        while (index < this.source.Length)
        {
            CodePoint codePoint = CodePoint.DecodeFromUtf16At(this.source, index, out int count);
            WordBreakClass wordBreakClass = TrieValueLayout.GetWordBreakClass(UnicodeData.GetWordBreakValue((uint)codePoint.Value));
            if (!IsJoiner(wordBreakClass))
            {
                return wordBreakClass;
            }

            index += count;
        }

        return WordBreakClass.Other;
    }
}
