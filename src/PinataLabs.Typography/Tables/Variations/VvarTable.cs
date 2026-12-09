// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Tables.Variations;

/// <summary>
/// The 'VVAR' table: how the advance heights, the top side bearings and the 'VORG' vertical origins of a variable font change
/// along its axes.
/// https://learn.microsoft.com/typography/opentype/spec/vvar
/// </summary>
internal sealed class VvarTable : MetricsVariationTable
{
    internal const string TableName = "VVAR";

    // uint16 majorVersion, uint16 minorVersion, then Offset32 for the store and for each of the maps of the
    // advance height, top side bearing, bottom side bearing and vertical origin.
    private const int HeaderSize = 24;
    private const int VerticalOriginMapOffsetPosition = 20;

    private readonly DeltaSetIndexMap? verticalOriginMap;

    private VvarTable(in ItemVariationStore store, DeltaSetIndexMap? advanceMap, DeltaSetIndexMap? topSideBearingMap, DeltaSetIndexMap? verticalOriginMap)
        : base(store, advanceMap, topSideBearingMap)
        => this.verticalOriginMap = verticalOriginMap;

    /// <summary>
    /// Loads the table.
    /// </summary>
    /// <param name="reader">The font reader.</param>
    /// <returns>The table, or <see langword="null"/> when the font has none or it is malformed.</returns>
    public static VvarTable? Load(FontReader reader)
    {
        byte[]? data = reader.TryReadTableBytes(TableName);
        return data is null ? null : Parse(data);
    }

    /// <summary>
    /// Reads a table.
    /// </summary>
    /// <param name="data">The bytes of the table.</param>
    /// <returns>The table, or <see langword="null"/> when it is malformed.</returns>
    public static VvarTable? Parse(ReadOnlyMemory<byte> data)
        => TryRead(data, HeaderSize, out ItemVariationStore store, out DeltaSetIndexMap? advanceMap, out DeltaSetIndexMap? topSideBearingMap)
            && TryReadMap(data, VerticalOriginMapOffsetPosition, out DeltaSetIndexMap? verticalOriginMap)
            ? new VvarTable(store, advanceMap, topSideBearingMap, verticalOriginMap)
            : null;

    /// <summary>
    /// Gets the delta of the 'VORG' vertical origin of a glyph.
    /// </summary>
    /// <param name="scalars">The region scalars of the instance.</param>
    /// <param name="glyphId">The glyph.</param>
    /// <returns>The delta, which is 0 for a glyph that the map or the store lacks, and when the table has no such map.</returns>
    internal float GetVerticalOriginDelta(in ItemVariationScalars scalars, int glyphId)
        => this.verticalOriginMap is DeltaSetIndexMap map && map.TryGet(glyphId, out int outer, out int inner)
            ? scalars.GetDelta(outer, inner)
            : 0;
}
