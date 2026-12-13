// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Kern;

internal readonly struct KerningCoverage
{
    private KerningCoverage(bool horizontal, bool crossStream, bool variation)
    {
        this.Horizontal = horizontal;
        this.CrossStream = crossStream;
        this.Variation = variation;
    }

    public bool Horizontal { get; }

    public bool CrossStream { get; }

    /// <summary>
    /// Gets a value indicating whether the subtable of an Apple table holds variations, which HarfBuzz does not apply.
    /// </summary>
    public bool Variation { get; }

    /// <summary>
    /// Reads the coverage byte of a subtable of an OpenType <c>kern</c> table (version 0).
    /// </summary>
    /// <param name="coverage">The coverage byte.</param>
    /// <returns>The <see cref="KerningCoverage"/>.</returns>
    public static KerningCoverage FromOpenType(byte coverage)

        // Bit | Name         | Description
        // ----|--------------|-----------------------------------------------------------------------------
        // 0   | horizontal   | 1 if the subtable has horizontal data, 0 if vertical.
        // 1   | minimum      | 1 if the subtable has minimum values, 0 if kerning values.
        // 2   | cross-stream | 1 if kerning is perpendicular to the flow of the text.
        // 3   | override     | 1 if the value in this subtable replaces the value being accumulated.
        // 4-7 | reserved     | Set to zero.
        // HarfBuzz reads neither the minimum nor the override bit: it adds the value of every subtable.
        => new((coverage & 0x01) != 0, (coverage & 0x04) != 0, false);

    /// <summary>
    /// Reads the coverage byte of a subtable of an Apple <c>kern</c> table (version 1.0).
    /// </summary>
    /// <param name="coverage">The coverage byte.</param>
    /// <returns>The <see cref="KerningCoverage"/>.</returns>
    public static KerningCoverage FromApple(byte coverage)

        // Bit 7 is set for vertical text, bit 6 for cross-stream kerning, bit 5 for a variation subtable.
        => new((coverage & 0x80) == 0, (coverage & 0x40) != 0, (coverage & 0x20) != 0);
}
