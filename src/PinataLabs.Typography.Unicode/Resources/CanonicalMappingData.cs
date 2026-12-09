// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;

namespace PinataLabs.Typography.Unicode.Resources;

/// <summary>
/// The canonical decompositions and compositions of UnicodeData.txt.
/// </summary>
internal static partial class CanonicalMappingData
{
    private static readonly uint[] DecomposedValues;
    private static readonly uint[] DecomposedPartValues;
    private static readonly ulong[] ComposablePairValues;
    private static readonly uint[] ComposedValues;

    static CanonicalMappingData()
    {
        using BinaryReader reader = Deflated.OpenReader(DeflatedData);

        DecomposedValues = ReadUInt32s(reader);
        DecomposedPartValues = ReadUInt32s(reader);

        ComposablePairValues = new ulong[reader.ReadInt32()];
        for (int i = 0; i < ComposablePairValues.Length; i++)
        {
            ComposablePairValues[i] = reader.ReadUInt64();
        }

        ComposedValues = ReadUInt32s(reader);
    }

    /// <summary>Gets the characters that have a canonical decomposition, in ascending order.</summary>
    public static ReadOnlySpan<uint> Decomposed => DecomposedValues;

    /// <summary>
    /// Gets the two parts of each character of <see cref="Decomposed"/>. The second part is 0 when the decomposition
    /// has one character.
    /// </summary>
    public static ReadOnlySpan<uint> DecomposedParts => DecomposedPartValues;

    /// <summary>
    /// Gets the pairs that compose, as the first character shifted left by 32 bits or the second, in ascending order.
    /// </summary>
    public static ReadOnlySpan<ulong> ComposablePairs => ComposablePairValues;

    /// <summary>Gets the character that each pair of <see cref="ComposablePairs"/> composes to, with its flag.</summary>
    public static ReadOnlySpan<uint> Composed => ComposedValues;

    private static uint[] ReadUInt32s(BinaryReader reader)
    {
        uint[] values = new uint[reader.ReadInt32()];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = reader.ReadUInt32();
        }

        return values;
    }
}
