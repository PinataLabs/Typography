// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// The result of hit testing laid-out text, as <see cref="LaidOutText.HitTest(System.Numerics.Vector2)"/> gives it: the
/// grapheme nearest to a point, and the side of it that the point is on. Pass <see cref="StringIndex"/> and
/// <see cref="IsTrailing"/> straight to <see cref="LaidOutText.GetCaretPosition(int, bool)"/> to place a caret at the point.
/// </summary>
public readonly struct TextHit : IEquatable<TextHit>
{
    internal TextHit(int stringIndex, bool isTrailing, bool isInside, int lineIndex)
    {
        this.StringIndex = stringIndex;
        this.IsTrailing = isTrailing;
        this.IsInside = isInside;
        this.LineIndex = lineIndex;
    }

    /// <summary>
    /// Gets the UTF-16 index of the first character of the grapheme that was hit. For a point on the empty line after a hard
    /// line break at the end of the text, which holds no grapheme, it is <see cref="LaidOutText.TextLength"/>.
    /// </summary>
    public int StringIndex { get; }

    /// <summary>
    /// Gets a value indicating whether the point is on the trailing half of the grapheme, which is past its middle in its
    /// reading direction: its right half in left-to-right text, and its left half in right-to-left text.
    /// </summary>
    public bool IsTrailing { get; }

    /// <summary>
    /// Gets a value indicating whether the point is inside a line box, and inside the extent of the line along it or the box
    /// of the grapheme that was hit, which is past that extent for white space that a soft break keeps. A point in a gap
    /// between two boxes of the line is inside, and hits the nearest one. It is <see langword="false"/> when the point had
    /// to be moved to the nearest line, or past either end of the line, and for a point on a line that holds no grapheme
    /// with a width, such as an empty line.
    /// </summary>
    public bool IsInside { get; }

    /// <summary>
    /// Gets the index of the line that was hit, which is its index in <see cref="LaidOutText.Lines"/>. For a point on the
    /// empty line after a hard line break at the end of the text it is the length of <see cref="LaidOutText.Lines"/>, as
    /// <see cref="CaretPosition.LineIndex"/> is for the caret there.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>
    /// Compares two <see cref="TextHit"/> values for equality.
    /// </summary>
    /// <param name="left">The value on the left side of the operator.</param>
    /// <param name="right">The value on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the two values are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(TextHit left, TextHit right) => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="TextHit"/> values for inequality.
    /// </summary>
    /// <param name="left">The value on the left side of the operator.</param>
    /// <param name="right">The value on the right side of the operator.</param>
    /// <returns><see langword="true"/> if the two values are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(TextHit left, TextHit right) => !left.Equals(right);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextHit other && this.Equals(other);

    /// <inheritdoc/>
    public bool Equals(TextHit other)
        => this.StringIndex == other.StringIndex
        && this.IsTrailing == other.IsTrailing
        && this.IsInside == other.IsInside
        && this.LineIndex == other.LineIndex;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.StringIndex, this.IsTrailing, this.IsInside, this.LineIndex);

    /// <inheritdoc/>
    public override string ToString()
        => FormattableString.Invariant(
            $"StringIndex: {this.StringIndex}, IsTrailing: {this.IsTrailing}, IsInside: {this.IsInside}, LineIndex: {this.LineIndex}.");
}
