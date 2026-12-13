// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.General.Kern;

namespace PinataLabs.Typography.Tests.Tables.General;

public class KerningTableTests
{
    [Test]
    public async Task ShouldReturnDefaultValueWhenTableCouldNotBeFound()
    {
        var writer = new BigEndianBinaryWriter();
        writer.WriteTrueTypeFileHeader();

        using (System.IO.MemoryStream stream = writer.GetStream())
        {
            var table = KerningTable.Load(new FontReader(stream));
            await Assert.That(table).IsNotNull();
        }
    }

    [Test]
    public async Task KernsByClassWithFormat2()
    {
        BigEndianBinaryWriter writer = new();
        writer.WriteUInt16(0);
        writer.WriteUInt16(1);
        WriteFormat2SubTable(writer);

        KerningTable table = KerningTable.Load(writer.GetReader());

        await Assert.That(Kern(table, 10, 20)).IsEqualTo(-30);
        await Assert.That(Kern(table, 11, 21)).IsEqualTo(-40);
        await Assert.That(Kern(table, 10, 21)).IsEqualTo(0);
        await Assert.That(Kern(table, 12, 20)).IsNull();
        await Assert.That(Kern(table, 10, 22)).IsNull();
    }

    [Test]
    public async Task SkipsSubTableOfUnknownFormat()
    {
        BigEndianBinaryWriter writer = new();
        writer.WriteUInt16(0);
        writer.WriteUInt16(2);

        writer.WriteUInt16(0);
        writer.WriteUInt16(10);
        writer.Write((byte)9);
        writer.Write((byte)1);
        writer.WriteUInt32(0xFFFFFFFF);

        writer.WriteUInt16(0);
        writer.WriteUInt16(20);
        writer.Write((byte)0);
        writer.Write((byte)1);
        writer.WriteUInt16(1);
        writer.WriteUInt16(6);
        writer.WriteUInt16(0);
        writer.WriteUInt16(0);
        writer.WriteUInt16(1);
        writer.WriteUInt16(2);
        writer.Write((short)-50);

        KerningTable table = KerningTable.Load(writer.GetReader());

        await Assert.That(Kern(table, 1, 2)).IsEqualTo(-50);
    }

    private static float? Kern(KerningTable table, ushort left, ushort right)
        => table.TryGetKerningOffset(left, right, out Vector2 offset) ? offset.X : null;

    // A horizontal subtable whose left glyphs 10 and 11 have rows 0 and 1, and whose right glyphs 20 and 21 have
    // columns 0 and 1, of the values -30, 0, 0 and -40.
    private static void WriteFormat2SubTable(BigEndianBinaryWriter writer)
    {
        writer.WriteUInt16(0);
        writer.WriteUInt16(38);
        writer.Write((byte)2);
        writer.Write((byte)1);

        writer.WriteUInt16(4);
        writer.WriteUInt16(14);
        writer.WriteUInt16(22);
        writer.WriteUInt16(30);

        writer.WriteUInt16(10);
        writer.WriteUInt16(2);
        writer.WriteUInt16(30);
        writer.WriteUInt16(34);

        writer.WriteUInt16(20);
        writer.WriteUInt16(2);
        writer.WriteUInt16(0);
        writer.WriteUInt16(2);

        writer.Write((short)-30);
        writer.Write((short)0);
        writer.Write((short)0);
        writer.Write((short)-40);
    }
}
