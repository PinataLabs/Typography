// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using System.Numerics;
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

    // A clip box for a glyph whose fills are outside any PaintGlyph, which HarfBuzz paints only with one.
    private static readonly (short XMin, short YMin, short XMax, short YMax) Box = (0, 0, 1000, 1000);

    // The bytes that a delegate allocates on this thread, the least of two runs, so that the first use of a static does not count.
    private static long Allocated(Action action)
    {
        long allocated = long.MaxValue;
        for (int i = 0; i < 2; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            action();
            allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return allocated;
    }

    // Glyph 1 is the number of layers of one linear gradient of 1,000 stops in descending order.
    private static byte[] LayersOfAnUnsortedGradient(int layers)
    {
        ColrTableBytes table = new();
        int gradient = table.AddLinearGradient(0, [.. Enumerable.Range(0, 1000).Select(i => (1.5 - (i * 0.003), (ushort)(i % 6)))], 0, 0, 100, 0, 0, 100);
        int first = table.AddLayer(gradient);
        for (int i = 1; i < layers; i++)
        {
            table.AddLayer(gradient);
        }

        table.AddBaseGlyph(1, table.AddColrLayers((byte)layers, (uint)first));
        table.AddClip(1, 1, Box);
        return table.ToArray();
    }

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
        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid clipBox solid popClip popClip");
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
        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid popClip");
    }

    [Test]
    public async Task APaintBelowTheDepthLimitIsNotReachedAndCostsNoEdge()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.TransformChain(ColrPaintTraversal.MaxDepth));

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(result.Edges).IsEqualTo(ColrPaintTraversal.MaxDepth);
        await Assert.That(painter.Kinds).IsEqualTo("clipBox popClip");
    }

    [Test]
    public async Task ASiblingOfAPaintThatIsTooDeepStillPaints()
    {
        // HarfBuzz skips the subtree that is too deep, and goes on with the layer after it: it paints palette entry 2 and not 1.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.DeepSibling());

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid popClip");
        await Assert.That(((object[])painter.Events[1][1])[1]).IsEqualTo(2.0);

        // The layers paint, 63 translates paint, the 64th is too deep, and then the sibling.
        await Assert.That(result.Edges).IsEqualTo(1 + (ColrPaintTraversal.MaxDepth - 1) + 1);
    }

    [Test]
    public async Task AGroupWhoseBackdropIsTooDeepStillPaintsItsSource()
    {
        // A composite whose backdrop is a chain that is too deep: the source paints, and both groups close.
        ColrTableBytes table = new();
        int composite = table.Reserve(8);
        int[] chain = new int[ColrPaintTraversal.MaxDepth + 6];
        for (int i = 0; i < chain.Length; i++)
        {
            chain[i] = table.Reserve(8);
        }

        int deep = table.AddSolid(1);
        for (int i = 0; i < chain.Length; i++)
        {
            table.WriteTranslate(chain[i], i + 1 < chain.Length ? chain[i + 1] : deep, 1, 1);
        }

        table.WriteComposite(composite, table.AddSolid(2), 3, chain[0]);
        table.AddBaseGlyph(1, composite);

        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(table.ToArray());

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(painter.Kinds).IsEqualTo("pushGroup pushGroup solid popGroup popGroup");
        await Assert.That(((object[])painter.Events[2][1])[1]).IsEqualTo(2.0);
    }

    [Test]
    public async Task EachLayerOfPaintColrLayersCostsOneEdge()
    {
        // The root, and one edge for each of the three layers.
        ColrTableBytes table = new();
        int solid = table.AddSolid(0);
        int first = table.AddLayer(solid);
        table.AddLayer(solid);
        table.AddLayer(solid);
        table.AddBaseGlyph(1, table.AddColrLayers(3, (uint)first));
        table.AddClip(1, 1, Box);

        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(table.ToArray());

        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid solid solid popClip");
        await Assert.That(result.Edges).IsEqualTo(4);
    }

    [Test]
    public async Task ALayerFanOutPaintsTheSolidsThatTheEdgeBudgetOfHarfBuzzAllows()
    {
        // 255 layers that are each 255 layers of a solid. HarfBuzz 15.0.0 paints 16,319 solids of a font with this graph with its
        // budget of 16,384 edges: the root, then 63 inner paints with their 255 solids, and then the 64th inner paint with 254.
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.LayerFanOut(2));

        await Assert.That(painter.Of("solid").Count()).IsEqualTo(16_319);
        await Assert.That(result.Edges).IsEqualTo(ColrPaintTraversal.MaxEdges);
        await Assert.That(result.IsTruncated).IsTrue();
    }

    [Test]
    public async Task AGradientIsReadAgainAtEachVisitAndTheStopBudgetEndsTheTraversal()
    {
        (ColrTraversalResult result, RecordingColrPainter painter) = Paint(ColrHostileTables.GradientFanOut());

        await Assert.That(painter.Of("linear").Count()).IsEqualTo(ColrPaintTraversal.MaxColorStops / ColrHostileTables.FanOutStops);
        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(result.Edges).IsLessThan(ColrPaintTraversal.MaxEdges);
        await Assert.That(painter.Open).IsEqualTo(0);
    }

    [Test]
    public async Task AnUnsortedColorLineAllocatesItsBuffersOnce()
    {
        // A traversal that allocates to sort at each visit allocates about 50 times what a traversal of one visit does.
        ColrTable one = ColrTable.Parse(LayersOfAnUnsortedGradient(1))!;
        ColrTable many = ColrTable.Parse(LayersOfAnUnsortedGradient(50))!;
        RecordingColrPainter recorded = new();
        ColrPaintTraversal.Paint(many, 1, GlyphCount, recorded);
        NullPainter painter = new();

        long single = Allocated(() => ColrPaintTraversal.Paint(one, 1, GlyphCount, painter));
        long repeated = Allocated(() => ColrPaintTraversal.Paint(many, 1, GlyphCount, painter));

        await Assert.That(recorded.Of("linear").Count()).IsEqualTo(50);
        await Assert.That(repeated).IsLessThan(single + 1024);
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
        table.AddClip(3, 3, Box);

        byte[] bytes = table.ToArray();

        await Assert.That(Paint(bytes, 1).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 2).Painter.Kinds).IsEqualTo(string.Empty);
        await Assert.That(Paint(bytes, 3).Painter.Kinds).IsEqualTo("clipBox solid solid popClip");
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
        table.AddClip(1, 1, Box);

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Of("linear").Single();
        await Assert.That(linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([0.0, 0.0, 100.0, 0.0]);
    }

    [Test]
    public async Task ALinearGradientWhoseThirdPointIsTheFirstRunsFromTheFirstToTheSecond()
    {
        // The third point gives no direction. HarfBuzz reduces the anchors to p0 and p1 as they are, and its raster painter
        // draws the color line from p0 to p1.
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0, 0), (1, 1)], 10, 20, 110, 70, 10, 20));
        table.AddClip(1, 1, Box);

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Of("linear").Single();
        await Assert.That(linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x)).ToArray()).IsEquivalentTo([10.0, 20.0, 110.0, 70.0]);
    }

    [Test]
    [Arguments(0, 0, 100, 0, 200, 0)]
    [Arguments(0, 0, 0, 0, 0, 100)]
    [Arguments(5, 5, 5, 5, 5, 5)]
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
        table.AddClip(1, 1, Box);

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Of("linear").Single();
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
        table.AddClip(1, 1, Box);
        byte[] bytes = table.ToArray();

        RecordingColrPainter one = Paint(bytes, 1).Painter;
        await Assert.That(one.Kinds).IsEqualTo("clipBox solid popClip");
        await Assert.That(((object[])one.Events[1][1])[1]).IsEqualTo(4.0);
        await Assert.That(Paint(bytes, 2).Painter.Kinds).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AColorLineOfStopsAtOneOffsetStepsThere()
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddLinearGradient(0, [(0.5, 1), (0.5, 2)], 0, 0, 100, 0, 0, 50));
        table.AddClip(1, 1, Box);

        (_, RecordingColrPainter painter) = Paint(table.ToArray());

        object[] linear = painter.Of("linear").Single();
        double[] points = [.. linear.Skip(1).Take(4).Select(x => Convert.ToDouble(x))];
        await Assert.That(points[0]).IsEqualTo(50.0);
        await Assert.That(points[2] - points[0]).IsBetween(0.0, 0.01);
        await Assert.That(((object[])linear[6]).Cast<object[]>().Select(s => Convert.ToDouble(s[0])).ToArray()).IsEquivalentTo([0.0, 1.0]);
    }

    // The calls of ColrHostileTables.Varied at the coordinate of its one axis: the box, the shift of the clip and the alpha.
    private static async Task AssertVaried(byte[] bytes, short coordinate, (double XMin, double YMin, double XMax, double YMax) box, (double X, double Y) shift, double alpha)
    {
        ColrTable table = ColrTable.Parse(bytes)!;
        RecordingColrPainter painter = new();

        ColrTraversalResult result = ColrPaintTraversal.Paint(table, 1, GlyphCount, painter, table.CreateVariation([coordinate]));

        double[] clipBox = [.. painter.Of("clipBox").Single().Skip(1).Take(4).Select(Convert.ToDouble)];
        double[] clipGlyph = [.. ((object[])painter.Of("clipGlyph").Single()[2]).Select(Convert.ToDouble)];
        double solidAlpha = Convert.ToDouble(((object[])painter.Of("solid").Single()[1])[4]);
        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Open).IsEqualTo(0);
        await Assert.That(clipBox[0]).IsEqualTo(box.XMin).Within(0.01);
        await Assert.That(clipBox[1]).IsEqualTo(box.YMin).Within(0.01);
        await Assert.That(clipBox[2]).IsEqualTo(box.XMax).Within(0.01);
        await Assert.That(clipBox[3]).IsEqualTo(box.YMax).Within(0.01);
        await Assert.That(clipGlyph[4]).IsEqualTo(shift.X).Within(0.01);
        await Assert.That(clipGlyph[5]).IsEqualTo(shift.Y).Within(0.01);

        // The reference gives the alpha of the palette entry and of the paint multiplied, in 8 bits.
        await Assert.That(solidAlpha).IsEqualTo(Math.Round(alpha * 255)).Within(0.5);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AVarPaintAndAClipBoxTakeTheDeltasOfTheInstance(bool withMap)
    {
        byte[] bytes = ColrHostileTables.Varied(withMap);

        // The delta of each field is its row at the region scalar: at the peak, the whole row, and at half of it, half the row.
        await AssertVaried(bytes, 16384, (10, 20, 970, 960), (120, 170), 0.5);
        await AssertVaried(bytes, 8192, (5, 10, 985, 980), (110, 185), 0.75);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TheDefaultInstanceHasNoDeltas(bool withMap)
    {
        byte[] bytes = ColrHostileTables.Varied(withMap);

        await AssertVaried(bytes, 0, (0, 0, 1000, 1000), (100, 200), 1);

        // The default variation is the one of a face, which a table without a store also gives.
        ColrTable table = ColrTable.Parse(bytes)!;
        RecordingColrPainter painter = new();
        ColrPaintTraversal.Paint(table, 1, GlyphCount, painter);
        await Assert.That(Convert.ToDouble(painter.Of("clipBox").Single()[3])).IsEqualTo(1000.0).Within(0.01);
    }

    [Test]
    public async Task ADeltaIndexThatTheStoreLacksIsNoDelta()
    {
        // The outer index 5 and the index 0xFFFFFFFE with its field number added name no rows, so the paints are as the font gives them.
        await AssertVaried(ColrHostileTables.VariedOutOfRange(), 16384, (0, 0, 1000, 1000), (100, 200), 1);
    }

    [Test]
    public async Task AMapThatIsMalformedIsDroppedAndTheStoreStays()
    {
        // The map offset is at 26 in the header, and here it is past the end of the table. HarfBuzz neuters that offset alone, so
        // the index of a paint goes to the store as the outer index in its high 16 bits and the inner index in its low 16 bits.
        // The store holds the rows in reverse, so the paints read the rows 6 - i: the alpha -40, the shift (-30, 20), and the box
        // from 10, -30, 20, -8192, whose maximum y is below its minimum.
        byte[] bytes = ColrHostileTables.Varied(true);
        bytes[26] = 0x7F;
        ColrTable table = ColrTable.Parse(bytes)!;
        RecordingColrPainter painter = new();

        ColrPaintTraversal.Paint(table, 1, GlyphCount, painter, table.CreateVariation([16384]));

        double[] clipGlyph = [.. ((object[])painter.Of("clipGlyph").Single()[2]).Select(Convert.ToDouble)];
        await Assert.That(table.HasVariations).IsTrue();
        await Assert.That(clipGlyph[4]).IsEqualTo(70.0).Within(0.01);
        await Assert.That(clipGlyph[5]).IsEqualTo(220.0).Within(0.01);
    }

    [Test]
    public async Task AClipBoxThatTheDeltasInvertPaintsNothing()
    {
        // The maximum x of the box (0, 0, 1000, 1000) has a delta of -1100, so at the peak the box runs from 0 to -100. HarfBuzz
        // clips with it as an empty clip, and the painter gets the box of zeros, as no box that the library paints is inverted.
        ColrTableBytes bytes = new();
        bytes.AddBaseGlyph(1, bytes.AddSolid(1));
        bytes.AddVariableClip(1, 1, (0, 0, 1000, 1000), 0);
        bytes.SetVariations(VariationBytes.Store(1, [[0, 16384, 16384]], new VariationBytes.ItemData([0], 1, [[0], [0], [-1100], [0]])));
        ColrTable table = ColrTable.Parse(bytes.ToArray())!;

        RecordingColrPainter painter = new();

        ColrPaintTraversal.Paint(table, 1, GlyphCount, painter, table.CreateVariation([16384]));

        await Assert.That(painter.Kinds).IsEqualTo("clipBox solid popClip");
        await Assert.That(painter.Events[0].Skip(1).Take(4).Select(Convert.ToDouble).ToArray()).IsEquivalentTo([0.0, 0.0, 0.0, 0.0]);
    }

    [Test]
    public async Task ADefaultColrVariationHasNoDeltas()
    {
        ColrVariation none = default;

        await Assert.That(none.IsEmpty).IsTrue();
        await Assert.That(none.GetDelta(0, 0)).IsEqualTo(0F);
    }

    [Test]
    public async Task ALinearGradientWhoseThirdPointIsAlmostOnTheLineOfTheFirstTwoHasNoDirection()
    {
        // p0 = (0, 0), p1 = (0, 50), p2 = (0, 100) lie on a line, and a delta of 5 on the x of p1 at the coordinate 1/16384 moves
        // p1 off it by 0.0003. The direction is then 0.0003 long and not 0, which is no gradient, as it is at the default instance.
        ColrTableBytes bytes = new();
        bytes.AddBaseGlyph(1, bytes.AddVarLinearGradient(0, [(0.0, 1, 0xFFFFFFFF), (1.0, 2, 0xFFFFFFFF)], 0, 0, 0, 50, 0, 100, 0));
        bytes.AddClip(1, 1, Box);
        bytes.SetVariations(VariationBytes.Store(1, [[0, 16384, 16384]], new VariationBytes.ItemData([0], 1, [[0], [0], [5], [0], [0], [0]])));
        ColrTable table = ColrTable.Parse(bytes.ToArray())!;

        foreach (short coordinate in new short[] { 0, 1, 16384 })
        {
            RecordingColrPainter painter = new();
            ColrPaintTraversal.Paint(table, 1, GlyphCount, painter, table.CreateVariation([coordinate]));

            // At the peak, p1 is 5 units off the line and the direction is 5 units long, which is a gradient.
            await Assert.That(painter.Of("linear").Count()).IsEqualTo(coordinate == 16384 ? 1 : 0);
        }
    }

    [Test]
    public async Task AVariedRadiusThatGoesNegativeReachesThePainterAsItIs()
    {
        // HarfBuzz 15.0.0 gives the radial gradient radius0 + delta without a clamp. Here 10 - 30 is -20.
        ColrTableBytes bytes = new();
        bytes.AddBaseGlyph(1, bytes.AddVarRadialGradient(0, [(0.0, 1, 0xFFFFFFFF), (1.0, 2, 0xFFFFFFFF)], 0, 0, 10, 0, 0, 100, 0));
        bytes.AddClip(1, 1, Box);
        bytes.SetVariations(VariationBytes.Store(1, [[0, 16384, 16384]], new VariationBytes.ItemData([0], 1, [[0], [0], [-30], [0], [0], [0]])));
        ColrTable table = ColrTable.Parse(bytes.ToArray())!;
        RecordingColrPainter painter = new();

        ColrPaintTraversal.Paint(table, 1, GlyphCount, painter, table.CreateVariation([16384]));

        object[] radial = painter.Of("radial").Single();
        await Assert.That(Convert.ToDouble(radial[3])).IsEqualTo(-20.0).Within(0.01);
        await Assert.That(Convert.ToDouble(radial[6])).IsEqualTo(100.0).Within(0.01);
    }

    [Test]
    public async Task ATableWithoutAStoreHasNoDeltas()
    {
        // A table that has the paints of a variable font and no store, and the store offset at 30 of the header is 0.
        byte[] bytes = ColrHostileTables.Varied(false);
        bytes[30] = bytes[31] = bytes[32] = bytes[33] = 0;
        ColrTable table = ColrTable.Parse(bytes)!;

        await Assert.That(table.HasVariations).IsFalse();
        await AssertVaried(bytes, 16384, (0, 0, 1000, 1000), (100, 200), 1);
    }

    [Test]
    public async Task AColorLineWhoseVariedOffsetsFallOutOfOrderIsSortedAtTheInstance()
    {
        // Three stops at 0, 0.5 and 1 where the middle stop has a delta of +0.75 (12288 in F2Dot14), so at the peak it is at 1.25,
        // past the last stop. The stops that the painter gets run from 0 to 1 in the order of the varied offsets.
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddVarLinearGradient(0, [(0.0, 1, 0xFFFFFFFF), (0.5, 2, 0u), (1.0, 3, 0xFFFFFFFF)], 0, 0, 100, 0, 0, 50, -1));
        table.AddClip(1, 1, Box);
        table.SetVariations(VariationBytes.Store(1, [[0, 16384, 16384]], new VariationBytes.ItemData([0], 1, [[12288], [0]])));
        ColrTable parsed = ColrTable.Parse(table.ToArray())!;
        RecordingColrPainter painter = new();

        ColrPaintTraversal.Paint(parsed, 1, GlyphCount, painter, parsed.CreateVariation([16384]));

        object[][] stops = [.. ((object[])painter.Of("linear").Single()[6]).Cast<object[]>()];
        await Assert.That(stops.Length).IsEqualTo(3);
        double[] expectedOffsets = [0.0, 0.8, 1.0];
        int[] expectedPalette = [1, 3, 2];
        for (int i = 0; i < stops.Length; i++)
        {
            await Assert.That(Convert.ToDouble(stops[i][0])).IsEqualTo(expectedOffsets[i]).Within(0.001);

            // The palette entry i is the color (i, 0, 0, 255) of a recording without a palette.
            await Assert.That(Convert.ToDouble(((object[])stops[i][1])[1])).IsEqualTo(expectedPalette[i]);
        }
    }

    // Takes every call and keeps nothing, so that a measure of allocation sees the traversal and not the recording.
    private sealed class NullPainter : IColrPainter
    {
        public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform)
        {
        }

        public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform)
        {
        }

        public void PopClip()
        {
        }

        public void FillSolid(in ColrColor color)
        {
        }

        public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
        }

        public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
        }

        public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
        }

        public void PushGroup()
        {
        }

        public void PopGroup(ColorCompositeMode mode)
        {
        }
    }
}
