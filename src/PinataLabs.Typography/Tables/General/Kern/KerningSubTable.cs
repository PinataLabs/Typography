// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Kern;

internal abstract class KerningSubTable
{
    protected KerningSubTable(KerningCoverage coverage)
        => this.Coverage = coverage;

    public KerningCoverage Coverage { get; }

    /// <summary>
    /// Kerns the glyphs of a run of horizontal text.
    /// </summary>
    /// <param name="run">The glyphs of the run, in the order of the line.</param>
    public abstract void Apply(ref KerningRun run);
}
