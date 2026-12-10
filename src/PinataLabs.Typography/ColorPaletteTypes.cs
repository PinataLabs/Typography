// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// The background that a CPAL palette is designed for. The values are the type bits of CPAL version 1.
/// </summary>
[Flags]
public enum ColorPaletteTypes
{
    /// <summary>
    /// The palette states no preference, or the font has no CPAL version 1 type array.
    /// </summary>
    None = 0,

    /// <summary>
    /// The palette suits a light background.
    /// </summary>
    UsableWithLightBackground = 1,

    /// <summary>
    /// The palette suits a dark background.
    /// </summary>
    UsableWithDarkBackground = 2,
}
