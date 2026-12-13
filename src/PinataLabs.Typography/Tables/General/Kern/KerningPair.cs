// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Tables.General.Kern;

internal readonly struct KerningPair : IComparable<KerningPair>
{
    internal KerningPair(ushort left, ushort right, short offset)
    {
        this.Left = left;
        this.Right = right;
        this.Offset = offset;
        this.Key = CalculateKey(left, right);
    }

    public uint Key { get; }

    public ushort Left { get; }

    public ushort Right { get; }

    public short Offset { get; }

    public static uint CalculateKey(ushort left, ushort right)
    {
        uint value = (uint)(left << 16);
        return value + right;
    }

    public int CompareTo(KerningPair other)
        => this.Key.CompareTo(other.Key);
}
