// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;

namespace PinataLabs.Typography;

/// <summary>
/// The place of a text caret in laid-out text, as <see cref="LaidOutText.GetCaretPosition(int, bool)"/> gives it. The caret
/// is the segment from <see cref="Start"/> to <see cref="End"/>, in pixels at <see cref="TextOptions.Dpi"/>, in the space
/// of <see cref="GlyphBounds.Bounds"/>. In a horizontal line it is vertical and spans the line box, and in a vertical line
/// it is horizontal and spans the column.
/// </summary>
public readonly struct CaretPosition : IEquatable<CaretPosition>
{
    internal CaretPosition(Vector2 start, Vector2 end, int lineIndex, bool isRightToLeft)
    {
        this.Start = start;
        this.End = end;
        this.LineIndex = lineIndex;
        this.IsRightToLeft = isRightToLeft;
    }

    /// <summary>
    /// Gets the first end of the caret segment: its top in a horizontal line, and its left in a vertical one.
    /// </summary>
    public Vector2 Start { get; }

    /// <summary>
    /// Gets the second end of the caret segment: its bottom in a horizontal line, and its right in a vertical one.
    /// </summary>
    public Vector2 End { get; }

    /// <summary>
    /// Gets the index of the line that the caret is on, which is its index in <see cref="LaidOutText.Lines"/>. The caret at
    /// the end of text that ends in a line break is on the empty line after the break, which <see cref="LaidOutText.Lines"/>
    /// does not hold, so its index is the length of <see cref="LaidOutText.Lines"/>.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>
    /// Gets a value indicating whether the grapheme that the caret belongs to reads from right to left, or from the end of
    /// the column to its start in a vertical line.
    /// </summary>
    public bool IsRightToLeft { get; }

    /// <summary>
    /// Compares two <see cref="CaretPosition"/> values for equality.
    /// </summary>
    /// <param name="left">The value on the left side of the operator.</param>
    /// <param name="right">The value on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the two values are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(CaretPosition left, CaretPosition right) => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="CaretPosition"/> values for inequality.
    /// </summary>
    /// <param name="left">The value on the left side of the operator.</param>
    /// <param name="right">The value on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the two values are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(CaretPosition left, CaretPosition right) => !left.Equals(right);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CaretPosition other && this.Equals(other);

    /// <inheritdoc/>
    public bool Equals(CaretPosition other)
        => this.Start.Equals(other.Start)
        && this.End.Equals(other.End)
        && this.LineIndex == other.LineIndex
        && this.IsRightToLeft == other.IsRightToLeft;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Start, this.End, this.LineIndex, this.IsRightToLeft);

    /// <inheritdoc/>
    public override string ToString()
        => FormattableString.Invariant(
            $"Start: {this.Start}, End: {this.End}, LineIndex: {this.LineIndex}, IsRightToLeft: {this.IsRightToLeft}.");
}
