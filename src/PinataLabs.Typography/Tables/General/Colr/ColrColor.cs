// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// A color of a paint: an entry of the color palette, and the alpha of the paint to multiply into it.
/// </summary>
/// <param name="PaletteIndex">The palette entry, or 0xFFFF for the text color.</param>
/// <param name="Alpha">The alpha of the paint, from 0 to 1 for a valid font.</param>
internal readonly record struct ColrColor(ushort PaletteIndex, float Alpha)
{
    internal const ushort Foreground = 0xFFFF;

    public bool IsForeground => this.PaletteIndex == Foreground;
}
