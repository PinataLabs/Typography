// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic.GPos;

public class MarkAttachmentTests
{
    [Test]
    public async Task MarkWithoutAnchorForBaseClassDoesNotThrow()
    {
        // U+0910 has no anchor for the class of U+0901 in the mark-to-base lookup.
        Font font = new FontCollection().Add(TestFonts.TekoVariableFile).CreateFont(30);

        FontRectangle bounds = TextMeasurer.MeasureBounds("ऐँ", new TextOptions(font));

        await Assert.That(bounds.Width).IsGreaterThan(0);
    }

    [Test]
    public async Task MarkArrayWithNullAnchorOffsetLoads()
    {
        // markCount = 4, so reading the NULL offset as an anchor table yields the invalid anchorFormat 4.
        // Records 0 and 2 have a NULL anchor offset, record 1 and 3 point to an AnchorFormat1 table.
        BigEndianBinaryWriter writer = new();
        writer.WriteUInt16(4);
        writer.WriteUInt16(0);
        writer.WriteOffset16(0);
        writer.WriteUInt16(1);
        writer.WriteOffset16(18);
        writer.WriteUInt16(0);
        writer.WriteOffset16(0);
        writer.WriteUInt16(1);
        writer.WriteOffset16(18);
        writer.WriteUInt16(1); // anchorFormat
        writer.WriteUInt16(100);
        writer.WriteUInt16(200);

        MarkArrayTable table = new(writer.GetReader(), 0);

        await Assert.That(table.MarkRecords.Length).IsEqualTo(4);
        await Assert.That(table.MarkRecords[0].MarkAnchorTable).IsNull();
        await Assert.That(table.MarkRecords[1].MarkAnchorTable).IsNotNull();
        await Assert.That(table.MarkRecords[2].MarkAnchorTable).IsNull();
        await Assert.That(table.MarkRecords[3].MarkAnchorTable).IsNotNull();
    }

    [Test]
    [NotInParallel]
    public async Task ShapingTimeGrowsLinearlyWithTheMarksOfOneBase()
    {
        Font font = new FontCollection().Add(TestFonts.NotoSansDevanagariRegular).CreateFont(12);
        ShapingOptions options = new() { Direction = TextDirection.LeftToRight, Script = ScriptClass.Devanagari };
        string small = VedicToneRun(1000);
        string large = VedicToneRun(16000);
        double fastestSmall = double.MaxValue;
        double fastestLarge = double.MaxValue;
        ShapedGlyph[] glyphs = [];

        // Interleaved rounds, so that both runs get the same JIT tier at their fastest.
        for (int round = 0; round < 3; round++)
        {
            fastestSmall = Math.Min(fastestSmall, Time(() => TextShaper.Shape(font, small, options)));
            fastestLarge = Math.Min(fastestLarge, Time(() => glyphs = TextShaper.Shape(font, large, options)));
        }

        ShapedGlyph[] marks = glyphs[1..^1];
        await Assert.That(glyphs.Length).IsEqualTo(16002);
        await Assert.That(marks.All(m => m.Cluster == 0 && m.XOffset == marks[0].XOffset && m.YOffset == marks[0].YOffset)).IsTrue();

        // Sixteen times the marks cost sixteen times as much when each mark finds its base in one step, and 256 times
        // as much when it searches back past the marks before it. The bound sits between the two with a wide margin
        // either side, because a shared CI runner is noisy.
        await Assert.That(fastestLarge).IsLessThan(64 * fastestSmall);
    }

    private static string VedicToneRun(int marks) => "\u0915" + new string('\u0951', marks) + "a";

    private static double Time(Action action)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        action();
        return stopwatch.Elapsed.TotalMilliseconds;
    }
}
