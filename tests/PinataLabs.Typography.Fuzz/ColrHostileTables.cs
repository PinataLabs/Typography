// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;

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
    /// Glyph 1 is a PaintColrLayers of 255 layers that are all the next such paint, over three levels, so that it has 255 to the
    /// power of 3 paths and no cycle.
    /// </summary>
    /// <returns>The table.</returns>
    public static byte[] LayerFanOut()
    {
        ColrTableBytes table = new();
        int[] levels = [table.Reserve(6), table.Reserve(6), table.Reserve(6)];
        int solid = table.AddSolid(0);
        for (int level = 0; level < levels.Length; level++)
        {
            int next = level + 1 < levels.Length ? levels[level + 1] : solid;
            int first = table.AddLayer(next);
            for (int i = 1; i < 255; i++)
            {
                table.AddLayer(next);
            }

            table.WriteColrLayers(levels[level], 255, (uint)first);
        }

        table.AddBaseGlyph(1, levels[0]);
        return table.ToArray();
    }
}
