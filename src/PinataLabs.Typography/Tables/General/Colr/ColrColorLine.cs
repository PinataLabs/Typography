// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Reads the <c>ColorLine</c> or <c>VarColorLine</c> of a gradient and normalises it: the stops are sorted by offset, which
/// keeps the order of the font for equal offsets, and the first offset becomes 0 and the last 1. A gradient moves its
/// geometry to the offsets that the first and the last stop had, which <see cref="Start"/> and <see cref="End"/> give.
/// </summary>
/// <remarks>
/// The buffers grow to the largest line that was read and are reused, so a traversal allocates for the stops once.
/// </remarks>
internal sealed class ColrColorLine
{
    // uint8 extend, uint16 numStops.
    private const int HeaderSize = 3;

    // F2Dot14 stopOffset, uint16 paletteIndex, F2Dot14 alpha, and for a VarColorLine the uint32 varIndexBase.
    private const int StopSize = 6;
    private const int VarStopSize = 10;

    // The width of the color line when all its stops have one offset: a step that a renderer cannot see apart from a jump.
    private const float StepWidth = 1f / 16384f;

    private ColrColorStop[] stops = [];
    private ColrColorStop[] scratch = [];
    private ulong[] keys = [];
    private int count;

    /// <summary>
    /// Gets the stops of the line, from offset 0 to offset 1.
    /// </summary>
    public ReadOnlySpan<ColrColorStop> Stops => this.stops.AsSpan(0, this.count);

    /// <summary>
    /// Gets how the gradient continues outside the stops.
    /// </summary>
    public GradientExtend Extend { get; private set; }

    /// <summary>
    /// Gets the offset that the first stop had in the font, which is where the geometry of the gradient has offset 0 of the line.
    /// </summary>
    public float Start { get; private set; }

    /// <summary>
    /// Gets the offset that the last stop had in the font, which is where the geometry of the gradient has offset 1 of the line.
    /// </summary>
    public float End { get; private set; }

    /// <summary>
    /// Reads the number of stops of a color line, which a caller can charge before it reads them.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the color line in the table.</param>
    /// <param name="count">The number of stops.</param>
    /// <returns><see langword="false"/> if the header of the line is not in the table.</returns>
    public static bool TryGetStopCount(ReadOnlySpan<byte> data, long position, out int count)
    {
        count = 0;
        if (!ColrBytes.Fits(data, position, 1, HeaderSize))
        {
            return false;
        }

        count = ColrBytes.UInt16(data, (int)position + 1);
        return true;
    }

    /// <summary>
    /// Reads a color line.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the color line in the table.</param>
    /// <param name="isVariable">Whether the line is a <c>VarColorLine</c>, which has the deltas of the instance in its stops.</param>
    /// <param name="variation">The deltas of the instance, which the stops of a <c>VarColorLine</c> take.</param>
    /// <returns><see langword="false"/> if the line is not in the table.</returns>
    public bool TryRead(ReadOnlySpan<byte> data, long position, bool isVariable, ColrVariation variation)
    {
        this.count = 0;
        if (!ColrBytes.Fits(data, position, 1, HeaderSize))
        {
            return false;
        }

        int start = (int)position;
        int stopSize = isVariable ? VarStopSize : StopSize;
        int numStops = ColrBytes.UInt16(data, start + 1);
        if (!ColrBytes.Fits(data, start + HeaderSize, numStops, stopSize))
        {
            return false;
        }

        // An extend value that the chapter does not define pads, as the value 0 does.
        this.Extend = data[start] is 1 or 2 ? (GradientExtend)data[start] : GradientExtend.Pad;
        if (this.stops.Length < numStops)
        {
            this.stops = new ColrColorStop[numStops];
        }

        bool isSorted = true;
        for (int i = 0; i < numStops; i++)
        {
            int stop = start + HeaderSize + (i * stopSize);

            // A stop of a VarColorLine has the delta of its offset and then the delta of its alpha, from its own varIndexBase.
            uint varIndexBase = isVariable ? ColrBytes.UInt32(data, stop + 6) : ColrVariation.NoVariation;
            var color = new ColrColor(ColrBytes.UInt16(data, stop + 2), variation.F2Dot14(data, stop + 4, varIndexBase, 1));
            this.stops[i] = new ColrColorStop(variation.F2Dot14(data, stop, varIndexBase, 0), color);
            isSorted &= i == 0 || this.stops[i - 1].Offset <= this.stops[i].Offset;
        }

        this.count = numStops;
        if (numStops > 1)
        {
            if (!isSorted)
            {
                this.SortStops();
            }

            this.Normalize();
        }

        return true;
    }

    // The key of a stop is its offset above its position in the font, as one number: the offset as a float whose bits sort as the
    // float does, then the position. Sorting the keys keeps the order of the font for equal offsets without a comparison. The
    // offset of a varied stop is not a multiple of 1/16384, so it is not an integer here.
    private void SortStops()
    {
        if (this.keys.Length < this.count)
        {
            this.keys = new ulong[this.stops.Length];
        }

        for (int i = 0; i < this.count; i++)
        {
            // Adding 0 turns a negative zero into zero, which the bits would sort before zero.
            uint bits = (uint)BitConverter.SingleToInt32Bits(this.stops[i].Offset + 0f);
            bits = (bits & 0x80000000) != 0 ? ~bits : bits | 0x80000000;
            this.keys[i] = ((ulong)bits << 32) | (uint)i;
        }

        Array.Sort(this.keys, 0, this.count);
        if (this.scratch.Length < this.count)
        {
            this.scratch = new ColrColorStop[this.stops.Length];
        }

        for (int i = 0; i < this.count; i++)
        {
            this.scratch[i] = this.stops[(int)(this.keys[i] & 0xFFFFFFFF)];
        }

        (this.stops, this.scratch) = (this.scratch, this.stops);
    }

    private void Normalize()
    {
        float first = this.stops[0].Offset;
        float last = this.stops[this.count - 1].Offset;
        this.Start = first;
        if (last <= first)
        {
            // All stops at one offset: the color jumps from the first stop to the last. Giving the line a width that the
            // F2Dot14 offsets cannot have keeps the jump where it is.
            this.End = first + StepWidth;
            for (int i = 0; i < this.count; i++)
            {
                this.stops[i] = this.stops[i] with { Offset = i == 0 ? 0 : 1 };
            }

            return;
        }

        this.End = last;
        float width = last - first;
        for (int i = 0; i < this.count; i++)
        {
            this.stops[i] = this.stops[i] with { Offset = (this.stops[i].Offset - first) / width };
        }
    }
}
