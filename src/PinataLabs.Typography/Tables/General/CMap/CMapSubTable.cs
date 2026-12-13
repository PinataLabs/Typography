// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

internal abstract class CMapSubTable
{
    public CMapSubTable()
    {
    }

    public CMapSubTable(PlatformIDs platform, ushort encoding, ushort format)
    {
        this.Platform = platform;
        this.Encoding = encoding;
        this.Format = format;
    }

    public ushort Format { get; }

    public PlatformIDs Platform { get; }

    public ushort Encoding { get; }

    public abstract bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId);

    public abstract IEnumerable<int> GetAvailableCodePoints();

    // HarfBuzz's hb_bsearch_impl, which gives the first entry that it meets that matches, or -1.
    protected static int BinarySearch<T>(T[] items, int key, Func<T, int, int> compare)
    {
        int min = 0;
        int max = items.Length - 1;
        while (min <= max)
        {
            int mid = (int)(((uint)min + (uint)max) / 2);
            int c = compare(items[mid], key);
            if (c < 0)
            {
                max = mid - 1;
            }
            else if (c > 0)
            {
                min = mid + 1;
            }
            else
            {
                return mid;
            }
        }

        return -1;
    }
}
