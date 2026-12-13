// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using System.IO;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

[DebuggerDisplay("X: {XCoordinate}, Y: {YCoordinate}")]
internal abstract class AnchorTable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AnchorTable"/> class.
    /// </summary>
    /// <param name="xCoordinate">The horizontal value, in design units.</param>
    /// <param name="yCoordinate">The vertical value, in design units.</param>
    protected AnchorTable(short xCoordinate, short yCoordinate)
    {
        this.XCoordinate = xCoordinate;
        this.YCoordinate = yCoordinate;
    }

    /// <summary>
    /// Gets the horizontal value, in design units.
    /// </summary>
    protected short XCoordinate { get; }

    /// <summary>
    /// Gets the vertical value, in design units.
    /// </summary>
    protected short YCoordinate { get; }

    public abstract AnchorXY GetAnchor(FontMetrics fontMetrics);

    /// <summary>
    /// Loads the anchor table.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The offset to the beginning of the anchor table.</param>
    /// <returns>The anchor table.</returns>
    public static AnchorTable Load(BigEndianBinaryReader reader, long offset)
    {
        reader.Seek(offset, SeekOrigin.Begin);
        ushort anchorFormat = reader.ReadUInt16();

        return anchorFormat switch
        {
            1 => AnchorFormat1.Load(reader),

            // A format 2 anchor also names a contour point, which HarfBuzz reads only through font functions that give
            // contour points. Its hb-ot font functions give none, so the anchor is its design x and y at every ppem.
            2 => AnchorFormat1.Load(reader),
            3 => AnchorFormat3.LoadWithVariations(reader, offset),

            // HarfBuzz keeps an anchor of a format that it does not know, and places it at 0, 0.
            _ => new AnchorFormat1(0, 0)
        };
    }

    /// <summary>
    /// Loads an anchor table that HarfBuzz checks only when it applies the lookup, as it does the anchors of a cursive
    /// attachment.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The offset to the beginning of the anchor table.</param>
    /// <returns>The anchor table, or <see langword="null"/> if it or one of its device tables does not fit within the table of the reader.</returns>
    public static AnchorTable? TryLoad(BigEndianBinaryReader reader, long offset)
    {
        if (!reader.IsWithinTable(offset, 2))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort anchorFormat = reader.ReadUInt16();
        int size = anchorFormat switch
        {
            1 => 6,
            2 => 8,
            3 => 10,
            _ => 2
        };

        if (!reader.IsWithinTable(offset, size))
        {
            return null;
        }

        if (anchorFormat == 3)
        {
            reader.Seek(offset + 6, SeekOrigin.Begin);
            ushort xDeviceOffset = reader.ReadOffset16();
            ushort yDeviceOffset = reader.ReadOffset16();
            if ((xDeviceOffset != 0 && !DeviceTable.IsWithinTable(reader, offset + xDeviceOffset))
                || (yDeviceOffset != 0 && !DeviceTable.IsWithinTable(reader, offset + yDeviceOffset)))
            {
                return null;
            }
        }

        return Load(reader, offset);
    }

    internal sealed class AnchorFormat1 : AnchorTable
    {
        public AnchorFormat1(short xCoordinate, short yCoordinate)
            : base(xCoordinate, yCoordinate)
        {
        }

        public static AnchorFormat1 Load(BigEndianBinaryReader reader)
        {
            // +--------------+------------------------+------------------------------------------------+
            // | Type         | Name                   | Description                                    |
            // +==============+========================+================================================+
            // | uint16       | anchorFormat           | Format identifier, = 1                         |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | xCoordinate            | Horizontal value, in design units.             |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | yCoordinate            | Vertical value, in design units.               |
            // +--------------+------------------------+------------------------------------------------+
            short xCoordinate = reader.ReadInt16();
            short yCoordinate = reader.ReadInt16();
            return new AnchorFormat1(xCoordinate, yCoordinate);
        }

        public override AnchorXY GetAnchor(FontMetrics fontMetrics)
            => new(this.XCoordinate, this.YCoordinate);
    }

    internal sealed class AnchorFormat3 : AnchorTable
    {
        private readonly VariationIndex xVariation;
        private readonly VariationIndex yVariation;

        public AnchorFormat3(short xCoordinate, short yCoordinate, VariationIndex xVariation, VariationIndex yVariation)
            : base(xCoordinate, yCoordinate)
        {
            this.xVariation = xVariation;
            this.yVariation = yVariation;
        }

        public static AnchorFormat3 LoadWithVariations(BigEndianBinaryReader reader, long anchorOffset)
        {
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Type         | Name                   | Description                                               |
            // +==============+========================+===========================================================+
            // | uint16       | anchorFormat           | Format identifier, = 3                                    |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | int16        | xCoordinate            | Horizontal value, in design units.                        |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | int16        | yCoordinate            | Vertical value, in design units.                          |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | uint16       + anchorPoint            | Index to glyph contour point.                             +
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Offset16     | xDeviceOffset          + Offset to Device table (non-variable font) /              |
            // |              |                        | VariationIndex table (variable font) for X coordinate,    |
            // |              |                        | from beginning of Anchor table (may be NULL)              |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Offset16     | yDeviceOffset          + Offset to Device table (non-variable font) /              |
            // |              |                        | VariationIndex table (variable font) for Y coordinate,    |
            // |              |                        | from beginning of Anchor table (may be NULL)              |
            // +--------------+------------------------+-----------------------------------------------------------+
            short xCoordinate = reader.ReadInt16();
            short yCoordinate = reader.ReadInt16();
            ushort xDeviceOffset = reader.ReadOffset16();
            ushort yDeviceOffset = reader.ReadOffset16();

            // Only a VariationIndex table has a use. A Device table holds deltas for sizes of a font that does not vary.
            return new AnchorFormat3(
                xCoordinate,
                yCoordinate,
                DeviceTable.LoadVariationIndex(reader, anchorOffset, xDeviceOffset),
                DeviceTable.LoadVariationIndex(reader, anchorOffset, yDeviceOffset));
        }

        // The delta stays fractional, because HarfBuzz sums the unrounded anchors and rounds the result once. Rounding the delta
        // of each anchor first gives other positions, which GposVariationTests shows against HarfBuzz at weights between masters.
        public override AnchorXY GetAnchor(FontMetrics fontMetrics)
            => new(this.XCoordinate + fontMetrics.GetDeviceDelta(this.xVariation), this.YCoordinate + fontMetrics.GetDeviceDelta(this.yVariation));
    }
}
