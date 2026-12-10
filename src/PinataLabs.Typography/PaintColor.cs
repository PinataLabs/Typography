// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// A color of a COLR version 1 paint, with the palette entry resolved. The renderer never sees a palette index.
/// </summary>
public readonly struct PaintColor : IEquatable<PaintColor>
{
    internal PaintColor(GlyphColor color, bool isForeground)
    {
        this.Color = color;
        this.IsForeground = isForeground;
    }

    /// <summary>
    /// Gets the color: the CPAL color of the palette that <see cref="TextOptions.ColorPalette"/> chooses, with the alpha of
    /// the paint multiplied in. When <see cref="IsForeground"/> is <see langword="true"/> the red, green and blue are 0
    /// and only the alpha counts.
    /// </summary>
    public GlyphColor Color { get; }

    /// <summary>
    /// Gets a value indicating whether the paint takes the text color, as the palette index 0xFFFF says. The renderer uses
    /// its own text color, and multiplies the alpha of that color by the alpha of <see cref="Color"/> divided by 255.
    /// </summary>
    public bool IsForeground { get; }

    /// <summary>
    /// Compares two <see cref="PaintColor"/> objects for equality.
    /// </summary>
    /// <param name="left">The <see cref="PaintColor"/> on the left side of the operand.</param>
    /// <param name="right">The <see cref="PaintColor"/> on the right side of the operand.</param>
    /// <returns>True if the left is equal to the <paramref name="right"/> parameter; otherwise, false.</returns>
    public static bool operator ==(PaintColor left, PaintColor right) => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="PaintColor"/> objects for inequality.
    /// </summary>
    /// <param name="left">The <see cref="PaintColor"/> on the left side of the operand.</param>
    /// <param name="right">The <see cref="PaintColor"/> on the right side of the operand.</param>
    /// <returns>True if the left is unequal to the <paramref name="right"/> parameter; otherwise, false.</returns>
    public static bool operator !=(PaintColor left, PaintColor right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(PaintColor other) => this.IsForeground == other.IsForeground && this.Color.Equals(other.Color);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PaintColor other && this.Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Color, this.IsForeground);
}
