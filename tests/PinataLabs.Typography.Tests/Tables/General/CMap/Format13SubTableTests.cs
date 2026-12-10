// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.General;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.General.CMap;

/// <summary>
/// A cmap subtable of format 13 maps each range of code points to one glyph, as a last resort font such as Adobe Blank
/// does. Format 12 has the same layout and maps a range to a range of glyphs.
/// </summary>
public class Format13SubTableTests
{
    [Test]
    [Arguments(0x0041, (ushort)5)]
    [Arguments(0x005A, (ushort)5)]
    [Arguments(0x1F600, (ushort)7)]
    [Arguments(0x10FFFF, (ushort)7)]
    public async Task EachCodePointOfARangeMapsToTheGlyphOfTheRange(int codePoint, ushort expected)
    {
        CMapTable table = CMapTable.Load(WriteCMap(format: 13));

        await Assert.That(table.TryGetGlyphId(new CodePoint(codePoint), null, out ushort glyphId, out _)).IsTrue();
        await Assert.That(glyphId).IsEqualTo(expected);
    }

    [Test]
    public async Task ACodePointOutsideTheRangesHasNoGlyph()
        => await Assert.That(CMapTable.Load(WriteCMap(format: 13)).TryGetGlyphId(new CodePoint(0x0030), null, out _, out _)).IsFalse();

    [Test]
    public async Task Format12MapsTheSameRangesToRangesOfGlyphs()
    {
        CMapTable table = CMapTable.Load(WriteCMap(format: 12));

        await Assert.That(table.TryGetGlyphId(new CodePoint(0x005A), null, out ushort glyphId, out _)).IsTrue();
        await Assert.That(glyphId).IsEqualTo((ushort)(5 + 0x5A - 0x41));
    }

    // A group of format 13 that maps to glyph 0 maps its characters to .notdef, so the font has no glyph for them.
    [Test]
    public async Task AvailableCodePointsAreThoseOfTheGroupsWithAGlyph()
    {
        CMapTable table = CMapTable.Load(WriteCMap(format: 13, (0x30, 0x32, 0), (0x41, 0x43, 5)));

        await Assert.That(table.GetAvailableCodePoints().Select(c => c.Value).ToArray()).IsEquivalentTo([0x41, 0x42, 0x43]);
    }

    // A cmap table with one (3,10) subtable of two groups: U+0041..U+005A from glyph 5, U+1F600..U+10FFFF from glyph 7.
    private static BigEndianBinaryReader WriteCMap(ushort format)
        => WriteCMap(format, (0x41, 0x5A, 5), (0x1F600, 0x10FFFF, 7));

    private static BigEndianBinaryReader WriteCMap(ushort format, params (uint Start, uint End, uint Glyph)[] groups)
    {
        BigEndianBinaryWriter writer = new();
        writer.WriteUInt16(0);
        writer.WriteUInt16(1);
        writer.WriteUInt16(3);
        writer.WriteUInt16(10);
        writer.WriteUInt32(12);

        writer.WriteUInt16(format);
        writer.WriteUInt16(0);
        writer.WriteUInt32((uint)(16 + (groups.Length * 12)));
        writer.WriteUInt32(0);
        writer.WriteUInt32((uint)groups.Length);
        foreach ((uint start, uint end, uint glyph) in groups)
        {
            writer.WriteUInt32(start);
            writer.WriteUInt32(end);
            writer.WriteUInt32(glyph);
        }

        return writer.GetReader();
    }
}
