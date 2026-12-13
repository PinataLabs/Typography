// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Tables.General.CMap;

/// <summary>
/// Maps code points to the private use area of a legacy Simplified Arabic or Traditional Arabic symbol font, with the
/// encodings of HarfBuzz.
/// </summary>
internal static partial class ArabicPuaTable
{
    /// <summary>
    /// Gets the PUA code point of a code point in the Simplified Arabic encoding.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The PUA code point, or 0 when the encoding has none.</returns>
    public static int GetSimplified(int codePoint) => Find(SimplifiedUnicode, SimplifiedPua, codePoint);

    /// <summary>
    /// Gets the PUA code point of a code point in the Traditional Arabic encoding.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The PUA code point, or 0 when the encoding has none.</returns>
    public static int GetTraditional(int codePoint) => Find(TraditionalUnicode, TraditionalPua, codePoint);

    /// <summary>
    /// Gets the code points that the Simplified Arabic encoding maps.
    /// </summary>
    /// <returns>The code points.</returns>
    public static int[] GetSimplifiedCodePoints() => ToArray(SimplifiedUnicode);

    /// <summary>
    /// Gets the code points that the Traditional Arabic encoding maps.
    /// </summary>
    /// <returns>The code points.</returns>
    public static int[] GetTraditionalCodePoints() => ToArray(TraditionalUnicode);

    private static int Find(ReadOnlySpan<ushort> unicode, ReadOnlySpan<ushort> pua, int codePoint)
    {
        if (codePoint > ushort.MaxValue)
        {
            return 0;
        }

        int index = unicode.BinarySearch((ushort)codePoint);
        return index >= 0 ? pua[index] : 0;
    }

    private static int[] ToArray(ReadOnlySpan<ushort> values)
    {
        int[] result = new int[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            result[i] = values[i];
        }

        return result;
    }
}
