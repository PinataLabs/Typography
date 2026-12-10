// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// A stretch of text between two word boundaries, which <see cref="WordBreakEnumerator"/> returns.
/// </summary>
/// <remarks>
/// The range is in UTF-16 code units, so <c>text.Slice(segment.Start, segment.Length)</c> is the segment.
/// </remarks>
[DebuggerDisplay("{Start}+{Length} {Kind}")]
public readonly struct WordSegment
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WordSegment"/> struct.
    /// </summary>
    /// <param name="start">The index of the first code unit of the segment.</param>
    /// <param name="length">The number of code units in the segment.</param>
    /// <param name="kind">What the segment is.</param>
    internal WordSegment(int start, int length, WordBreakKind kind)
    {
        this.Start = start;
        this.Length = length;
        this.Kind = kind;
    }

    /// <summary>
    /// Gets the index of the first code unit of the segment, in the text.
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// Gets the number of code units in the segment.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets what the segment is. <see cref="WordBreakKind.None"/> is a segment that is not a word.
    /// </summary>
    public WordBreakKind Kind { get; }
}
