// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// The coverage and class tables that list ranges of glyphs, and the digest that rules glyphs out.
/// </summary>
public class GlyphRangeTests
{
    /// <summary>
    /// Gets ranges in order, and ranges that break the order that the specification requires, as some fonts do.
    /// </summary>
    public static IEnumerable<Func<(ushort First, ushort Last, ushort Value)[]>> Ranges()
    {
        yield return () => [(0, 0, 0), (3, 9, 1), (10, 10, 8), (500, 1700, 9), (65000, 65535, 1210)];
        yield return () => [(500, 600, 0), (3, 9, 101), (40, 70, 108)];
        yield return () => [(3, 90, 0), (50, 200, 88), (60, 61, 239)];
        yield return () => [(20, 10, 0), (12, 14, 1), (30, 29, 4)];
        yield return () => [];
    }

    [Test]
    [MethodDataSource(nameof(Ranges))]
    public async Task TheFirstRangeWithTheGlyphGivesItsCoverageIndexAndClass((ushort First, ushort Last, ushort Value)[] ranges)
    {
        CoverageTable coverage = CoverageTable.TryLoad(Write(ranges), 0)!;
        ClassDefinitionTable classes = ClassDefinitionTable.TryLoad(Write(ranges), 0)!;
        GlyphSetDigest digest = default;
        coverage.AddTo(ref digest);

        List<int> wrong = [];
        for (int glyph = 0; glyph <= ushort.MaxValue; glyph++)
        {
            int index = -1;
            int glyphClass = 0;
            foreach ((ushort first, ushort last, ushort value) in ranges)
            {
                if (first <= glyph && glyph <= last)
                {
                    (index, glyphClass) = (value + glyph - first, value);
                    break;
                }
            }

            GlyphSetDigest one = default;
            one.Add((ushort)glyph);
            bool isRuledOut = !digest.MayContain((ushort)glyph) || !digest.MayIntersect(one);
            if (coverage.CoverageIndexOf((ushort)glyph) != index || classes.ClassIndexOf((ushort)glyph) != glyphClass || (index >= 0 && isRuledOut))
            {
                wrong.Add(glyph);
            }
        }

        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task TheDigestRulesOutAGlyphFarFromTheSet()
    {
        GlyphSetDigest digest = default;
        digest.AddRange(100, 120);

        await Assert.That(digest.MayContain(110)).IsTrue();
        await Assert.That(digest.MayContain(90)).IsFalse();
        await Assert.That(digest.MayContain(5000)).IsFalse();
    }

    // Format 2 of both tables has the same layout.
    private static BigEndianBinaryReader Write((ushort First, ushort Last, ushort Value)[] ranges)
    {
        BigEndianBinaryWriter writer = new();
        writer.WriteUInt16(2);
        writer.WriteUInt16((ushort)ranges.Length);
        foreach ((ushort first, ushort last, ushort value) in ranges)
        {
            writer.WriteUInt16(first);
            writer.WriteUInt16(last);
            writer.WriteUInt16(value);
        }

        return writer.GetReader();
    }
}
