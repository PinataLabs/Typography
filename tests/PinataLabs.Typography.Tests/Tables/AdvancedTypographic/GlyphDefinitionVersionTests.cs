// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Tests.Tables.Variations;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A GDEF header with a version or length that HarfBuzz 15.0.0 does not expect still loads (issue #324). Each test patches
/// the GDEF of a real font and shapes it as the font that HarfBuzz shapes the same: a major version other than 1, or a
/// table shorter than the header of its version, gives no GDEF, minor version 1 reads the fields of version 1.0, and a
/// minor version above 3 reads the five 32-bit offsets of version 1.4 (issue #326).
/// </summary>
public class GlyphDefinitionVersionTests
{
    // LookupFlags.ttf has a GDEF of version 1.2, and its mark-to-mark case uses both the glyph classes and a mark filtering set.
    private const string LookupFlags = "LookupFlags.ttf";

    private const string MarkToMarkPastFilteredMark = "";

    private const string SourceSans = "SourceSans3/SourceSans3VF-Upright.otf";

    [Test]
    public async Task MinorVersion1ReadsTheFieldsOfVersion10()
    {
        string patched = Shape(PatchVersion(LookupFlags, major: 1, minor: 1), MarkToMarkPastFilteredMark);
        string version10 = Shape(PatchVersion(LookupFlags, major: 1, minor: 0), MarkToMarkPastFilteredMark);

        await Assert.That(patched).IsEqualTo(version10);
        await Assert.That(patched).IsNotEqualTo(Shape(VariationFontBytes.Read(LookupFlags), MarkToMarkPastFilteredMark));
    }

    // The five 32-bit offsets of version 1.4 take the bytes of the GlyphClassDef, and point outside the table.
    [Test]
    public async Task MinorVersion4ReadsTheOffsetsOfVersion14()
    {
        string patched = Shape(PatchVersion(LookupFlags, major: 1, minor: 4), MarkToMarkPastFilteredMark);

        await Assert.That(patched).IsEqualTo(Shape(WithoutGdef(LookupFlags), MarkToMarkPastFilteredMark));
        await Assert.That(patched).IsNotEqualTo(Shape(VariationFontBytes.Read(LookupFlags), MarkToMarkPastFilteredMark));
    }

    [Test]
    public async Task MajorVersion2GivesNoGdef()
    {
        string patched = Shape(PatchVersion(LookupFlags, major: 2, minor: 2), MarkToMarkPastFilteredMark);

        await Assert.That(patched).IsEqualTo(Shape(WithoutGdef(LookupFlags), MarkToMarkPastFilteredMark));
        await Assert.That(patched).IsNotEqualTo(Shape(VariationFontBytes.Read(LookupFlags), MarkToMarkPastFilteredMark));
    }

    [Test]
    [Arguments(10u)]
    [Arguments(13u)]
    public async Task ATableShorterThanItsHeaderGivesNoGdef(uint length)
    {
        byte[] font = VariationFontBytes.Read(LookupFlags);
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(GdefRecord(font) + 12), length);

        await Assert.That(Shape(font, MarkToMarkPastFilteredMark)).IsEqualTo(Shape(WithoutGdef(LookupFlags), MarkToMarkPastFilteredMark));
    }

    private static byte[] PatchVersion(string path, ushort major, ushort minor)
    {
        byte[] font = VariationFontBytes.Read(path);
        Span<byte> gdef = VariationFontBytes.Table(font, "GDEF");
        BinaryPrimitives.WriteUInt16BigEndian(gdef, major);
        BinaryPrimitives.WriteUInt16BigEndian(gdef.Slice(2), minor);
        return font;
    }

    // The tag GDEX sorts between GDEF and GPOS, so the table directory stays sorted.
    private static byte[] WithoutGdef(string path)
    {
        byte[] font = VariationFontBytes.Read(path);
        Encoding.ASCII.GetBytes("GDEX").CopyTo(font, GdefRecord(font));
        return font;
    }

    private static int GdefRecord(byte[] font)
    {
        int tables = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        return Enumerable.Range(0, tables).Select(i => 12 + (16 * i)).Single(r => Encoding.ASCII.GetString(font, r, 4) == "GDEF");
    }

    private static string Shape(byte[] font, string text)
    {
        FontFamily family = VariationFontBytes.Load(font);
        Font sized = family.CreateFont(72 * family.CreateFont(1).FontMetrics.UnitsPerEm);
        return string.Join(' ', GposVariationReference.Shape(sized, text).Select(g => $"{g.Id}@{g.X},{g.Y}+{g.Advance}"));
    }
}
