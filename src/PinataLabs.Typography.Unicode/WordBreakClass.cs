// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

// Reordering these values will require the regeneration of WordBreakTrie.
namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The Word_Break property of UAX #29.
/// <see href="https://www.unicode.org/reports/tr29/#Word_Break_Property_Values"/>
/// The names are those of WordBreakProperty.txt without the underscores, so the trie generator parses them.
/// </summary>
internal enum WordBreakClass
{
    /// <summary>
    /// Any code point that WordBreakProperty.txt does not list.
    /// </summary>
    Other = 0,

    CR = 1,

    LF = 2,

    Newline = 3,

    Extend = 4,

    ZWJ = 5,

    RegionalIndicator = 6,

    Format = 7,

    Katakana = 8,

    HebrewLetter = 9,

    ALetter = 10,

    SingleQuote = 11,

    DoubleQuote = 12,

    MidNumLet = 13,

    MidLetter = 14,

    MidNum = 15,

    Numeric = 16,

    ExtendNumLet = 17,

    WSegSpace = 18,
}
