// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.CMap;

/// <summary>
/// What the format 14 subtable of the cmap table gives for a character and the variation selector after it, as
/// HarfBuzz's glyph_variant_t.
/// </summary>
internal enum GlyphVariant
{
    /// <summary>
    /// The sequence is not listed, so the selector is not part of it.
    /// </summary>
    NotFound,

    /// <summary>
    /// The sequence has a glyph of its own.
    /// </summary>
    Found,

    /// <summary>
    /// The sequence has the nominal glyph of the character.
    /// </summary>
    UseDefault,
}
