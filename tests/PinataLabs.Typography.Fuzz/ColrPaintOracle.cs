// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PinataLabs.Typography.Tables.General.Colr;

namespace PinataLabs.Typography.Fuzz;

/// <summary>
/// Runs one input through the COLR reader and the paint traversal, which follow offsets and counts from untrusted data. The
/// input is read as a COLR table. Reading may return <see langword="null"/> and nothing else. A table that was read paints each
/// of its first and last 32 base glyphs, and glyphs that it lacks, with no exception, and the same calls each time. Each push
/// has its pop, in the order of a stack, at the end and when the traversal stopped early. The traversal charges no more than
/// the edge budget, reads no more stops of color lines than the stop budget, and makes a number of calls that follows from them.
/// Each clip glyph is a glyph of the font, each gradient has
/// at least two stops that run from 0 to 1, and each matrix, clip box and gradient point is finite. A table with an
/// <c>ItemVariationStore</c> is also painted at two instances, which take the deltas of the <c>Var</c> paints and of the
/// clip boxes of format 2, and each of them meets the same rules. The allocation of reading and of painting follows
/// from the size of the input. A broken rule throws <see cref="FuzzFindingException"/>.
/// </summary>
/// <remarks>
/// The fuzz harness and the deterministic mutation test in the test project both compile this file,
/// so a fuzz finding and a CI failure are judged by the same rules.
/// </remarks>
internal static class ColrPaintOracle
{
    /// <summary>
    /// The input is the bytes of a COLR table.
    /// </summary>
    public const string Target = "colr-paint";

    /// <summary>
    /// The number of glyphs that the oracle gives the traversal as the glyphs of the font.
    /// </summary>
    public const int GlyphCount = 1024;

    // How many glyphs of the base glyph list the oracle paints from each end of it, so that an input with thousands of glyphs
    // takes the time of one with a few.
    private const int GlyphsFromEachEnd = 32;

    // A visit makes at most six calls, two clips or two groups with their pops and a clip box, and so do the edges of layers
    // that make none. The root adds a clip box and its pop.
    private const int CallsPerEdge = 6;

    private static readonly ushort[] ExtraGlyphs = [0, 1, GlyphCount - 1, GlyphCount, ushort.MaxValue];

    // The coordinates of the axes at the two instances: the axes alternate between the end of their range and the other end, and
    // between, so each axis is up in one instance and down in the other, and regions of both signs have a scalar.
    private static readonly short[][] InstanceCoordinates = [[16384, -16384], [-8192, 8192]];

    /// <summary>
    /// Runs the input.
    /// </summary>
    /// <param name="data">The input.</param>
    /// <returns>What happened, for replay: a rejection or what the traversal did.</returns>
    /// <exception cref="FuzzFindingException">The input broke the contract.</exception>
    public static string Run(ReadOnlySpan<byte> data)
    {
        byte[] bytes = data.ToArray();
        try
        {
            return Check(bytes);
        }
        catch (FuzzFindingException)
        {
            throw;
        }
        catch (Exception e)
        {
            throw new FuzzFindingException($"A call threw {e.GetType().Name}.", e);
        }
    }

    // Gives the bytes that a delegate allocates on this thread. A first run may allocate for a static that the
    // input reaches for the first time, so a second run decides.
    private static long Allocated(Action action)
    {
        long allocated = long.MaxValue;
        for (int i = 0; i < 2 && allocated > 0; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            action();
            allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return allocated;
    }

    private static string Check(byte[] bytes)
    {
        ColrTable? table = null;

        // The layer records of version 0 are objects, which are the largest part of reading.
        long allocated = Allocated(() => table = ColrTable.Parse(bytes));
        long allowed = (16L * bytes.Length) + 1024;
        if (allocated > allowed)
        {
            throw new FuzzFindingException($"Reading a table of {bytes.Length} bytes allocated {allocated} bytes.");
        }

        if (table is null)
        {
            return "rejected";
        }

        // The region scalars of an instance are one float for each region of the store, which the store bounds by its size. A table
        // without a usable store has no deltas at any instance.
        ColrVariation[] variations = table.HasVariations ? [default, .. InstanceCoordinates.Select(pattern => CreateVariation(table, pattern))] : [default];
        int painted = 0;
        int edges = 0;
        bool truncated = false;
        foreach (ushort glyph in GlyphsToPaint(table))
        {
            for (int i = 0; i < variations.Length; i++)
            {
                ColrVariation variation = variations[i];

                // The stops of a color line, which the table bounds, and their sort are the allocation of a traversal.
                long limit = (64L * bytes.Length) + 4096;
                ColrTraversalResult result = default;
                int firstHash = 0;
                allocated = Allocated(() => result = Paint(table, glyph, variation, out firstHash));
                if (allocated > limit)
                {
                    throw new FuzzFindingException($"Painting glyph {glyph} of a table of {bytes.Length} bytes allocated {allocated} bytes.");
                }

                if (Paint(table, glyph, variation, out int secondHash) != result || firstHash != secondHash)
                {
                    throw new FuzzFindingException($"Painting glyph {glyph} twice gave other calls.");
                }

                // The outcome is that of the default instance, and the others have to meet the rules.
                if (i == 0)
                {
                    if (result.HasPaint)
                    {
                        painted++;
                    }

                    edges += result.Edges;
                    truncated |= result.IsTruncated;
                }
            }
        }

        return $"loaded {table.BaseGlyphPaintCount} paints, {painted} painted, {edges} edges{(truncated ? ", truncated" : string.Empty)}{(table.HasVariations ? ", varied" : string.Empty)}";
    }

    // The coordinates of the axes of the store, from the pattern, which repeats.
    private static ColrVariation CreateVariation(ColrTable table, short[] pattern)
    {
        short[] coordinates = new short[table.VariationAxisCount];
        for (int i = 0; i < coordinates.Length; i++)
        {
            coordinates[i] = pattern[i % pattern.Length];
        }

        return table.CreateVariation(coordinates);
    }

    private static HashSet<ushort> GlyphsToPaint(ColrTable table)
    {
        HashSet<ushort> glyphs = [.. ExtraGlyphs];
        int count = table.BaseGlyphPaintCount;
        for (int i = 0; i < Math.Min(count, GlyphsFromEachEnd); i++)
        {
            glyphs.Add(table.GetBaseGlyphAt(i));
            glyphs.Add(table.GetBaseGlyphAt(count - 1 - i));
        }

        return glyphs;
    }

    private static ColrTraversalResult Paint(ColrTable table, ushort glyph, ColrVariation variation, out int hash)
    {
        var painter = new CheckingPainter();
        ColrTraversalResult result = ColrPaintTraversal.Paint(table, glyph, GlyphCount, painter, variation);
        painter.Finish(glyph, result);
        hash = painter.Hash.ToHashCode();
        return result;
    }

    private sealed class CheckingPainter : IColrPainter
    {
        private readonly Stack<char> open = new();

        public HashCode Hash { get; private set; }

        public int Calls { get; private set; }

        public int Stops { get; private set; }

        public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform)
        {
            if (glyphId >= GlyphCount)
            {
                throw new FuzzFindingException($"A clip of glyph {glyphId} in a font of {GlyphCount} glyphs.");
            }

            this.Push('c', HashCode.Combine("clipGlyph", glyphId, transform));
            CheckFinite(transform);
        }

        public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform)
        {
            this.Push('c', HashCode.Combine("clipBox", box, transform));
            CheckFinite(transform);
            if (!float.IsFinite(box.XMin + box.YMin + box.XMax + box.YMax))
            {
                throw new FuzzFindingException($"A clip box is not finite: {box}.");
            }
        }

        public void PopClip() => this.Pop('c', "PopClip", 0);

        public void FillSolid(in ColrColor color) => this.Record(HashCode.Combine("solid", color));

        public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
            this.CheckGradient(stops, extend, transform);
            CheckFinite(p0.X + p0.Y + p1.X + p1.Y);
            this.Record(HashCode.Combine("linear", p0, p1, extend, transform, HashStops(stops)));
        }

        public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
            this.CheckGradient(stops, extend, transform);
            CheckFinite(c0.X + c0.Y + r0 + c1.X + c1.Y + r1);
            this.Record(HashCode.Combine("radial", c0, r0, c1, r1, HashCode.Combine(extend, transform, HashStops(stops))));
        }

        public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
            this.CheckGradient(stops, extend, transform);
            CheckFinite(center.X + center.Y + startAngle + endAngle);
            this.Record(HashCode.Combine("sweep", center, startAngle, endAngle, extend, transform, HashStops(stops)));
        }

        public void PushGroup() => this.Push('g', HashCode.Combine("pushGroup"));

        public void PopGroup(ColorCompositeMode mode)
        {
            if (!Enum.IsDefined(mode))
            {
                throw new FuzzFindingException($"A group was composited with the undefined mode {(int)mode}.");
            }

            this.Pop('g', "PopGroup", (int)mode);
        }

        public void Finish(ushort glyph, in ColrTraversalResult result)
        {
            if (this.open.Count != 0)
            {
                throw new FuzzFindingException($"Painting glyph {glyph} left {this.open.Count} pushes without a pop.");
            }

            if (result.Edges is < 0 or > ColrPaintTraversal.MaxEdges)
            {
                throw new FuzzFindingException($"Painting glyph {glyph} charged {result.Edges} edges, over the budget of {ColrPaintTraversal.MaxEdges}.");
            }

            if (result.StopsRead is < 0 or > ColrPaintTraversal.MaxColorStops)
            {
                throw new FuzzFindingException($"Painting glyph {glyph} read {result.StopsRead} stops, over the budget of {ColrPaintTraversal.MaxColorStops}.");
            }

            // A gradient that the painter gets has the stops that the traversal read, and a line of one stop or a line that no
            // gradient follows has none to give.
            if (this.Stops > result.StopsRead)
            {
                throw new FuzzFindingException($"Painting glyph {glyph} gave the painter {this.Stops} stops, and the traversal read {result.StopsRead}.");
            }

            if (this.Calls > (CallsPerEdge * result.Edges) + 4)
            {
                throw new FuzzFindingException($"Painting glyph {glyph} made {this.Calls} calls for {result.Edges} edges.");
            }

            if (!result.HasPaint && (this.Calls != 0 || result.Edges != 0))
            {
                throw new FuzzFindingException($"Glyph {glyph} has no paint, and the traversal made {this.Calls} calls and charged {result.Edges} edges.");
            }
        }

        private static void CheckFinite(in Matrix3x2 m)
        {
            if (!float.IsFinite(m.M11) || !float.IsFinite(m.M12) || !float.IsFinite(m.M21) || !float.IsFinite(m.M22) || !float.IsFinite(m.M31) || !float.IsFinite(m.M32))
            {
                throw new FuzzFindingException($"A matrix is not finite: {m}.");
            }
        }

        private static void CheckFinite(float sum)
        {
            if (!float.IsFinite(sum))
            {
                throw new FuzzFindingException("A gradient has a point, a radius or an angle that is not finite.");
            }
        }

        private static int HashStops(ReadOnlySpan<ColrColorStop> stops)
        {
            HashCode hash = default;
            foreach (ColrColorStop stop in stops)
            {
                hash.Add(stop);
            }

            return hash.ToHashCode();
        }

        private void CheckGradient(ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        {
            CheckFinite(transform);
            this.Stops += stops.Length;
            if (!Enum.IsDefined(extend))
            {
                throw new FuzzFindingException($"A gradient has the undefined extend mode {(int)extend}.");
            }

            if (stops.Length < 2 || stops[0].Offset is not 0f || stops[^1].Offset is not 1f)
            {
                throw new FuzzFindingException($"A gradient has {stops.Length} stops that do not run from 0 to 1.");
            }

            for (int i = 1; i < stops.Length; i++)
            {
                if (!(stops[i - 1].Offset <= stops[i].Offset))
                {
                    throw new FuzzFindingException($"The stops of a gradient are out of order at {i}.");
                }
            }
        }

        private void Record(int hash)
        {
            this.Calls++;
            HashCode next = this.Hash;
            next.Add(hash);
            this.Hash = next;
        }

        private void Push(char kind, int hash)
        {
            this.open.Push(kind);
            this.Record(hash);
            if (this.open.Count > (3 * ColrPaintTraversal.MaxDepth) + 2)
            {
                throw new FuzzFindingException($"{this.open.Count} pushes are open at once.");
            }
        }

        private void Pop(char kind, string name, int argument)
        {
            if (this.open.Count == 0 || this.open.Peek() != kind)
            {
                throw new FuzzFindingException($"{name} has no push of its kind to end.");
            }

            this.open.Pop();
            this.Record(HashCode.Combine(name, argument));
        }
    }
}
