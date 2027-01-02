// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

internal class NotImplementedSubTable : LookupSubTable
{
    public NotImplementedSubTable()
        : base(default)
    {
    }

    /// <inheritdoc/>
    public override CoverageTable Coverage => CoverageFormat1Table.Empty;

    public override bool TryUpdatePosition(
        FontMetrics fontMetrics,
        GPosTable table,
        GlyphPositioningCollection collection,
        LookupFeatures features,
        int index,
        int count,
        out int next)
    {
        next = index + 1;
        return false;
    }
}
