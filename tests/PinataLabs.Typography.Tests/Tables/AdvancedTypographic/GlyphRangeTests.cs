// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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

        // Enough ranges for the tables to keep the values that they found.
        yield return () => [(0, 0, 0), (3, 9, 1), (10, 10, 8), (128, 130, 9), (256, 256, 12), (500, 1700, 13), (1800, 1900, 1214), (40000, 40010, 1315), (65000, 65535, 1326)];
        yield return () => [(500, 600, 0), (3, 9, 101), (40, 70, 108), (50, 200, 139), (20, 10, 7), (700, 701, 290), (690, 710, 292), (900, 900, 313), (1, 65535, 65535)];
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
            if (index >= 0 && isRuledOut)
            {
                wrong.Add(glyph);
            }

            for (int lookup = 0; lookup < 2; lookup++)
            {
                if (coverage.CoverageIndexOf((ushort)glyph) != index || classes.ClassIndexOf((ushort)glyph) != glyphClass)
                {
                    wrong.Add(glyph);
                }
            }
        }

        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task AGlyphArrayGivesTheSameIndexEachTime()
    {
        CoverageFormat1Table coverage = new([0, 5, 127, 128, 133, 261, 300, 40000, 65535]);

        int[] glyphs = [0, 128, 0, 5, 133, 261, 389, 5, 127, 255, 65535, 65407, 65535, 40000, 300];
        List<int> indices = [];
        foreach (int glyph in glyphs)
        {
            indices.Add(coverage.CoverageIndexOf((ushort)glyph));
            indices.Add(coverage.CoverageIndexOf((ushort)glyph));
        }

        int[] expected = [0, 0, 3, 3, 0, 0, 1, 1, 4, 4, 5, 5, -1, -1, 1, 1, 2, 2, -1, -1, 8, 8, -1, -1, 8, 8, 7, 7, 6, 6];
        await Assert.That(indices.SequenceEqual(expected)).IsTrue();
    }

    [Test]
    public async Task AHighIndexOfARepeatedGlyphDoesNotChangeAnotherGlyph()
    {
        ushort[] glyphs = new ushort[300_000];
        Array.Fill(glyphs, (ushort)5);
        CoverageFormat1Table coverage = new(glyphs);

        await Assert.That(coverage.CoverageIndexOf(5)).IsGreaterThan(131_071);
        await Assert.That(coverage.CoverageIndexOf(133)).IsEqualTo(-1);
    }

    [Test]
    public async Task ThreadsThatShareATableGetTheIndexOfTheirGlyph()
    {
        // The glyphs differ by 128, so they compete for one place.
        CoverageFormat1Table coverage = new([5, 133, 261, 389, 517, 645, 773, 901]);
        int wrong = 0;
        Parallel.For(0, 16, worker =>
        {
            for (int i = 0; i < 100_000; i++)
            {
                int place = (i + worker) % 10;
                if (coverage.CoverageIndexOf((ushort)(5 + (128 * place))) != (place < 8 ? place : -1))
                {
                    Interlocked.Increment(ref wrong);
                }
            }
        });

        await Assert.That(wrong).IsEqualTo(0);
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
