// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography;

/// <summary>
/// The part of the text that a fallback font replaces in one pass.
/// </summary>
internal enum FallbackUnit
{
    /// <summary>
    /// A grapheme cluster with a missing glyph, when the fallback font has a glyph for each of its characters. The
    /// characters that an earlier font has take the fallback font too.
    /// </summary>
    GraphemeCluster,

    /// <summary>
    /// A character with a missing glyph. It is the unit for a grapheme cluster that no fallback font draws whole.
    /// </summary>
    Character,
}
