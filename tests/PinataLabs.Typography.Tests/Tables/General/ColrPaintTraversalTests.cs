// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Fuzz;
using PinataLabs.Typography.Tables.General.Colr;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// The limits and the skips of the COLR paint traversal, on tables that are built byte by byte, and the gradients that need
/// no font. The recording that a font gives is compared with HarfBuzz in <see cref="ColrPaintReferenceTests"/>.
/// </summary>
public class ColrPaintTraversalTests
{
    private const int GlyphCount = 100;

    private static (ColrTraversalResult Result, RecordingColrPainter Painter) Paint(byte[] bytes, ushort glyph = 1, int glyphCount = GlyphCount)
    {
        ColrTable table = ColrTable.Parse(bytes)!;
        RecordingColrPainter painter = new();
        ColrTraversalResult result = ColrPaintTraversal.Paint(table, glyph, glyphCount, painter);
        return (result, painter);
    }

    [Test]
    public async Task APaintColrGlyphOfItsOwnGlyphIsSkipped()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.SelfReference());

        await Assert.That(result.HasPaint).IsTrue();
        await Assert.That(result.Edges).IsEqualTo(1);
        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task GlyphsThatNameEachOtherPaintEachOnceAndStop()
    {
        // Glyph 1 paints its solid, and then glyph 2, which paints its solid and skips glyph 1, which is on the path.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.MutualCycle());

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo("solid solid");
        await Assert.That(painter.Of("solid").Select(e => Convert.ToDouble(((object[])e[1])[1])).ToArray()).IsEquivalentTo([1.0, 2.0]);
    }

    [Test]
    public async Task ALayerThatLeadsBackToAnAncestorIsSkipped()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.AncestorOffset());

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo("clipGlyph popClip");
        await Assert.That(painter.Open).IsEqualTo(0);
    }

    [Test]
    public async Task AChildOffsetOfZeroIsSkipped()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.SelfChild());

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo("clipGlyph popClip");
    }

    [Test]
    public async Task APaintOnTwoPathsPaintsTwice()
    {
        // One level that names the solid as source and as backdrop: the solid is on two paths and is not a cycle.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.DoublingChain(1));

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo("pushGroup solid pushGroup solid popGroup popGroup");
        await Assert.That(painter.Events[^2][1]).IsEqualTo(3.0);
        await Assert.That(painter.Events[^1][1]).IsEqualTo(3.0);
    }

    [Test]
    public async Task ADoublingChainStopsAtTheEdgeBudgetAndClosesEveryGroup()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.DoublingChain(ColrHostileTables.DoublingLevels));

        await Assert.That(result.Edges).IsEqualTo(ColrPaintTraversal.MaxEdges);
        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(painter.Open).IsEqualTo(0);
        await Assert.That(painter.Of("solid").Count()).IsGreaterThan(0);
    }

    [Test]
    public async Task LayersThatFanOutStopAtTheEdgeBudget()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.LayerFanOut());

        await Assert.That(result.Edges).IsEqualTo(ColrPaintTraversal.MaxEdges);
        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(painter.Open).IsEqualTo(0);
    }

    [Test]
    public async Task APaintAtTheDepthLimitIsPainted()
    {
        // 63 transforms and the solid are 64 paints deep.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.TransformChain(ColrPaintTraversal.MaxDepth - 1));

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo("solid");
    }

    [Test]
    public async Task APaintBelowTheDepthLimitIsNotReachedAndTheTraversalStops()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.TransformChain(ColrPaintTraversal.MaxDepth));

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(result.Edges).IsEqualTo(ColrPaintTraversal.MaxDepth + 1);
        await Assert.That(painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ClipsAndGroupsNestInTheOrderOfThePaints()
    {
        ColrTableBytes table = new();
        int glyph = table.Reserve(6);
        int[] chain = [table.Reserve(8), table.Reserve(8)];
        int solid = table.AddSolid(0);
        table.WriteComposite(chain[0], chain[1], 3, chain[1]);
        table.WriteComposite(chain[1], solid, 3, solid);
        table.WriteGlyph(glyph, chain[0], 5);
        table.AddBaseGlyph(1, glyph);

        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(table.ToArray());

        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Kinds).IsEqualTo(
            "clipGlyph " +
            "pushGroup pushGroup solid pushGroup solid popGroup popGroup pushGroup pushGroup solid pushGroup solid popGroup popGroup popGroup popGroup " +
            "popClip");
    }

    [Test]
    public async Task AStoppedTraversalStillPopsTheClipAboveIt()
    {
        // A PaintGlyph above a chain of 40 composites that name each level twice: the clip opens, the budget runs out in the
        // groups, and the traversal closes each group and then the clip.
        ColrTableBytes table = new();
        int glyph = table.Reserve(6);
        int[] chain = new int[40];
        for (int i = 0; i < chain.Length; i++)
        {
            chain[i] = table.Reserve(8);
        }

        int solid = table.AddSolid(0);
        for (int i = 0; i < chain.Length; i++)
        {
            int next = i + 1 < chain.Length ? chain[i + 1] : solid;
            table.WriteComposite(chain[i], next, 3, next);
        }

        table.WriteGlyph(glyph, chain[0], 5);
        table.AddBaseGlyph(1, glyph);

        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(table.ToArray());

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(painter.Open).IsEqualTo(0);
        await Assert.That(painter.Events[0][0]).IsEqualTo("clipGlyph");
        await Assert.That(painter.Events[^1][0]).IsEqualTo("popClip");
    }

    [Test]
    public async Task AGlyphOfTheFontIsAPaintedGlyphOnlyWhenTheBaseGlyphListHasIt()
    {
        byte[] bytes = ColrHostileTables.SelfReference();

        await Assert.That(Paint(bytes, 2).Result.HasPaint).IsFalse();
        await Assert.That(Paint(bytes, 1, glyphCount: 1).Result.HasPaint).IsFalse();
    }

    [Test]
    public async Task APaintOfAnUnknownFormatIsSkippedWithItsChildren()
    {
        ColrTableBytes table = new();
        int glyph = table.Reserve(6);
        int unknown = table.Reserve(8);
        table.Write(unknown, 0xFF, 0, 0, 0, 0, 0, 0, 0);
        table.WriteGlyph(glyph, unknown, 5);
        table.AddBaseGlyph(1, glyph);

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        await Assert.That(painter.Kinds).IsEqualTo("clipGlyph popClip");
    }

    [Test]
    public async Task APaintThatEndsAfterTheTableIsSkipped()
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddSolid(0));
        byte[] bytes = table.ToArray();

        // The solid is the last thing in the table, and loses its last byte.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(bytes[..^1]);

        await Assert.That(result.HasPaint).IsTrue();
        await Assert.That(painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task LayersOutsideTheLayerListAreSkipped()
    {
        ColrTableBytes table = new();
        int solid = table.AddSolid(0);
        table.AddLayer(solid);
        table.AddLayer(solid);
        table.AddBaseGlyph(1, table.AddColrLayers(3, 0));
        table.AddBaseGlyph(2, table.AddColrLayers(2, 1));
        table.AddBaseGlyph(3, table.AddColrLayers(2, 0));

        byte[] bytes = table.ToArray();

        await Assert.That(Paint(bytes, 1).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 2).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 3).Painter.Kinds).IsEqualTo("solid solid");
    }

    [Test]
    public async Task AGlyphOutsideTheFontIsSkipped()
    {
        ColrTableBytes table = new();
        int outside = table.Reserve(6);
        int inside = table.Reserve(6);
        int solid = table.AddSolid(0);
        table.WriteGlyph(outside, solid, 500);
        table.WriteGlyph(inside, solid, 7);
        table.AddBaseGlyph(1, outside);
        table.AddBaseGlyph(2, table.AddColrGlyph(500));
        table.AddBaseGlyph(3, inside);

        byte[] bytes = table.ToArray();

        await Assert.That(Paint(bytes, 1).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 2).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 3).Painter.Kinds).IsEqualTo("clipGlyph solid popClip");
    }

    [Test]
    public async Task ACompositeModeThatIsUndefinedIsSkipped()
    {
        ColrTableBytes table = new();
        int composite = table.Reserve(8);
        int solid = table.AddSolid(0);
        table.WriteComposite(composite, solid, 28, solid);
        table.AddBaseGlyph(1, composite);

        await Assert.That(Paint(table.ToArray()).Painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AClipBoxClipsTheGlyphAndAColrGlyphUnderTheTransformsAbove()
    {
        ColrTableBytes table = new();
        int translate = table.Reserve(8);
        int reference = table.AddColrGlyph(1);
        table.WriteTranslate(translate, reference, 10, 20);
        table.AddBaseGlyph(1, table.AddSolid(0));
        table.AddBaseGlyph(2, translate);
        table.AddClip(1, 1, (-5, -6, 70, 80));

        (_, RecordingColrPainter painter) = Paint(table.ToArray(), 2);

        // The box belongs to the glyph that has it, so it is the clip of glyph 1 and moves with the translation.
        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid popClip");
        object[] clip = painter.Events[0];
        await Assert.That(clip.Skip(1).Take(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([-5.0, -6.0, 70.0, 80.0]);
        await Assert.That(((object[])clip[5]).Skip(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([10.0, 20.0]);
    }

    [Test]
    public async Task ALinearGradientProjectsItsSecondPointOntoTheLineAtRightAnglesToTheThird()
    {
        // p0 is the origin, p1 is up and right, and p2 is up. Right angles to the line to p2 is the x axis, so the gradient
        // runs along it to the x of p1.
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0, 0), (1, 1)], 0, 0, 100, 100, 0, 100));

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Events.Single();
        await Assert.That(linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([0.0, 0.0, 100.0, 0.0]);
    }

    [Test]
    [Arguments(0, 0, 100, 0, 0, 0)]
    [Arguments(0, 0, 100, 0, 200, 0)]
    [Arguments(0, 0, 0, 0, 0, 100)]
    public async Task ALinearGradientWithNoDirectionIsNotPainted(short x0, short y0, short x1, short y1, short x2, short y2)
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0, 0), (1, 1)], x0, y0, x1, y1, x2, y2));

        await Assert.That(Paint(table.ToArray()).Painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TheColorLineIsSortedAndTheGeometryMovesToItsFirstAndLastOffset()
    {
        // The stops are out of order, run from 0.5 to 1.5, and carry palette entries 7, 8 and 9.
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(1, [(1.5, 9), (0.5, 7), (1, 8)], 0, 0, 100, 0, 0, 50));

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Events.Single();
        await Assert.That(linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([50.0, 0.0, 150.0, 0.0]);
        object[][] stops = [.. ((object[])linear[6]).Cast<object[]>()];
        await Assert.That(stops.Select(s => Convert.ToDouble(s[0])).ToArray()).IsEquivalentTo([0.0, 0.5, 1.0]);
        await Assert.That(stops.Select(s => Convert.ToDouble(((object[])s[1])[1])).ToArray()).IsEquivalentTo([7.0, 8.0, 9.0]);
    }

    [Test]
    public async Task AColorLineOfOneStopIsASolidAndOneOfNoStopsPaintsNothing()
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0.25, 4)], 0, 0, 100, 0, 0, 50));
        table.AddBaseGlyph(2, table.AddLinearGradient(0, [], 0, 0, 100, 0, 0, 50));
        byte[] bytes = table.ToArray();

        RecordingColrPainter one = Paint(bytes, 1).Painter;
        await Assert.That(one.Kinds).IsEqualTo("solid");
        await Assert.That(((object[])one.Events[0][1])[1]).IsEqualTo(4.0);
        await Assert.That(Paint(bytes, 2).Painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AColorLineOfStopsAtOneOffsetStepsThere()
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0.5, 1), (0.5, 2)], 0, 0, 100, 0, 0, 50));

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Events.Single();
        double[] points = [.. linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x))];
        await Assert.That(points[0]).IsEqualTo(50.0);
        await Assert.That(points[2] - points[0]).IsBetween(0.0, 0.01);
        await Assert.That(((object[])linear[6]).Cast<object[]>().Select(s => Convert.ToDouble(s[0])).ToArray()).IsEquivalentTo([0.0, 1.0]);
    }
}
