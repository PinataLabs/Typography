// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.General.Kern;

internal sealed class KerningTable : Table
{
    internal const string TableName = "kern";
    private readonly KerningSubTable[] kerningSubTable;

    public KerningTable(KerningSubTable[] kerningSubTable, bool hasCrossStream = false)
    {
        this.kerningSubTable = kerningSubTable;
        this.HasCrossStream = hasCrossStream;
    }

    public int Count => this.kerningSubTable.Length;

    /// <summary>
    /// Gets a value indicating whether a subtable kerns across the line. HarfBuzz then does not place marks on their
    /// base when GPOS does not position them.
    /// </summary>
    public bool HasCrossStream { get; }

    public static KerningTable Load(FontReader fontReader)
    {
        if (!fontReader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            // this table is optional.
            return new KerningTable([]);
        }

        using (binaryReader)
        {
            // Move to start of table.
            return Load(binaryReader);
        }
    }

    public static KerningTable Load(BigEndianBinaryReader reader)
        => Load(reader.ReadBytes((int)(reader.EndOfTable - reader.BaseStream.Position)));

    /// <summary>
    /// Reads the table as HarfBuzz sanitizes it: when the header, the length or the data of any subtable does not fit,
    /// the whole table is dropped. A subtable of a format that HarfBuzz does not know passes.
    /// </summary>
    /// <param name="table">The bytes of the table.</param>
    /// <returns>The table, with no subtables when it is dropped.</returns>
    public static KerningTable Load(byte[] table)
    {
        // An OpenType table has a uint16 version of 0 and a uint16 count of subtables. An Apple table, which HarfBuzz
        // also reads, has a 16.16 version of 1.0 and a uint32 count.
        if (table.Length < 4)
        {
            return new KerningTable([]);
        }

        ushort majorVersion = BinaryPrimitives.ReadUInt16BigEndian(table);
        bool apple = majorVersion == 1;
        if (majorVersion > 1 || (apple && table.Length < 8))
        {
            return new KerningTable([]);
        }

        uint subTableCount = apple ? BinaryPrimitives.ReadUInt32BigEndian(table.AsSpan(4)) : BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(2));
        long start = apple ? 8 : 4;
        int headerSize = apple ? 8 : 6;
        bool hasCrossStream = false;
        List<KerningSubTable> tables = [];
        for (uint i = 0; i < subTableCount; i++)
        {
            // OpenType subtable header: uint16 version, uint16 length, uint8 format, uint8 coverage.
            // Apple subtable header: uint32 length, uint8 coverage, uint8 format, uint16 tupleIndex.
            if (start + headerSize > table.Length)
            {
                return new KerningTable([]);
            }

            int offset = (int)start;
            ReadOnlySpan<byte> header = table.AsSpan(offset, headerSize);
            long length = apple ? BinaryPrimitives.ReadUInt32BigEndian(header) : BinaryPrimitives.ReadUInt16BigEndian(header[2..]);
            byte format = apple ? header[5] : header[4];
            byte coverageBits = apple ? header[4] : header[5];
            if (length < headerSize || start + length > table.Length)
            {
                return new KerningTable([]);
            }

            // As HarfBuzz does, the last subtable may read to the end of the table whatever its length says, since the
            // 16-bit length of a large OpenType format 0 subtable overflows.
            bool last = i == subTableCount - 1;
            int rangeStart = last ? 0 : offset;
            int end = last ? table.Length : (int)(start + length);
            KerningCoverage coverage = apple ? KerningCoverage.FromApple(coverageBits) : KerningCoverage.FromOpenType(coverageBits);
            hasCrossStream |= coverage.CrossStream;
            int data = offset + headerSize;
            KerningSubTable? subTable;
            switch (format)
            {
                case 0:
                    subTable = Format0SubTable.Load(table, data, end, coverage);
                    break;
                case 1:
                    subTable = Format1SubTable.Load(table, data, rangeStart, end, coverage);
                    break;
                case 2:
                    subTable = Format2SubTable.Load(table, offset, data, end, coverage);
                    break;
                case 3:
                    subTable = Format3SubTable.Load(table, data, end, coverage);
                    break;
                default:
                    start += length;
                    continue;
            }

            if (subTable is null)
            {
                return new KerningTable([]);
            }

            tables.Add(subTable);
            start += length;
        }

        return new KerningTable([.. tables], hasCrossStream);
    }

    /// <summary>
    /// Kerns the glyphs of the font as HarfBuzz does with a <c>kern</c> table. Only the shapers that
    /// <see cref="ShaperFactory.HasFallbackPositioning"/> names kern with it, and only text of a script that the
    /// GPOS table does not position or has no <c>kern</c> feature for. A pair is two glyphs with nothing but marks
    /// between them.
    /// </summary>
    /// <param name="fontMetrics">The font of the table.</param>
    /// <param name="collection">The glyphs of the text.</param>
    /// <param name="gpos">The GPOS table of the font, if it has one.</param>
    public void UpdatePositions(FontMetrics fontMetrics, GlyphPositioningCollection collection, GPosTable? gpos)
    {
        if (this.Count == 0)
        {
            return;
        }

        ShapingRunEnumerator runs = ShapingRunEnumerator.ByFont(collection);
        while (runs.MoveNext())
        {
            ScriptClass script = runs.Script;
            int start = runs.Start;
            int end = runs.End;
            Tag substitutionScript = fontMetrics.GetGSubTable().GetScriptTag(script);
            TextOptions options = runs.Options;
            if (collection.ShouldProcess(fontMetrics, start)
                && options.ResolvedFeatures.KerningMode != KerningMode.None
                && ShaperFactory.HasFallbackPositioning(script, substitutionScript)
                && !(gpos?.PositionsScript(script) == true && gpos.HasFeature(script, GPosTable.KernTag, options.Language, ShaperFactory.Create(script, substitutionScript, options).DisabledFeatureTags)))
            {
                // As in HarfBuzz, a run that is shaped in reverse is kerned in the order that it is shaped in.
                bool reversed = collection[start].IsShapedInReverse;
                if (reversed)
                {
                    collection.ReverseGlyphs(start, end - start);
                }

                this.KernRun(fontMetrics, collection, start, end);

                if (reversed)
                {
                    collection.ReverseGlyphs(start, end - start);
                }
            }
        }
    }

    // Kerns with each subtable in turn, as HarfBuzz's KerxTable::apply does. Each subtable sees the glyphs in the order
    // of the line, so a run that is shaped from right to left is reversed for it.
    private void KernRun(FontMetrics fontMetrics, GlyphPositioningCollection collection, int start, int end)
    {
        int count = end - start;
        using Buffer<int> buffer = new(count * 3);
        using Buffer<bool> chained = new(count);
        Span<int> order = buffer.GetSpan()[..count];
        Span<int> advances = buffer.GetSpan()[count..(count * 2)];
        Span<int> offsets = buffer.GetSpan()[(count * 2)..];
        bool backward = collection[start].ShapingDirection == TextDirection.RightToLeft;
        for (int i = 0; i < count; i++)
        {
            order[i] = backward ? end - 1 - i : start + i;
        }

        KerningRun run = new(fontMetrics, collection, start, order, advances, offsets, chained.GetSpan());
        foreach (KerningSubTable subTable in this.kerningSubTable)
        {
            if (!subTable.Coverage.Horizontal || subTable.Coverage.Variation)
            {
                continue;
            }

            if (subTable.Coverage.CrossStream && !run.IsChained)
            {
                run.Chain();
            }

            subTable.Apply(ref run);
        }

        run.PropagateCrossStream();
        if (run.Kerned)
        {
            MoveAttachedMarks(fontMetrics, collection, start, advances, offsets);
        }
    }

    /// <summary>
    /// Moves each GPOS mark as far as the kerning moved its base. HarfBuzz places a mark from its base after it kerns
    /// with this table, and the GPOS table of the library placed the mark before.
    /// </summary>
    private static void MoveAttachedMarks(FontMetrics fontMetrics, GlyphPositioningCollection collection, int start, Span<int> advances, Span<int> offsets)
    {
        // A glyph moves by the change to its offset and by the change to the advances before it on the line. Text
        // that runs backward starts at the end of the run, so there the advances after the glyph in the text count.
        int total = 0;
        foreach (int advance in advances)
        {
            total += advance;
        }

        // The advances become the sum of the advances before each glyph in the text.
        int sum = 0;
        for (int i = 0; i < advances.Length; i++)
        {
            int advance = advances[i];
            advances[i] = sum;
            sum += advance;
        }

        for (int i = 0; i < advances.Length; i++)
        {
            GlyphShapingData data = collection[start + i];
            int j = data.MarkAttachment - start;
            if (j < 0 || j >= i || !collection.ShouldProcess(fontMetrics, start + i))
            {
                continue;
            }

            // The base comes first in the text, so it has already moved when it is itself a mark.
            int dx = GetMove(collection, start, advances, offsets, total, j) - GetMove(collection, start, advances, offsets, total, i);
            if (dx != 0)
            {
                offsets[i] += dx;
                collection.Offset(fontMetrics, start + i, (short)dx, 0);
            }
        }
    }

    private static int GetMove(GlyphPositioningCollection collection, int start, Span<int> advancesBefore, Span<int> offsets, int total, int index)
    {
        if (collection[start + index].ShapingDirection == TextDirection.RightToLeft)
        {
            int advancesAfter = index + 1 < advancesBefore.Length ? total - advancesBefore[index + 1] : 0;
            return advancesAfter + offsets[index];
        }

        return advancesBefore[index] + offsets[index];
    }

    /// <summary>
    /// Gives the sum of the values that the subtables of pairs give the pair, as HarfBuzz's <c>get_h_kerning</c> reads
    /// the table: cross-stream subtables and variation subtables do not count.
    /// </summary>
    /// <param name="previous">The glyph on the left.</param>
    /// <param name="current">The glyph on the right.</param>
    /// <param name="result">The value along the line of horizontal and of vertical subtables.</param>
    /// <returns>Whether a subtable has the pair.</returns>
    public bool TryGetKerningOffset(ushort previous, ushort current, out Vector2 result)
    {
        result = Vector2.Zero;
        if (this.Count == 0 || previous == 0 || current == 0)
        {
            return false;
        }

        bool kerned = false;
        foreach (KerningSubTable sub in this.kerningSubTable)
        {
            if (sub is PairKerningSubTable pairs
                && !sub.Coverage.CrossStream
                && !sub.Coverage.Variation
                && pairs.TryGetOffset(previous, current, out short offset))
            {
                if (sub.Coverage.Horizontal)
                {
                    result.X += offset;
                }
                else
                {
                    result.Y += offset;
                }

                kerned = true;
            }
        }

        return kerned;
    }
}
