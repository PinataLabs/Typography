// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

internal sealed class EntryExitAnchors
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EntryExitAnchors"/> class.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The offset to exitAnchor table, from beginning of CursivePos subtable.</param>
    /// <param name="entryExitRecord">Offsets to entry and exit Anchor table, from beginning of CursivePos subtable.</param>
    public EntryExitAnchors(BigEndianBinaryReader reader, long offset, EntryExitRecord entryExitRecord)
    {
        // HarfBuzz checks these anchors only when it applies the lookup, and attaches no glyph by one that does not fit.
        this.EntryAnchor = entryExitRecord.EntryAnchorOffset != 0 ? AnchorTable.TryLoad(reader, offset + entryExitRecord.EntryAnchorOffset) : null;
        this.ExitAnchor = entryExitRecord.ExitAnchorOffset != 0 ? AnchorTable.TryLoad(reader, offset + entryExitRecord.ExitAnchorOffset) : null;
    }

    /// <summary>
    /// Gets the entry anchor table.
    /// </summary>
    public AnchorTable? EntryAnchor { get; }

    /// <summary>
    /// Gets the exit anchor table.
    /// </summary>
    public AnchorTable? ExitAnchor { get; }
}
