// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// What a <see cref="WordSegment"/> is, in the terms of the ICU word rule status. A caller that looks for words
/// skips the segments of kind <see cref="None"/>.
/// </summary>
public enum WordBreakKind
{
    /// <summary>
    /// The segment is not a word: spaces, punctuation, symbols and line terminators.
    /// </summary>
    None = 0,

    /// <summary>
    /// A number, such as <c>3,456.789</c>. A segment that mixes kinds has the highest one, in the order
    /// <see cref="Ideographic"/>, <see cref="Kana"/>, <see cref="Letter"/>, <see cref="Number"/>, so <c>3rd</c> and
    /// <c>mp3</c> are both letters.
    /// </summary>
    Number = 1,

    /// <summary>
    /// A word of letters, such as <c>can't</c> or <c>example.com</c>: characters with Word_Break ALetter or Hebrew_Letter.
    /// </summary>
    Letter = 2,

    /// <summary>
    /// A word of katakana.
    /// </summary>
    Kana = 3,

    /// <summary>
    /// A single Han character or hiragana, which UAX #29 gives a boundary on each side. The Han iteration marks
    /// U+3005 and U+303B are letters instead, as UAX #29 joins them to the letters beside them. Finding the words of a
    /// text in Chinese, Japanese or Thai takes a dictionary, which this package does not carry.
    /// </summary>
    Ideographic = 4,
}
