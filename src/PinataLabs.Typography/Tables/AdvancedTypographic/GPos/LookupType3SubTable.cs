// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

/// <summary>
/// Cursive Attachment Positioning Subtable.
/// Some cursive fonts are designed so that adjacent glyphs join when rendered with their default positioning.
/// However, if positioning adjustments are needed to join the glyphs, a cursive attachment positioning (CursivePos) subtable can describe
/// how to connect the glyphs by aligning two anchor points: the designated exit point of a glyph, and the designated entry point of the following glyph.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gpos#cursive-attachment-positioning-format1-cursive-attachment"/>
/// </summary>
internal static class LookupType3SubTable
{
    public static LookupSubTable Load(BigEndianBinaryReader reader, long offset, LookupFlags lookupFlags)
    {
        reader.Seek(offset, SeekOrigin.Begin);
        ushort posFormat = reader.ReadUInt16();

        return posFormat switch
        {
            1 => LookupType3Format1SubTable.Load(reader, offset, lookupFlags),
            _ => new NotImplementedSubTable(),
        };
    }

    internal sealed class LookupType3Format1SubTable : LookupSubTable
    {
        private readonly CoverageTable coverageTable;
        private readonly EntryExitAnchors[] entryExitAnchors;

        public LookupType3Format1SubTable(CoverageTable coverageTable, EntryExitAnchors[] entryExitAnchors, LookupFlags lookupFlags)
            : base(lookupFlags)
        {
            this.coverageTable = coverageTable;
            this.entryExitAnchors = entryExitAnchors;
        }

        public static LookupType3Format1SubTable Load(BigEndianBinaryReader reader, long offset, LookupFlags lookupFlags)
        {
            // Cursive Attachment Positioning Format1.
            // +--------------------+---------------------------------+------------------------------------------------------+
            // | Type               |  Name                           | Description                                          |
            // +====================+=================================+======================================================+
            // | uint16             | posFormat                       | Format identifier: format = 1                        |
            // +--------------------+---------------------------------+------------------------------------------------------+
            // | Offset16           | coverageOffset                  | Offset to Coverage table,                            |
            // |                    |                                 | from beginning of CursivePos subtable.               |
            // +--------------------+---------------------------------+------------------------------------------------------+
            // | uint16             | entryExitCount                  | Number of EntryExit records.                         |
            // +--------------------+---------------------------------+------------------------------------------------------+
            // | EntryExitRecord    | entryExitRecord[entryExitCount] | Array of EntryExit records, in Coverage index order. |
            // +--------------------+---------------------------------+------------------------------------------------------+
            ushort coverageOffset = reader.ReadOffset16();
            ushort entryExitCount = reader.ReadUInt16();
            var entryExitRecords = new EntryExitRecord[entryExitCount];
            for (int i = 0; i < entryExitCount; i++)
            {
                entryExitRecords[i] = new EntryExitRecord(reader, offset);
            }

            var entryExitAnchors = new EntryExitAnchors[entryExitCount];
            for (int i = 0; i < entryExitCount; i++)
            {
                entryExitAnchors[i] = new EntryExitAnchors(reader, offset, entryExitRecords[i]);
            }

            var coverageTable = CoverageTable.Load(reader, offset + coverageOffset);

            return new LookupType3Format1SubTable(coverageTable, entryExitAnchors, lookupFlags);
        }

        public override bool TryUpdatePosition(
            FontMetrics fontMetrics,
            GPosTable table,
            GlyphPositioningCollection collection,
            LookupFeatures features,
            int index,
            int count)
        {
            if (count <= 1)
            {
                return false;
            }

            // Implements Cursive Attachment Positioning Subtable:
            // https://docs.microsoft.com/en-us/typography/opentype/spec/gpos#lookup-type-3-cursive-attachment-positioning-subtable
            ushort glyphId = collection[index].GlyphId;
            if (glyphId == 0)
            {
                return false;
            }

            // As in HarfBuzz, the next glyph is past the glyphs that the lookup flags skip and the joiners that the lookup skips.
            int nextIndex = new SkippingGlyphIterator(fontMetrics, collection, index, this.LookupFlags, features.InputIgnorables).Next();
            if (nextIndex >= index + count)
            {
                return false;
            }

            ushort nextGlyphId = collection[nextIndex].GlyphId;
            if (nextGlyphId == 0)
            {
                return false;
            }

            // HarfBuzz shapes a right-to-left run of a vertical line, which the layout puts from the bottom of the column
            // to its top, as a top-to-bottom run of its glyphs in reverse. There the exit anchor of the next glyph
            // joins the entry anchor of this one.
            bool horizontal = !collection[index].IsInUprightRun;
            bool reversed = !horizontal && collection[index].Direction == TextDirection.RightToLeft;
            int exitIndex = reversed ? nextIndex : index;
            int entryIndex = reversed ? index : nextIndex;

            int entryCoverage = this.coverageTable.CoverageIndexOf(collection[entryIndex].GlyphId);
            if (entryCoverage < 0)
            {
                return false;
            }

            AnchorTable? entry = this.entryExitAnchors[entryCoverage].EntryAnchor;
            if (entry is null)
            {
                return false;
            }

            int exitCoverage = this.coverageTable.CoverageIndexOf(collection[exitIndex].GlyphId);
            if (exitCoverage < 0)
            {
                return false;
            }

            AnchorTable? exit = this.entryExitAnchors[exitCoverage].ExitAnchor;
            if (exit is null)
            {
                return false;
            }

            GlyphShapingData exitGlyph = collection[exitIndex];
            GlyphShapingData entryGlyph = collection[entryIndex];

            // The delta of a variation instance makes an anchor fractional. As in HarfBuzz, the advance of each glyph takes
            // its anchor rounded on its own, and the offset between the glyphs is the difference of the anchors rounded once.
            AnchorXY exitAnchor = exit.GetAnchor(fontMetrics, exitGlyph, collection);
            AnchorXY entryAnchor = entry.GetAnchor(fontMetrics, entryGlyph, collection);
            (int XCoordinate, int YCoordinate) exitXY = exitAnchor.Round();
            (int XCoordinate, int YCoordinate) entryXY = entryAnchor.Round();

            if (horizontal)
            {
                // Horizontal
                if (exitGlyph.Direction == TextDirection.LeftToRight)
                {
                    exitGlyph.Bounds.Width = exitXY.XCoordinate + exitGlyph.Bounds.X;

                    int delta = entryXY.XCoordinate + entryGlyph.Bounds.X;
                    entryGlyph.Bounds.Width -= delta;
                    entryGlyph.Bounds.X -= delta;
                }
                else
                {
                    int delta = exitXY.XCoordinate + exitGlyph.Bounds.X;
                    exitGlyph.Bounds.Width -= delta;
                    exitGlyph.Bounds.X -= delta;

                    entryGlyph.Bounds.Width = entryXY.XCoordinate + entryGlyph.Bounds.X;
                }
            }
            else
            {
                // Vertical, top to bottom. The advance height goes down the line, against y.
                exitGlyph.Bounds.Height = -(exitXY.YCoordinate + exitGlyph.Bounds.Y - OriginY(collection, exitIndex));

                int delta = entryXY.YCoordinate + entryGlyph.Bounds.Y - OriginY(collection, entryIndex);
                entryGlyph.Bounds.Height += delta;
                entryGlyph.Bounds.Y -= delta;
            }

            // As in HarfBuzz, the first glyph of a chain is its root, or the last one with the RightToLeft flag.
            int child = exitIndex;
            int parent = entryIndex;
            int xOffset = AdvancedTypographicUtils.Round(entryAnchor.XCoordinate - exitAnchor.XCoordinate);
            int yOffset = AdvancedTypographicUtils.Round(entryAnchor.YCoordinate - exitAnchor.YCoordinate);
            if (!this.LookupFlags.HasFlag(LookupFlags.RightToLeft))
            {
                (parent, child) = (child, parent);

                xOffset = -xOffset;
                yOffset = -yOffset;
            }

            // If child was already connected to someone else, walk through its old
            // chain and reverse the link direction, such that the whole tree of its
            // previous connection now attaches to new parent.Watch out for case
            // where new parent is on the path from old chain...
            ReverseCursiveMinorOffset(collection, index, child, horizontal, parent);

            GlyphShapingData c = collection[child];
            c.CursiveAttachment = parent - child;
            if (horizontal)
            {
                c.Bounds.Y = yOffset;
            }
            else
            {
                c.Bounds.X = xOffset + OriginX(collection, child);
            }

            // If parent was attached to child, separate them.
            GlyphShapingData p = collection[parent];
            if (p.CursiveAttachment == -c.CursiveAttachment)
            {
                p.CursiveAttachment = 0;
                if (horizontal)
                {
                    p.Bounds.Y = 0;
                }
                else
                {
                    p.Bounds.X = OriginX(collection, parent);
                }
            }

            return true;
        }

        // HarfBuzz moves the offsets of upright glyphs from their vertical origins to their horizontal origins for
        // GPOS, and a cursive attachment sets and reads them there. The offsets of the layout stay from the vertical
        // origins.
        private static int OriginX(GlyphPositioningCollection collection, int index)
            => AdvancedTypographicUtils.Round(collection.GetMetrics(index).VerticalOrigin.X);

        private static int OriginY(GlyphPositioningCollection collection, int index)
            => AdvancedTypographicUtils.Round(collection.GetMetrics(index).VerticalOrigin.Y);

        private static void ReverseCursiveMinorOffset(
            GlyphPositioningCollection collection,
            int position,
            int i,
            bool horizontal,
            int parent)
        {
            GlyphShapingData c = collection[i];
            int chain = c.CursiveAttachment;
            if (chain == 0)
            {
                return;
            }

            c.CursiveAttachment = 0;

            int j = i + chain;

            // Stop if we see new parent in the chain.
            if (j == parent)
            {
                return;
            }

            ReverseCursiveMinorOffset(collection, position, j, horizontal, parent);

            GlyphShapingData p = collection[j];
            if (horizontal)
            {
                p.Bounds.Y = -c.Bounds.Y;
            }
            else
            {
                p.Bounds.X = OriginX(collection, i) + OriginX(collection, j) - c.Bounds.X;
            }

            p.CursiveAttachment = -chain;
        }
    }
}
