// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography;

/// <summary>
/// Defines where a line may break inside a word and show a hyphen, as the CSS Text 3 <c>hyphens</c> property does.
/// </summary>
public enum Hyphens
{
    /// <summary>
    /// No hyphen is shown. A line can still break after a soft hyphen (U+00AD), as Unicode allows, but the soft hyphen
    /// is not drawn there. This is the layout of 1.0.x.
    /// </summary>
    None = 0,

    /// <summary>
    /// A line that breaks after a soft hyphen (U+00AD) shows a hyphen at its end. The hyphen is a glyph of the font of
    /// the word: U+2010 HYPHEN, or U+002D HYPHEN-MINUS when the font lacks U+2010. A soft hyphen where no line breaks
    /// is not drawn.
    /// </summary>
    Manual = 1,

    /// <summary>
    /// As <see cref="Manual"/>, and a line can also break inside a word at a place that the
    /// <see cref="HyphenationPatterns"/> of the language of the word allow, where it shows a hyphen. Text whose language
    /// has no patterns in <see cref="TextOptions.HyphenationPatterns"/> breaks at its soft hyphens only, as CSS requires
    /// a known language for automatic hyphenation. A word with a soft hyphen breaks only at its soft hyphens.
    /// </summary>
    Auto = 2,
}
