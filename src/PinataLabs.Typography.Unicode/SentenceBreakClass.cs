// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

// Reordering these values will require the regeneration of SentenceBreakTrie.
namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The Sentence_Break property of UAX #29.
/// <see href="https://www.unicode.org/reports/tr29/#Sentence_Break_Property_Values"/>
/// The names are those of SentenceBreakProperty.txt, so the trie generator parses them.
/// </summary>
internal enum SentenceBreakClass
{
    /// <summary>
    /// Any code point that SentenceBreakProperty.txt does not list.
    /// </summary>
    Other = 0,

    CR = 1,

    LF = 2,

    Extend = 3,

    Sep = 4,

    Format = 5,

    Sp = 6,

    Lower = 7,

    Upper = 8,

    OLetter = 9,

    Numeric = 10,

    ATerm = 11,

    SContinue = 12,

    STerm = 13,

    Close = 14,
}
