// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// Chooses the CPAL palette that colors the layers of a color glyph, as the CSS <c>font-palette</c> property does:
/// <see cref="Default"/>, <see cref="Light"/>, <see cref="Dark"/> or an index. The default value is <see cref="Default"/>.
/// </summary>
/// <remarks>
/// An index past the last palette of a font, and a <see cref="Light"/> or <see cref="Dark"/> choice that no palette
/// of the font satisfies, select palette 0.
/// </remarks>
public readonly struct ColorPalette : IEquatable<ColorPalette>
{
    private ColorPalette(int? index, ColorPaletteTypes preferredType)
    {
        this.Index = index;
        this.PreferredType = preferredType;
    }

    /// <summary>
    /// Gets the palette 0 of the font.
    /// </summary>
    public static ColorPalette Default => default;

    /// <summary>
    /// Gets the first palette that the font flags as usable with a light background.
    /// </summary>
    public static ColorPalette Light => new(null, ColorPaletteTypes.UsableWithLightBackground);

    /// <summary>
    /// Gets the first palette that the font flags as usable with a dark background.
    /// </summary>
    public static ColorPalette Dark => new(null, ColorPaletteTypes.UsableWithDarkBackground);

    /// <summary>
    /// Gets the index of the palette, or <see langword="null"/> when the choice is not an index.
    /// </summary>
    public int? Index { get; }

    /// <summary>
    /// Gets the background type that the palette must suit, or <see cref="ColorPaletteTypes.None"/> when the choice
    /// is not <see cref="Light"/> or <see cref="Dark"/>.
    /// </summary>
    public ColorPaletteTypes PreferredType { get; }

    /// <summary>
    /// Compares two choices for equality.
    /// </summary>
    /// <param name="left">The choice on the left side of the operator.</param>
    /// <param name="right">The choice on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the choices are equal.</returns>
    public static bool operator ==(ColorPalette left, ColorPalette right) => left.Equals(right);

    /// <summary>
    /// Compares two choices for inequality.
    /// </summary>
    /// <param name="left">The choice on the left side of the operator.</param>
    /// <param name="right">The choice on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the choices are not equal.</returns>
    public static bool operator !=(ColorPalette left, ColorPalette right) => !left.Equals(right);

    /// <summary>
    /// Chooses the palette at an index.
    /// </summary>
    /// <param name="index">The zero-based index of the palette.</param>
    /// <returns>The choice.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    public static ColorPalette FromIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new(index, ColorPaletteTypes.None);
    }

    /// <inheritdoc/>
    public bool Equals(ColorPalette other) => this.Index == other.Index && this.PreferredType == other.PreferredType;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ColorPalette other && this.Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Index, this.PreferredType);

    /// <inheritdoc/>
    public override string ToString()
        => this.Index is int index ? $"ColorPalette({index})" : this.PreferredType switch
        {
            ColorPaletteTypes.UsableWithLightBackground => "ColorPalette(Light)",
            ColorPaletteTypes.UsableWithDarkBackground => "ColorPalette(Dark)",
            _ => "ColorPalette(Default)",
        };
}
