// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tests.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Tests.Tables.Variations;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A damaged offset or count in a subtable of GDEF leaves that subtable empty, as HarfBuzz does when a subtable fails to
/// sanitize, and the font still loads and shapes (issue #309). Each test patches the GDEF table of a real font: an offset
/// that points just past the end of the table, where the bytes of another table follow, or a count that runs past the end
/// of the font file.
/// </summary>
public class GlyphDefinitionDamageTests
{
    private const string Myanmar = "NotoSansMyanmar/NotoSansMyanmar-Regular.ttf";

    private const string MyanmarText = "မြန်မာ";

    // The GDEF of Devanagari has an AttachList, and the GDEF of Myanmar has a MarkGlyphSetsDef.
    private const string Devanagari = "NotoSansDevanagari-Regular.ttf";

    private const string DevanagariText = "हिन्दी";

    private const int GlyphClassDefOffset = 4;

    private const int AttachListOffset = 6;

    private const int MarkAttachClassDefOffset = 10;

    private const int MarkGlyphSetsDefOffset = 12;

    [Test]
    [Arguments(Damage.Offset)]
    [Arguments(Damage.Count)]
    public async Task ADamagedGlyphClassDefIsEmpty(Damage damage)
    {
        byte[] font = Patch(Myanmar, GlyphClassDefOffset, damage, countPosition: 2);

        await Assert.That(ReadGdef(font).GlyphClassDefinition).IsNull();
        await AssertShapes(font, MyanmarText);
    }

    [Test]
    [Arguments(Damage.Offset)]
    [Arguments(Damage.Count)]
    public async Task ADamagedAttachListIsEmpty(Damage damage)
    {
        byte[] font = Patch(Devanagari, AttachListOffset, damage, countPosition: 2);

        await Assert.That(ReadGdef(font).AttachmentListTable).IsNull();
        await AssertShapes(font, DevanagariText);
    }

    [Test]
    [Arguments(Damage.Offset)]
    [Arguments(Damage.Count)]
    public async Task ADamagedMarkAttachClassDefIsEmpty(Damage damage)
    {
        byte[] font = Patch(Myanmar, MarkAttachClassDefOffset, damage, countPosition: 2);

        await Assert.That(ReadGdef(font).MarkAttachmentClassDef).IsNull();
        await AssertShapes(font, MyanmarText);
    }

    [Test]
    [Arguments(Damage.Offset)]
    [Arguments(Damage.Count)]
    public async Task ADamagedMarkGlyphSetsDefIsEmpty(Damage damage)
    {
        byte[] font = Patch(Myanmar, MarkGlyphSetsDefOffset, damage, countPosition: 2);

        await Assert.That(ReadGdef(font).MarkGlyphSetsTable).IsNull();
        await AssertShapes(font, MyanmarText);
    }

    [Test]
    public async Task ADamagedMarkGlyphSetCoverageEmptiesOnlyItsSet()
    {
        byte[] font = VariationFontBytes.Read(Myanmar);
        MarkGlyphSetsTable intact = ReadGdef(font).MarkGlyphSetsTable!;
        ushort[] glyphs = Enumerable.Range(0, ushort.MaxValue + 1).Select(g => (ushort)g).ToArray();
        ushort[] firstSet = glyphs.Where(g => intact.Covers(0, g)).ToArray();
        ushort[] secondSet = glyphs.Where(g => intact.Covers(1, g)).ToArray();

        // HarfBuzz sets a coverage offset that fails to sanitize to null, and keeps the other sets.
        Span<byte> gdef = VariationFontBytes.Table(font, "GDEF");
        int sets = BinaryPrimitives.ReadUInt16BigEndian(gdef.Slice(MarkGlyphSetsDefOffset));
        BinaryPrimitives.WriteUInt32BigEndian(gdef.Slice(sets + 4), (uint)gdef.Length);
        MarkGlyphSetsTable damaged = ReadGdef(font).MarkGlyphSetsTable!;

        await Assert.That(firstSet).IsNotEmpty();
        await Assert.That(secondSet).IsNotEmpty();
        await Assert.That(glyphs.Where(g => damaged.Covers(0, g))).IsEmpty();
        await Assert.That(glyphs.Where(g => damaged.Covers(1, g))).IsEquivalentTo(secondSet);
    }

    // An offset just past the table points into the next table of the file, and a count of 0xFFFF runs past the end of the file.
    private static byte[] Patch(string path, int offsetPosition, Damage damage, int countPosition)
    {
        byte[] font = VariationFontBytes.Read(path);
        Span<byte> gdef = VariationFontBytes.Table(font, "GDEF");
        if (damage == Damage.Offset)
        {
            BinaryPrimitives.WriteUInt16BigEndian(gdef.Slice(offsetPosition), (ushort)gdef.Length);
        }
        else
        {
            int subtable = BinaryPrimitives.ReadUInt16BigEndian(gdef.Slice(offsetPosition));
            BinaryPrimitives.WriteUInt16BigEndian(gdef.Slice(subtable + countPosition), ushort.MaxValue);
        }

        return font;
    }

    private static async Task AssertShapes(byte[] font, string text)
    {
        GposVariationReference.ShapedGlyph[] glyphs = GposVariationReference.Shape(VariationFontBytes.Load(font).CreateFont(12), text);

        await Assert.That(glyphs).IsNotEmpty();
        await Assert.That(glyphs.Select(g => g.Id)).DoesNotContain(0);
    }

    private static GlyphDefinitionTable ReadGdef(byte[] font)
    {
        FontReader reader = new(new MemoryStream(font));
        return reader.TryGetTable<GlyphDefinitionTable>() ?? throw new InvalidOperationException("The font has no GDEF table.");
    }

    public enum Damage
    {
        Offset,
        Count
    }
}
