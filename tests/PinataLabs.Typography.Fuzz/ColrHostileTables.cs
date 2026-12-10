// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PinataLabs.Typography.Fuzz;

/// <summary>
/// COLR version 1 tables whose paint graphs are the ones that the limits of the traversal exist for: graphs that lead back to
/// a paint above them, and graphs that fan out until they are too large to walk. No font tool writes them. They are seeds of
/// the <c>colr-paint</c> target, and the tests of the traversal build them too.
/// </summary>
internal static class ColrHostileTables
{
    /// <summary>
    /// The levels of <see cref="DoublingChain"/> that the seed has.
    /// </summary>
    public const int DoublingLevels = 60;

    /// <summary>
    /// The stops of the gradient that <see cref="GradientFanOut"/> names, which is a number that divides the stop budget of the
    /// traversal, so that the budget ends at a whole gradient.
    /// </summary>
    public const int FanOutStops = 4096;

    /// <summary>
    /// Gets each table, with the name of its seed.
    /// </summary>
    /// <returns>The tables.</returns>
    public static IEnumerable<(string Name, byte[] Table)> All()
    {
        yield return ("self-reference", SelfReference());
        yield return ("mutual-cycle", MutualCycle());
        yield return ("ancestor-offset", AncestorOffset());
        yield return ("self-child", SelfChild());
        yield return ("doubling-60", DoublingChain(DoublingLevels));
        yield return ("transform-chain-70", TransformChain(70));
        yield return ("layer-fan-out", LayerFanOut());
        yield return ("deep-sibling", DeepSibling());
        yield return ("gradient-fan-out", GradientFanOut());
    }

    /// <summary>
    /// Glyph 1 is a PaintColrGlyph of glyph 1.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] SelfReference()
    {
        ColrTableBytes table = new();
        table.AddBaseGlyph(1, table.AddColrGlyph(1));
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 paints a solid, and then glyph 2, and glyph 2 paints a solid, and then glyph 1.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] MutualCycle()
    {
        ColrTableBytes table = new();
        for (ushort glyph = 1; glyph <= 2; glyph++)
        {
            int solid = table.AddSolid(glyph);
            int other = table.AddColrGlyph((ushort)(3 - glyph));
            int first = table.AddLayer(solid);
            table.AddLayer(other);
            table.AddBaseGlyph(glyph, table.AddColrLayers(2, (uint)first));
        }

        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a PaintGlyph above a PaintColrLayers, whose one layer is the PaintGlyph. A child offset cannot lead up, so the
    /// layer list does.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] AncestorOffset()
    {
        ColrTableBytes table = new();
        int glyph = table.Reserve(6);
        int layers = table.AddColrLayers(1, (uint)table.AddLayer(glyph));
        table.WriteGlyph(glyph, layers, 3);
        table.AddBaseGlyph(1, glyph);
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a PaintGlyph whose child offset is 0, so its child is itself.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] SelfChild()
    {
        ColrTableBytes table = new();
        int glyph = table.Reserve(6);
        table.WriteGlyph(glyph, glyph, 3);
        table.AddBaseGlyph(1, glyph);
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a chain of PaintComposite, where each level names the next level as its source and as its backdrop, so that
    /// the graph has no cycle and 2 to the power of the number of levels paths.
    /// </summary>
    /// <param name="levels">The number of levels above the last, which is a solid.</param>
    /// <returns>The table.</returns>
    public static byte[] DoublingChain(int levels)
    {
        ColrTableBytes table = new();
        int[] chain = new int[levels];
        for (int i = 0; i < levels; i++)
        {
            chain[i] = table.Reserve(8);
        }

        int solid = table.AddSolid(0);
        for (int i = 0; i < levels; i++)
        {
            int next = i + 1 < levels ? chain[i + 1] : solid;
            table.WriteComposite(chain[i], next, 3, next);
        }

        table.AddBaseGlyph(1, chain[0]);
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a chain of PaintTranslate that ends in a solid, which is deeper than the traversal goes.
    /// </summary>
    /// <param name="levels">The number of PaintTranslate.</param>
    /// <returns>The table.</returns>
    public static byte[] TransformChain(int levels)
    {
        ColrTableBytes table = new();
        int[] chain = new int[levels];
        for (int i = 0; i < levels; i++)
        {
            chain[i] = table.Reserve(8);
        }

        int solid = table.AddSolid(0);
        for (int i = 0; i < levels; i++)
        {
            table.WriteTranslate(chain[i], i + 1 < levels ? chain[i + 1] : solid, 1, 1);
        }

        table.AddBaseGlyph(1, chain[0]);
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a PaintColrLayers of two layers. The first is a chain of PaintTranslate that ends in a solid of palette entry 1,
    /// and is deeper than the traversal goes. The second is a solid of palette entry 2.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] DeepSibling()
    {
        ColrTableBytes table = new();
        int[] chain = new int[70];
        for (int i = 0; i < chain.Length; i++)
        {
            chain[i] = table.Reserve(8);
        }

        int deep = table.AddSolid(1);
        for (int i = 0; i < chain.Length; i++)
        {
            table.WriteTranslate(chain[i], i + 1 < chain.Length ? chain[i + 1] : deep, 1, 1);
        }

        int first = table.AddLayer(chain[0]);
        table.AddLayer(table.AddSolid(2));
        table.AddBaseGlyph(1, table.AddColrLayers(2, (uint)first));
        return table.ToArray();
    }

    /// <summary>
    /// Glyph 1 is a PaintColrLayers of 255 layers that are all the next such paint, over a number of levels, so that it has 255 to
    /// the power of the levels as paths and no cycle, and the last level has a solid.
    /// </summary>
    /// <param name="levels">The number of levels of PaintColrLayers.</param>
    /// <returns>The table.</returns>
    public static byte[] LayerFanOut(int levels = 3) => FanOut(levels, table => table.AddSolid(0));

    /// <summary>
    /// Glyph 1 is the same fan out of two levels as <see cref="LayerFanOut"/>, and its paths end in a linear gradient of
    /// <see cref="FanOutStops"/> stops. Each visit reads the stops again, so the walk is long before it spends the edge budget.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] GradientFanOut()
        => FanOut(2, table => table.AddLinearGradient(0, [.. Enumerable.Range(0, FanOutStops).Select(i => ((double)i / FanOutStops, (ushort)(i % 6)))], 0, 0, 100, 0, 0, 100));

    private static byte[] FanOut(int levels, Func<ColrTableBytes, int> addLeaf)
    {
        ColrTableBytes table = new();
        int[] paints = new int[levels];
        for (int i = 0; i < levels; i++)
        {
            paints[i] = table.Reserve(6);
        }

        int leaf = addLeaf(table);
        for (int level = 0; level < levels; level++)
        {
            int next = level + 1 < levels ? paints[level + 1] : leaf;
            int first = table.AddLayer(next);
            for (int i = 1; i < 255; i++)
            {
                table.AddLayer(next);
            }

            table.WriteColrLayers(paints[level], 255, (uint)first);
        }

        table.AddBaseGlyph(1, paints[0]);
        return table.ToArray();
    }
}
