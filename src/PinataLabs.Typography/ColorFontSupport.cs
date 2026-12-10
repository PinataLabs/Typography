// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// Options for enabling color font support during layout and rendering.
/// </summary>
[Flags] // flags is because in the future we might want to add support for additional color font storage formats and might want to support multiple at once.
public enum ColorFontSupport
{
    /// <summary>
    /// Don't try rendering color glyphs at all
    /// </summary>
    None = 0,

    /// <summary>
    /// Render using glyphs accessed via Microsoft's COLR/CPAL table extensions to OpenType
    /// </summary>
    MicrosoftColrFormat = 1,

    /// <summary>
    /// Render using the COLR version 1 paint graphs of the COLR table. Without this flag the library ignores the
    /// version 1 records and draws the COLR version 0 layers, or the outline. The paints of a variable instance draw at the
    /// default instance until the library applies the deltas of the <c>Var</c> paint formats (issue #295).
    /// </summary>
    ColrV1 = 2
}
