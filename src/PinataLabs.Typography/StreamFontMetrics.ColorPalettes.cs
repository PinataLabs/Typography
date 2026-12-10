// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Globalization;

namespace PinataLabs.Typography;

/// <content>
/// Contains the CPAL palettes.
/// </content>
internal partial class StreamFontMetrics
{
    /// <inheritdoc/>
    public override IReadOnlyList<FontColorPalette> GetColorPalettes(CultureInfo? culture = null) => [];

    /// <inheritdoc/>
    public override IReadOnlyList<string?> GetColorPaletteEntryNames(CultureInfo? culture = null) => [];
}
