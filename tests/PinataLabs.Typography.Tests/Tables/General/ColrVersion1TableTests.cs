// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Fuzz;
using PinataLabs.Typography.Tables.General.Colr;
using static PinataLabs.Typography.Tests.WriterExtensions;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// The lookups of the COLR table: base glyphs by binary search, in version 0 and in the version 1 base glyph list, the
/// layer list and the clip list, and the tables that are too short for what their header says.
/// </summary>
public class ColrVersion1TableTests
{
    [Test]
    public async Task Version0RecordsAreFoundByGlyphWhereverTheyAre()
    {
        // The base glyphs are the even numbers from 2 to 1000, and glyph g has g / 2 layers that are its own glyph + 1000.
        List<ColrGlyphRecord> records = [];
        for (ushort glyph = 2; glyph <= 1000; glyph += 2)
        {
            ColrGlyphRecord record = new() { Glyph = glyph };
            for (int i = 0; i < glyph % 5; i++)
            {
                record.Layers.Add(new ColrLayerRecord { Glyph = (ushort)(glyph + 1000), Palette = (ushort)i });
            }

            records.Add(record);
        }

        BigEndianBinaryWriter writer = new();
        writer.WriteColrTable([.. records]);
        ColrTable table = ColrTable.Parse(writer.GetStream().ToArray())!;

        List<string> wrong = [];
        for (ushort glyph = 0; glyph < 1100; glyph++)
        {
            int expected = glyph is >= 2 and <= 1000 && glyph % 2 == 0 ? glyph % 5 : 0;
            Span<LayerRecord> layers = table.GetLayers(glyph);
            if (layers.Length != expected || (expected > 0 && layers[0].GlyphId != glyph + 1000))
            {
                wrong.Add($"{glyph}: {layers.Length}");
            }
        }

        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task ARecordWhoseLayersAreOutsideTheTableHasNoLayers()
    {
        // A base glyph record that names 5 layers from index 3, in a table of 4 layer records.
        byte[] bytes = Version0(baseGlyphs: [(7, 3, 5)], layers: 4);

        ColrTable table = ColrTable.Parse(bytes)!;

        await Assert.That(table.GetLayers(7).Length).IsEqualTo(0);
    }

    [Test]
    public async Task ATableShorterThanItsHeaderIsNull()
    {
        await Assert.That(ColrTable.Parse(new byte[13])).IsNull();
        await Assert.That(ColrTable.Parse(Array.Empty<byte>())).IsNull();
    }

    [Test]
    public async Task Version0RecordsThatEndAfterTheTableAreIgnored()
    {
        byte[] bytes = Version0(baseGlyphs: [(7, 0, 1)], layers: 1);

        ColrTable table = ColrTable.Parse(bytes.AsMemory(..^1))!;

        await Assert.That(table.GetLayers(7).Length).IsEqualTo(0);
    }

    [Test]
    public async Task ABaseGlyphIsFoundInTheBaseGlyphListByGlyph()
    {
        ColrTableBytes builder = new();
        List<ushort> glyphs = [];
        for (ushort glyph = 3; glyph < 600; glyph += 3)
        {
            glyphs.Add(glyph);
            builder.AddBaseGlyph(glyph, builder.AddSolid(glyph));
        }

        ColrTable table = ColrTable.Parse(builder.ToArray())!;

        await Assert.That(table.BaseGlyphPaintCount).IsEqualTo(glyphs.Count);
        List<string> wrong = [];
        for (int glyph = 0; glyph < 700; glyph++)
        {
            bool found = table.TryGetBasePaint((ushort)glyph, out int paint);
            if (found != glyphs.Contains((ushort)glyph) || (found && table.Data.Span[paint] != 2))
            {
                wrong.Add(glyph.ToString());
            }
        }

        await Assert.That(wrong).IsEmpty();
        await Assert.That(Enumerable.Range(0, glyphs.Count).Select(table.GetBaseGlyphAt).ToArray()).IsEquivalentTo(glyphs.ToArray());
    }

    [Test]
    public async Task ALayerIsFoundInTheLayerList()
    {
        ColrTableBytes builder = new();
        int first = builder.AddSolid(1);
        int second = builder.AddSolid(2);
        builder.AddLayer(first);
        builder.AddLayer(second);
        ColrTable table = ColrTable.Parse(builder.ToArray())!;

        await Assert.That(table.LayerPaintCount).IsEqualTo(2);
        await Assert.That(table.TryGetLayerPaint(1, out int paint)).IsTrue();
        await Assert.That(table.Data.Span[paint + 2]).IsEqualTo((byte)2);
        await Assert.That(table.TryGetLayerPaint(2, out _)).IsFalse();
        await Assert.That(table.TryGetLayerPaint(-1, out _)).IsFalse();
    }

    [Test]
    public async Task AClipBoxIsFoundByTheRangeOfGlyphsThatHasIt()
    {
        ColrTableBytes builder = new();
        builder.AddBaseGlyph(2, builder.AddSolid(0));
        builder.AddClip(2, 4, (1, 2, 3, 4));
        builder.AddVariableClip(10, 10, (-10, -20, 30, 40));
        builder.AddClip(20, 30, (5, 6, 7, 8));
        ColrTable table = ColrTable.Parse(builder.ToArray())!;

        (ushort Glyph, ColrClipBox? Box)[] expected =
        [
            (1, null), (2, new(1, 2, 3, 4)), (3, new(1, 2, 3, 4)), (4, new(1, 2, 3, 4)), (5, null), (9, null),
            (10, new(-10, -20, 30, 40)), (11, null), (19, null), (20, new(5, 6, 7, 8)), (25, new(5, 6, 7, 8)), (30, new(5, 6, 7, 8)), (31, null),
        ];

        List<string> wrong = [];
        foreach ((ushort glyph, ColrClipBox? box) in expected)
        {
            bool found = table.TryGetClipBox(glyph, out ColrClipBox actual);
            if (found != box.HasValue || (found && actual != box))
            {
                wrong.Add($"{glyph}: {found} {actual}");
            }
        }

        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task ATableWithoutVersion1ListsHasNoPaints()
    {
        ColrTable table = ColrTable.Parse(Version0(baseGlyphs: [(7, 0, 1)], layers: 1))!;

        await Assert.That(table.BaseGlyphPaintCount).IsEqualTo(0);
        await Assert.That(table.TryGetBasePaint(7, out _)).IsFalse();
        await Assert.That(table.TryGetClipBox(7, out _)).IsFalse();
        await Assert.That(table.GetLayers(7).Length).IsEqualTo(1);
    }

    [Test]
    public async Task AVersion1HeaderThatIsTruncatedKeepsTheVersion0Records()
    {
        // The header of version 0 and the version, with nothing of the fields that version 1 adds.
        byte[] bytes = Version0(baseGlyphs: [(7, 0, 1)], layers: 1);
        BinaryPrimitives.WriteUInt16BigEndian(bytes, 1);

        ColrTable table = ColrTable.Parse(bytes)!;

        await Assert.That(table.BaseGlyphPaintCount).IsEqualTo(0);
        await Assert.That(table.GetLayers(7).Length).IsEqualTo(1);
    }

    [Test]
    [Arguments(14, uint.MaxValue, false, true, true)]
    [Arguments(18, uint.MaxValue, true, false, true)]
    [Arguments(22, uint.MaxValue, true, true, false)]
    [Arguments(22, 0x01000000, true, true, false)]
    public async Task AListThatDoesNotFitIsTheOnlyListThatTheTableLacks(int field, uint offset, bool hasPaints, bool hasLayers, bool hasClips)
    {
        // A table of version 1 that has the three lists and a version 0 record, and then one offset that points past the end.
        ColrTableBytes builder = new();
        builder.AddBaseGlyph(2, builder.AddSolid(0));
        builder.AddLayer(builder.AddSolid(1));
        builder.AddClip(2, 2, (1, 2, 3, 4));
        byte[] bytes = builder.ToArray();
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(field), offset);

        ColrTable table = ColrTable.Parse(bytes)!;

        await Assert.That(table.BaseGlyphPaintCount > 0).IsEqualTo(hasPaints);
        await Assert.That(table.LayerPaintCount > 0).IsEqualTo(hasLayers);
        await Assert.That(table.TryGetClipBox(2, out _)).IsEqualTo(hasClips);
    }

    [Test]
    public async Task ACountThatDoesNotFitIsTheOnlyListThatTheTableLacks()
    {
        ColrTableBytes builder = new();
        builder.AddBaseGlyph(2, builder.AddSolid(0));
        builder.AddLayer(builder.AddSolid(1));
        byte[] bytes = builder.ToArray();

        // The list of base glyphs is the first thing after the header, and it claims a million records.
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(ColrTableBytes.HeaderSize), 1_000_000);

        ColrTable table = ColrTable.Parse(bytes)!;

        await Assert.That(table.BaseGlyphPaintCount).IsEqualTo(0);
        await Assert.That(table.LayerPaintCount).IsEqualTo(1);
    }

    [Test]
    public async Task ATableThatKeepsNoVersion1ListKeepsNoBytes()
    {
        byte[] version0 = Version0(baseGlyphs: [(7, 0, 1)], layers: 1);
        ColrTableBytes builder = new();
        builder.AddBaseGlyph(2, builder.AddSolid(0));
        byte[] version1 = builder.ToArray();
        BinaryPrimitives.WriteUInt32BigEndian(version1.AsSpan(ColrTableBytes.HeaderSize), 1_000_000);

        await Assert.That(ColrTable.Parse(version0)!.Data.Length).IsEqualTo(0);
        await Assert.That(ColrTable.Parse(version1)!.Data.Length).IsEqualTo(0);
        await Assert.That(ColrTable.Parse(version0)!.GetLayers(7).Length).IsEqualTo(1);
    }

    [Test]
    public async Task ATableWithAVersion1ListKeepsItsBytes()
    {
        ColrTableBytes builder = new();
        builder.AddBaseGlyph(2, builder.AddSolid(0));
        byte[] bytes = builder.ToArray();

        await Assert.That(ColrTable.Parse(bytes)!.Data.Length).IsEqualTo(bytes.Length);
    }

    [Test]
    public async Task Version0RecordsThatAreNotSortedAreFoundByGlyph()
    {
        // Glyph 9 has layer 2, glyph 3 has layer 0 and glyph 7 has layer 1, and layer i has the glyph i + 1.
        ColrTable table = ColrTable.Parse(Version0(baseGlyphs: [(9, 2, 1), (3, 0, 1), (7, 1, 1)], layers: 3))!;

        await Assert.That(table.GetLayers(3)[0].GlyphId).IsEqualTo((ushort)1);
        await Assert.That(table.GetLayers(7)[0].GlyphId).IsEqualTo((ushort)2);
        await Assert.That(table.GetLayers(9)[0].GlyphId).IsEqualTo((ushort)3);
        await Assert.That(table.GetLayers(5).Length).IsEqualTo(0);
    }

    [Test]
    public async Task OfTwoVersion0RecordsForOneGlyphTheFirstOneWins()
    {
        // A scan of the records finds the first, so the lookup does as well, in a table that is sorted and in one that is not.
        ColrTable sorted = ColrTable.Parse(Version0(baseGlyphs: [(2, 0, 1), (5, 1, 1), (5, 2, 1), (5, 0, 1), (8, 0, 1)], layers: 3))!;
        ColrTable unsorted = ColrTable.Parse(Version0(baseGlyphs: [(8, 0, 1), (5, 1, 1), (2, 0, 1), (5, 2, 1)], layers: 3))!;

        await Assert.That(sorted.GetLayers(5)[0].GlyphId).IsEqualTo((ushort)2);
        await Assert.That(unsorted.GetLayers(5)[0].GlyphId).IsEqualTo((ushort)2);
    }

    // A table of version 0 with a header of the 14 bytes of version 0, the base glyph records and then the layer records.
    private static byte[] Version0((ushort Glyph, ushort FirstLayer, ushort LayerCount)[] baseGlyphs, int layers)
    {
        List<byte> bytes = [];
        void UInt16(int value) => bytes.AddRange([(byte)(value >> 8), (byte)value]);
        void UInt32(int value)
        {
            UInt16(value >> 16);
            UInt16(value);
        }

        UInt16(0);
        UInt16(baseGlyphs.Length);
        UInt32(14);
        UInt32(14 + (6 * baseGlyphs.Length));
        UInt16(layers);
        foreach ((ushort glyph, ushort first, ushort count) in baseGlyphs)
        {
            UInt16(glyph);
            UInt16(first);
            UInt16(count);
        }

        for (int i = 0; i < layers; i++)
        {
            UInt16(i + 1);
            UInt16(i);
        }

        return [.. bytes];
    }
}
