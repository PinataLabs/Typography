// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PinataLabs.Typography.Fuzz;

/// <summary>
/// Writes a COLR version 1 table paint by paint, so a test or a seed can build exactly the graph it needs, including a graph
/// that no font tool writes: a paint that names itself, glyphs that name each other, and layers that lead back to a paint
/// above them. The base glyph list, the layer list and the clip list come first, as the offsets of the lists cannot be negative,
/// and the paints follow them, at the positions that <see cref="Reserve"/> gives.
/// </summary>
/// <remarks>
/// An offset from a paint to its child cannot be negative, so a graph that runs back to a paint above goes through the layer
/// list or the base glyph list, whose offsets count from the start of the list. A position is the place of a paint among the
/// paints, and not in the table.
/// </remarks>
internal sealed class ColrTableBytes
{
    /// <summary>
    /// The size of the header of version 1.
    /// </summary>
    public const int HeaderSize = 34;

    private readonly List<byte> paints = [];
    private readonly List<(ushort Glyph, int Paint)> baseGlyphs = [];
    private readonly List<int> layers = [];
    private readonly List<(ushort Start, ushort End, byte[] Box)> clips = [];

    /// <summary>
    /// Reserves room for a paint.
    /// </summary>
    /// <param name="size">The size of the paint.</param>
    /// <returns>The position of the paint.</returns>
    public int Reserve(int size)
    {
        int position = this.paints.Count;
        this.paints.AddRange(new byte[size]);
        return position;
    }

    /// <summary>
    /// Writes bytes at a position that <see cref="Reserve"/> gave.
    /// </summary>
    /// <param name="position">The position in the table.</param>
    /// <param name="bytes">The bytes.</param>
    public void Write(int position, params byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            this.paints[position + i] = bytes[i];
        }
    }

    /// <summary>
    /// Adds a glyph to the base glyph list.
    /// </summary>
    /// <param name="glyph">The base glyph.</param>
    /// <param name="paint">The position of its paint.</param>
    public void AddBaseGlyph(ushort glyph, int paint) => this.baseGlyphs.Add((glyph, paint));

    /// <summary>
    /// Adds a paint to the layer list.
    /// </summary>
    /// <param name="paint">The position of the paint.</param>
    /// <returns>The index of the layer.</returns>
    public int AddLayer(int paint)
    {
        this.layers.Add(paint);
        return this.layers.Count - 1;
    }

    /// <summary>
    /// Adds a clip box of format 1 to the clip list.
    /// </summary>
    /// <param name="start">The first glyph.</param>
    /// <param name="end">The last glyph.</param>
    /// <param name="box">The box as xMin, yMin, xMax, yMax.</param>
    public void AddClip(ushort start, ushort end, (short XMin, short YMin, short XMax, short YMax) box)
    {
        List<byte> bytes = [1];
        foreach (short value in new[] { box.XMin, box.YMin, box.XMax, box.YMax })
        {
            Int16(bytes, value);
        }

        this.clips.Add((start, end, [.. bytes]));
    }

    /// <summary>
    /// Adds a clip box of format 2, which has the variation index base of a box that does not vary.
    /// </summary>
    /// <param name="start">The first glyph.</param>
    /// <param name="end">The last glyph.</param>
    /// <param name="box">The box as xMin, yMin, xMax, yMax.</param>
    public void AddVariableClip(ushort start, ushort end, (short XMin, short YMin, short XMax, short YMax) box)
    {
        this.AddClip(start, end, box);
        (ushort s, ushort e, byte[] bytes) = this.clips[^1];
        bytes[0] = 2;
        this.clips[^1] = (s, e, [.. bytes, 0xFF, 0xFF, 0xFF, 0xFF]);
    }

    /// <summary>
    /// Adds a PaintSolid.
    /// </summary>
    /// <param name="paletteIndex">The palette entry.</param>
    /// <param name="alpha">The alpha.</param>
    /// <returns>The position of the paint.</returns>
    public int AddSolid(ushort paletteIndex, double alpha = 1)
    {
        int position = this.Reserve(5);
        List<byte> bytes = [2];
        UInt16(bytes, paletteIndex);
        Int16(bytes, F2Dot14(alpha));
        this.Write(position, [.. bytes]);
        return position;
    }

    /// <summary>
    /// Writes a PaintGlyph.
    /// </summary>
    /// <param name="position">The position of the paint.</param>
    /// <param name="child">The position of the child paint.</param>
    /// <param name="glyph">The glyph that clips the child.</param>
    public void WriteGlyph(int position, int child, ushort glyph)
    {
        List<byte> bytes = [10];
        Offset24(bytes, child - position);
        UInt16(bytes, glyph);
        this.Write(position, [.. bytes]);
    }

    /// <summary>
    /// Adds a PaintGlyph.
    /// </summary>
    /// <param name="child">The position of the child paint.</param>
    /// <param name="glyph">The glyph that clips the child.</param>
    /// <returns>The position of the paint.</returns>
    public int AddGlyph(int child, ushort glyph)
    {
        int position = this.Reserve(6);
        this.WriteGlyph(position, child, glyph);
        return position;
    }

    /// <summary>
    /// Adds a PaintColrGlyph.
    /// </summary>
    /// <param name="glyph">The glyph whose paint it paints.</param>
    /// <returns>The position of the paint.</returns>
    public int AddColrGlyph(ushort glyph)
    {
        int position = this.Reserve(3);
        List<byte> bytes = [11];
        UInt16(bytes, glyph);
        this.Write(position, [.. bytes]);
        return position;
    }

    /// <summary>
    /// Writes a PaintColrLayers.
    /// </summary>
    /// <param name="position">The position of the paint.</param>
    /// <param name="count">The number of layers.</param>
    /// <param name="first">The index of the first layer in the layer list.</param>
    public void WriteColrLayers(int position, byte count, uint first)
    {
        List<byte> bytes = [1, count];
        UInt32(bytes, first);
        this.Write(position, [.. bytes]);
    }

    /// <summary>
    /// Adds a PaintColrLayers.
    /// </summary>
    /// <param name="count">The number of layers.</param>
    /// <param name="first">The index of the first layer in the layer list.</param>
    /// <returns>The position of the paint.</returns>
    public int AddColrLayers(byte count, uint first)
    {
        int position = this.Reserve(6);
        this.WriteColrLayers(position, count, first);
        return position;
    }

    /// <summary>
    /// Writes a PaintComposite.
    /// </summary>
    /// <param name="position">The position of the paint.</param>
    /// <param name="source">The position of the source paint.</param>
    /// <param name="mode">The composite mode.</param>
    /// <param name="backdrop">The position of the backdrop paint.</param>
    public void WriteComposite(int position, int source, byte mode, int backdrop)
    {
        List<byte> bytes = [32];
        Offset24(bytes, source - position);
        bytes.Add(mode);
        Offset24(bytes, backdrop - position);
        this.Write(position, [.. bytes]);
    }

    /// <summary>
    /// Writes a PaintTranslate.
    /// </summary>
    /// <param name="position">The position of the paint.</param>
    /// <param name="child">The position of the child paint.</param>
    /// <param name="dx">The shift in x.</param>
    /// <param name="dy">The shift in y.</param>
    public void WriteTranslate(int position, int child, short dx, short dy)
    {
        List<byte> bytes = [14];
        Offset24(bytes, child - position);
        Int16(bytes, dx);
        Int16(bytes, dy);
        this.Write(position, [.. bytes]);
    }

    /// <summary>
    /// Adds a PaintTranslate.
    /// </summary>
    /// <param name="child">The position of the child paint.</param>
    /// <param name="dx">The shift in x.</param>
    /// <param name="dy">The shift in y.</param>
    /// <returns>The position of the paint.</returns>
    public int AddTranslate(int child, short dx, short dy)
    {
        int position = this.Reserve(8);
        this.WriteTranslate(position, child, dx, dy);
        return position;
    }

    /// <summary>
    /// Adds a PaintLinearGradient and its color line, which follows it. Each stop has full alpha.
    /// </summary>
    /// <param name="extend">The extend mode.</param>
    /// <param name="stops">The offset of each stop in the F2Dot14 range, and its palette index.</param>
    /// <param name="points">The three points as x0, y0, x1, y1, x2, y2.</param>
    /// <returns>The position of the paint.</returns>
    public int AddLinearGradient(byte extend, (double Offset, ushort PaletteIndex)[] stops, params short[] points)
    {
        int position = this.Reserve(16);
        int colorLine = this.Reserve(3 + (6 * stops.Length));
        List<byte> bytes = [4];
        Offset24(bytes, colorLine - position);
        foreach (short point in points)
        {
            Int16(bytes, point);
        }

        this.Write(position, [.. bytes]);

        bytes = [extend];
        UInt16(bytes, (ushort)stops.Length);
        foreach ((double offset, ushort paletteIndex) in stops)
        {
            Int16(bytes, F2Dot14(offset));
            UInt16(bytes, paletteIndex);
            Int16(bytes, F2Dot14(1));
        }

        this.Write(colorLine, [.. bytes]);
        return position;
    }

    /// <summary>
    /// Writes the table.
    /// </summary>
    /// <returns>The bytes of the table.</returns>
    public byte[] ToArray()
    {
        List<byte> bytes = [];
        int baseGlyphListSize = this.baseGlyphs.Count == 0 ? 0 : 4 + (6 * this.baseGlyphs.Count);
        int layerListSize = this.layers.Count == 0 ? 0 : 4 + (4 * this.layers.Count);
        int clipListSize = this.clips.Count == 0 ? 0 : 5 + (7 * this.clips.Count) + this.clips.Sum(clip => clip.Box.Length);
        int baseGlyphList = baseGlyphListSize == 0 ? 0 : HeaderSize;
        int layerList = layerListSize == 0 ? 0 : HeaderSize + baseGlyphListSize;
        int clipList = clipListSize == 0 ? 0 : HeaderSize + baseGlyphListSize + layerListSize;
        int paintsStart = HeaderSize + baseGlyphListSize + layerListSize + clipListSize;

        // version, numBaseGlyphRecords, baseGlyphRecordsOffset, layerRecordsOffset, numLayerRecords
        UInt16(bytes, 1);
        UInt16(bytes, 0);
        UInt32(bytes, 0);
        UInt32(bytes, 0);
        UInt16(bytes, 0);
        UInt32(bytes, (uint)baseGlyphList);
        UInt32(bytes, (uint)layerList);
        UInt32(bytes, (uint)clipList);
        UInt32(bytes, 0);
        UInt32(bytes, 0);

        if (this.baseGlyphs.Count > 0)
        {
            UInt32(bytes, (uint)this.baseGlyphs.Count);
            foreach ((ushort glyph, int paint) in this.baseGlyphs.OrderBy(g => g.Glyph))
            {
                UInt16(bytes, glyph);
                UInt32(bytes, (uint)(paintsStart + paint - baseGlyphList));
            }
        }

        if (this.layers.Count > 0)
        {
            UInt32(bytes, (uint)this.layers.Count);
            foreach (int paint in this.layers)
            {
                UInt32(bytes, (uint)(paintsStart + paint - layerList));
            }
        }

        if (this.clips.Count > 0)
        {
            // The clip boxes follow the records, and each offset counts from the start of the list.
            bytes.Add(1);
            UInt32(bytes, (uint)this.clips.Count);
            int box = 5 + (7 * this.clips.Count);
            foreach ((ushort start, ushort end, byte[] boxBytes) in this.clips)
            {
                UInt16(bytes, start);
                UInt16(bytes, end);
                Offset24(bytes, box);
                box += boxBytes.Length;
            }

            foreach ((_, _, byte[] boxBytes) in this.clips)
            {
                bytes.AddRange(boxBytes);
            }
        }

        bytes.AddRange(this.paints);
        return [.. bytes];
    }

    private static short F2Dot14(double value) => (short)Math.Round(value * 16384);

    private static void UInt16(List<byte> bytes, ushort value)
    {
        bytes.Add((byte)(value >> 8));
        bytes.Add((byte)value);
    }

    private static void Int16(List<byte> bytes, short value) => UInt16(bytes, (ushort)value);

    private static void UInt32(List<byte> bytes, uint value)
    {
        UInt16(bytes, (ushort)(value >> 16));
        UInt16(bytes, (ushort)value);
    }

    private static void Offset24(List<byte> bytes, int value)
    {
        if (value is < 0 or > 0xFFFFFF)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "An offset of a paint to its child is 24 bits and not negative.");
        }

        bytes.Add((byte)(value >> 16));
        bytes.Add((byte)(value >> 8));
        bytes.Add((byte)value);
    }
}
