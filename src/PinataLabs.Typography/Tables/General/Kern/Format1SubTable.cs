// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// A subtable of format 1, Apple's state table. Its state machine pushes glyphs on a stack and pops them to kern each by
/// a value of its kern actions, as HarfBuzz's <c>KerxSubTableFormat1</c> drives it.
/// </summary>
internal sealed class Format1SubTable : KerningSubTable
{
    // The classes that Apple defines before those of the font.
    private const int EndOfText = 0;
    private const int OutOfBounds = 1;

    // The flags of an entry. The rest of the bits is the byte offset of the kern actions from the start of the state table.
    private const int Push = 0x8000;
    private const int DontAdvance = 0x4000;
    private const int ActionOffset = 0x3FFF;

    private const int StackSize = 8;

    // A cross-stream value that takes the glyph out of the chain.
    private const int Detach = -0x8000;

    private readonly byte[] table;
    private readonly int machine;
    private readonly int rangeStart;
    private readonly int rangeEnd;
    private readonly int classCount;
    private readonly int classTable;
    private readonly int stateArray;
    private readonly int entryTable;
    private readonly int kernAction;

    private Format1SubTable(byte[] table, int machine, int rangeStart, int rangeEnd, KerningCoverage coverage)
        : base(coverage)
    {
        this.table = table;
        this.machine = machine;
        this.rangeStart = rangeStart;
        this.rangeEnd = rangeEnd;
        this.classCount = this.ReadUInt16(machine);
        this.classTable = machine + this.ReadUInt16(machine + 2);
        this.stateArray = this.ReadUInt16(machine + 4);
        this.entryTable = machine + this.ReadUInt16(machine + 6);
        this.kernAction = this.ReadUInt16(machine + 8);
    }

    /// <summary>
    /// Reads the subtable and checks its state machine as HarfBuzz sanitizes it.
    /// </summary>
    /// <param name="table">The kern table.</param>
    /// <param name="offset">The offset of the state table, after the header of the subtable.</param>
    /// <param name="rangeStart">The offset in the table where the data that HarfBuzz lets the subtable read starts.</param>
    /// <param name="rangeEnd">The offset in the table where that data ends.</param>
    /// <param name="coverage">The coverage of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its state machine is not within its data.</returns>
    public static Format1SubTable? Load(byte[] table, int offset, int rangeStart, int rangeEnd, KerningCoverage coverage)
    {
        // uint16 nClasses, Offset16 classTable, Offset16 stateArray, Offset16 entryTable from the start of the state
        // table, then Offset16 kernAction.
        if (offset + 10 > rangeEnd)
        {
            return null;
        }

        Format1SubTable subTable = new(table, offset, rangeStart, rangeEnd, coverage);
        return subTable.IsValid() ? subTable : null;
    }

    public override void Apply(ref KerningRun run)
    {
        int state = 0;
        int depth = 0;
        Span<int> stack = stackalloc int[StackSize];
        int budget = Math.Max(run.Count * 4096, 65536);
        for (int place = 0; ;)
        {
            int glyphClass = place < run.Count ? this.GetClass(run.GlyphId(place)) : EndOfText;
            int entry = this.GetEntry(state, glyphClass);
            int newState = this.ReadUInt16(entry);
            int flags = this.ReadUInt16(entry + 2);

            if ((flags & Push) != 0)
            {
                if (depth < StackSize)
                {
                    stack[depth++] = place;
                }
                else
                {
                    depth = 0;
                }
            }

            if ((flags & ActionOffset) != 0 && depth > 0)
            {
                depth = this.ApplyActions(ref run, stack, depth, flags & ActionOffset);
            }

            state = this.GetState(newState);
            if (place == run.Count)
            {
                break;
            }

            if ((flags & DontAdvance) == 0 || budget-- <= 0)
            {
                place++;
            }
        }
    }

    // Pops the glyphs and kerns each by the next value, until an odd value ends the list. Returns the depth of the stack
    // that is left: none when the values for the glyphs on the stack are not within the subtable.
    private int ApplyActions(ref KerningRun run, scoped Span<int> stack, int depth, int offset)
    {
        if (offset < this.kernAction)
        {
            return 0;
        }

        int actions = this.machine + this.kernAction + ((offset - this.kernAction) / 2 * 2);
        if (actions < this.rangeStart || actions + (depth * 2) > this.rangeEnd)
        {
            return 0;
        }

        bool last = false;
        while (!last && depth > 0)
        {
            int place = stack[--depth];
            int value = BinaryPrimitives.ReadInt16BigEndian(this.table.AsSpan(actions));
            actions += 2;
            if (place >= run.Count)
            {
                continue;
            }

            last = (value & 1) != 0;
            value &= ~1;
            if (!this.Coverage.CrossStream)
            {
                run.Move(place, value);
            }
            else if (value == Detach)
            {
                run.Detach(place);
            }
            else
            {
                run.MoveAcross(place, value);
            }
        }

        return depth;
    }

    private int GetClass(ushort glyphId)
    {
        int index = glyphId - this.ReadUInt16(this.classTable);
        return index >= 0 && index < this.ReadUInt16(this.classTable + 2) ? this.table[this.classTable + 4 + index] : OutOfBounds;
    }

    private int GetEntry(int state, int glyphClass)
    {
        if (glyphClass >= this.classCount)
        {
            glyphClass = OutOfBounds;
        }

        return this.entryTable + (this.table[this.machine + this.stateArray + (state * this.classCount) + glyphClass] * 4);
    }

    // A new state is the byte offset of its row from the start of the state table. A row before the state array is a
    // state below 0, which an Apple table may start in.
    private int GetState(int newState) => (newState - this.stateArray) / this.classCount;

    private int ReadUInt16(int offset) => BinaryPrimitives.ReadUInt16BigEndian(this.table.AsSpan(offset));

    private bool IsWithin(int offset, int length) => offset >= this.rangeStart && offset + length <= this.rangeEnd;

    // Checks, as HarfBuzz's StateTable::sanitize does, that the class table, every row of a state that an entry can go
    // to, and every entry of those rows are within the data of the subtable.
    private bool IsValid()
    {
        if (this.classCount < 4 || !this.IsWithin(this.classTable, 4) || !this.IsWithin(this.classTable + 4, this.ReadUInt16(this.classTable + 2)))
        {
            return false;
        }

        int states = this.machine + this.stateArray;
        int minState = 0;
        int maxState = 0;
        int entryCount = 0;
        int statePositive = 0;
        int stateNegative = 0;
        int entry = 0;
        while (minState < stateNegative || statePositive <= maxState)
        {
            if (minState < stateNegative)
            {
                int first = states + (minState * this.classCount);
                if (!this.IsWithin(first, -minState * this.classCount))
                {
                    return false;
                }

                for (int p = first; p < states; p++)
                {
                    entryCount = Math.Max(entryCount, this.table[p] + 1);
                }

                stateNegative = minState;
            }

            if (statePositive <= maxState)
            {
                int stop = states + ((maxState + 1) * this.classCount);
                if (!this.IsWithin(states, (maxState + 1) * this.classCount))
                {
                    return false;
                }

                for (int p = states + (statePositive * this.classCount); p < stop; p++)
                {
                    entryCount = Math.Max(entryCount, this.table[p] + 1);
                }

                statePositive = maxState + 1;
            }

            if (!this.IsWithin(this.entryTable, entryCount * 4))
            {
                return false;
            }

            for (; entry < entryCount; entry++)
            {
                int newState = this.GetState(this.ReadUInt16(this.entryTable + (entry * 4)));
                minState = Math.Min(minState, newState);
                maxState = Math.Max(maxState, newState);
            }
        }

        return true;
    }
}
