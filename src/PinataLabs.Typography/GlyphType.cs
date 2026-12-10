// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography;

/// <summary>
/// Represents the various versions of a glyph records.
/// </summary>
public enum GlyphType
{
    /// <summary>
    /// This is a fall back glyph due to a missing code point.
    /// </summary>
    Fallback,

    /// <summary>
    /// This is a standard glyph to be drawn in the style the user defines.
    /// </summary>
    Standard,

    /// <summary>
    /// This is a single layer of the multi-layer colored glyph (emoji).
    /// </summary>
    ColrLayer,

    /// <summary>
    /// This is a hyphen that the layout added at the end of a line that breaks after a soft hyphen (U+00AD), as
    /// <see cref="Hyphens.Manual"/> does, or inside a word, as <see cref="Hyphens.Auto"/> does. It is not a character of
    /// the text: its text index is that of the soft hyphen, or, where there is none, that of the last letter of the word
    /// before it, so a caller that extracts the text can skip it and join the word again.
    /// </summary>
    Hyphen,

    /// <summary>
    /// This is a glyph that the font paints with a COLR version 1 paint graph, so that one glyph stands for all its layers.
    /// A renderer that implements <see cref="IPaintGlyphRenderer"/> gets the paint calls. Another renderer gets the COLR
    /// version 0 layers of the glyph, as <see cref="ColrLayer"/> glyphs, when the font has them, and the outline of the glyph
    /// otherwise.
    /// </summary>
    ColrPaint
}
