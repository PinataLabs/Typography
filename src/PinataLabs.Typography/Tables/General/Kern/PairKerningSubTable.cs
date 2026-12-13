// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// A subtable that gives a value for a pair of glyphs: format 0, 2 or 3.
/// </summary>
internal abstract class PairKerningSubTable : KerningSubTable
{
    protected PairKerningSubTable(KerningCoverage coverage)
        : base(coverage)
    {
    }

    public abstract bool TryGetOffset(ushort left, ushort right, out short offset);

    /// <summary>
    /// Kerns each glyph with the next one on the line that is not a mark, as HarfBuzz's <c>hb_kern_machine_t</c> does.
    /// </summary>
    /// <param name="run">The glyphs of the run, in the order of the line.</param>
    public override void Apply(ref KerningRun run)
    {
        int left = 0;
        for (int right = 1; right < run.Count; right++)
        {
            if (run.IsMark(right))
            {
                continue;
            }

            if (run.IsKernable(left) && run.IsKernable(right) && this.TryGetOffset(run.GlyphId(left), run.GlyphId(right), out short offset) && offset != 0)
            {
                if (this.Coverage.CrossStream)
                {
                    run.SetCrossStreamOffset(right, offset);
                }
                else
                {
                    run.KernPair(left, right, offset);
                }
            }

            left = right;
        }
    }
}
