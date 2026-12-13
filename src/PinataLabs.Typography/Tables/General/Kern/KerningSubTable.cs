// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;

namespace PinataLabs.Typography.Tables.General.Kern;

internal abstract class KerningSubTable
{
    private readonly KerningCoverage coverage;

    public KerningSubTable(KerningCoverage coverage)
        => this.coverage = coverage;

    protected abstract bool TryGetOffset(ushort index1, ushort index2, out short offset);

    public bool TryApplyOffset(ushort index1, ushort index2, ref Vector2 result)
    {
        if (this.TryGetOffset(index1, index2, out short offset))
        {
            if (this.coverage.Horizontal)
            {
                // apply to X
                if (this.coverage.OverrideAccumulator)
                {
                    result.X = offset;
                }
                else
                {
                    result.X += offset;
                }
            }
            else
            {
                // apply to Y
                if (this.coverage.OverrideAccumulator)
                {
                    result.Y = offset;
                }
                else
                {
                    result.Y += offset;
                }
            }

            return true;
        }

        return false;
    }
}
