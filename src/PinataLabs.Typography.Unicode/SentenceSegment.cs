// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// A stretch of text between two sentence boundaries, which <see cref="SentenceBreakEnumerator"/> returns.
/// It includes the closing punctuation, the spaces and the line terminator that follow the sentence.
/// </summary>
/// <remarks>
/// The range is in UTF-16 code units, so <c>text.Slice(segment.Start, segment.Length)</c> is the segment.
/// </remarks>
[DebuggerDisplay("{Start}+{Length}")]
public readonly struct SentenceSegment
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SentenceSegment"/> struct.
    /// </summary>
    /// <param name="start">The index of the first code unit of the segment.</param>
    /// <param name="length">The number of code units in the segment.</param>
    internal SentenceSegment(int start, int length)
    {
        this.Start = start;
        this.Length = length;
    }

    /// <summary>
    /// Gets the index of the first code unit of the segment, in the text.
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// Gets the number of code units in the segment.
    /// </summary>
    public int Length { get; }
}
