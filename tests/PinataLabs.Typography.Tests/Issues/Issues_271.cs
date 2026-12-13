// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tests.Issues;

/// <summary>
/// HarfBuzz shapes a font that has no 'name' or 'post' table. The fonts here are copies of a test font with those tables renamed.
/// </summary>
public class Issues_271
{
    [Test]
    [Arguments("name")]
    [Arguments("post")]
    public async Task FontWithoutTable_Shapes(string table)
    {
        Font font = new FontCollection().Add(WithTableRenamed(TestFonts.OpenSansFile, table)).CreateFont(12);

        FontRectangle size = TextMeasurer.MeasureSize("Hello", new TextOptions(font));

        await Assert.That(size.Width).IsGreaterThan(0);
    }

    [Test]
    public async Task FontWithoutNameTable_HasEmptyNames()
    {
        FontFamily family = new FontCollection().Add(WithTableRenamed(TestFonts.OpenSansFile, "name"), out FontDescription description);

        await Assert.That(family.Name).IsEqualTo(string.Empty);
        await Assert.That(description.FontNameInvariantCulture).IsEqualTo(string.Empty);
        await Assert.That(description.FontFamilyInvariantCulture).IsEqualTo(string.Empty);
        await Assert.That(description.FontSubFamilyNameInvariantCulture).IsEqualTo(string.Empty);
        await Assert.That(description.GetNameById(CultureInfo.InvariantCulture, KnownNameIds.UniqueFontID)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task FontWithoutNameTable_IsInTheCollectionUnderTheEmptyFamilyName()
    {
        FontCollection collection = new();
        collection.Add(WithTableRenamed(TestFonts.OpenSansFile, "name"));

        await Assert.That(collection.Families.Select(x => x.Name)).IsEquivalentTo([string.Empty]);
        await Assert.That(collection.TryGet(string.Empty, out _)).IsTrue();
    }

    private static MemoryStream WithTableRenamed(string source, string table)
    {
        byte[] data = File.ReadAllBytes(source);
        byte[] tag = Encoding.ASCII.GetBytes(table);
        int tableCount = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        for (int i = 0; i < tableCount; i++)
        {
            Span<byte> record = data.AsSpan(12 + (i * 16), 4);
            if (record.SequenceEqual(tag))
            {
                Encoding.ASCII.GetBytes("zzzz").CopyTo(record);
                return new MemoryStream(data);
            }
        }

        throw new InvalidOperationException($"{source} has no '{table}' table.");
    }
}
