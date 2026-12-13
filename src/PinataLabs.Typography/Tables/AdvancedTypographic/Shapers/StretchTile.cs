// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// The part that a glyph plays in a glyph that the <c>stch</c> feature of a font of a cursive script stretches over the
/// rest of its word. <see cref="ArabicShaper"/> sets it and stretches the glyph after positioning.
/// </summary>
internal enum StretchTile : byte
{
    /// <summary>
    /// The glyph is not a part of a stretched glyph.
    /// </summary>
    None = 0,

    /// <summary>
    /// The glyph is a part that is drawn once.
    /// </summary>
    Fixed = 1,

    /// <summary>
    /// The glyph is a part that is repeated to fill the width.
    /// </summary>
    Repeating = 2,
}
