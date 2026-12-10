// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// A stop of the color line of a COLR version 1 gradient.
/// </summary>
public readonly struct ColorStop : IEquatable<ColorStop>
{
    internal ColorStop(float offset, PaintColor color)
    {
        this.Offset = offset;
        this.Color = color;
    }

    /// <summary>
    /// Gets the place of the stop on the color line, from 0 for the first stop to 1 for the last. The stops of one gradient
    /// are in order of their offsets.
    /// </summary>
    public float Offset { get; }

    /// <summary>
    /// Gets the color of the stop.
    /// </summary>
    public PaintColor Color { get; }

    /// <summary>
    /// Compares two <see cref="ColorStop"/> objects for equality.
    /// </summary>
    /// <param name="left">The <see cref="ColorStop"/> on the left side of the operand.</param>
    /// <param name="right">The <see cref="ColorStop"/> on the right side of the operand.</param>
    /// <returns>True if the left is equal to the <paramref name="right"/> parameter; otherwise, false.</returns>
    public static bool operator ==(ColorStop left, ColorStop right) => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="ColorStop"/> objects for inequality.
    /// </summary>
    /// <param name="left">The <see cref="ColorStop"/> on the left side of the operand.</param>
    /// <param name="right">The <see cref="ColorStop"/> on the right side of the operand.</param>
    /// <returns>True if the left is unequal to the <paramref name="right"/> parameter; otherwise, false.</returns>
    public static bool operator !=(ColorStop left, ColorStop right) => !left.Equals(right);

    /// <inheritdoc/>
#pragma warning disable S1244 // Value equality must be exact to agree with GetHashCode.
    public bool Equals(ColorStop other) => this.Offset.Equals(other.Offset) && this.Color.Equals(other.Color);
#pragma warning restore S1244

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ColorStop other && this.Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Offset, this.Color);
}
