// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// The glyphs of a run of horizontal text that a <c>kern</c> table kerns, by their place on the line from left to right,
/// as each subtable of HarfBuzz sees them. It keeps the change that the kerning makes to the advance and to the offset of
/// each glyph, by its index in the collection from the start of the run, and the cross-stream chain of HarfBuzz.
/// </summary>
internal ref struct KerningRun
{
    private readonly FontMetrics fontMetrics;
    private readonly GlyphPositioningCollection collection;
    private readonly int start;
    private readonly Span<int> order;
    private readonly Span<int> advances;
    private readonly Span<int> offsets;

    // Whether each glyph, by its place on the line, takes the cross-stream offset of the glyph before it.
    private readonly Span<bool> chained;
    private bool movedAcross;

    public KerningRun(FontMetrics fontMetrics, GlyphPositioningCollection collection, int start, Span<int> order, Span<int> advances, Span<int> offsets, Span<bool> chained)
    {
        this.fontMetrics = fontMetrics;
        this.collection = collection;
        this.start = start;
        this.order = order;
        this.advances = advances;
        this.offsets = offsets;
        this.chained = chained;
        advances.Clear();
        offsets.Clear();
        chained.Clear();
    }

    public readonly int Count => this.order.Length;

    /// <summary>
    /// Gets a value indicating whether a glyph moved along the line.
    /// </summary>
    public bool Kerned { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the glyphs are chained across the line, which HarfBuzz does at the first
    /// cross-stream subtable.
    /// </summary>
    public bool IsChained { get; private set; }

    public readonly ushort GlyphId(int place) => this.collection[this.order[place]].GlyphId;

    public readonly bool IsMark(int place)
        => this.collection.ShouldProcess(this.fontMetrics, this.order[place])
        && AdvancedTypographicUtils.IsMarkGlyph(this.fontMetrics, this.collection[this.order[place]]);

    /// <summary>
    /// Gets whether the glyph at the place belongs to the font and to horizontal text. HarfBuzz does not kern vertical
    /// text with this table. In vertical mixed text a run of rotated glyphs is horizontal text, which HarfBuzz shapes
    /// apart from the upright glyphs around it.
    /// </summary>
    public readonly bool IsKernable(int place)
        => this.collection.ShouldProcess(this.fontMetrics, this.order[place]) && !this.collection[this.order[place]].IsInUprightRun;

    /// <summary>
    /// Splits the value between the two glyphs of a pair. The second glyph also moves by its half, so that it stays in
    /// place within its advance.
    /// </summary>
    public void KernPair(int left, int right, int value)
    {
        int leftHalf = value >> 1;
        int rightHalf = value - leftHalf;
        this.Advance(this.order[left], leftHalf);
        this.Advance(this.order[right], rightHalf);
        this.Offset(this.order[right], rightHalf);
    }

    /// <summary>
    /// Moves the advance and the offset of a glyph by the value, as a kern action of format 1 does.
    /// </summary>
    public void Move(int place, int value)
    {
        if (this.IsKernable(place))
        {
            this.Advance(this.order[place], value);
            this.Offset(this.order[place], value);
        }
    }

    public void Chain()
    {
        this.chained.Fill(true);
        this.IsChained = true;
    }

    /// <summary>
    /// Gives the glyph the cross-stream offset, in place of the one it has.
    /// </summary>
    public void SetCrossStreamOffset(int place, int value)
    {
        int index = this.order[place];
        this.collection.Offset(this.fontMetrics, index, 0, (short)(value - this.GetCrossStreamOffset(index)));
        this.movedAcross = true;
    }

    /// <summary>
    /// Adds to the cross-stream offset of a chained glyph, as a kern action of format 1 does.
    /// </summary>
    public void MoveAcross(int place, int value)
    {
        if (this.chained[place] && this.IsKernable(place))
        {
            this.collection.Offset(this.fontMetrics, this.order[place], 0, (short)value);
            this.movedAcross = true;
        }
    }

    /// <summary>
    /// Takes the glyph out of the chain and its cross-stream offset away.
    /// </summary>
    public void Detach(int place)
    {
        this.chained[place] = false;
        if (this.IsKernable(place))
        {
            this.SetCrossStreamOffset(place, 0);
        }
    }

    /// <summary>
    /// Adds the cross-stream offset of each glyph to the chained glyph after it, as HarfBuzz propagates the offsets of
    /// a cursive chain once a cross-stream subtable has moved a glyph. The offsets add up along the line.
    /// </summary>
    public readonly void PropagateCrossStream()
    {
        if (!this.IsChained || !this.movedAcross)
        {
            return;
        }

        for (int place = 1; place < this.order.Length; place++)
        {
            int index = this.order[place];
            if (this.chained[place] && this.collection.ShouldProcess(this.fontMetrics, index))
            {
                this.collection.Offset(this.fontMetrics, index, 0, (short)this.GetCrossStreamOffset(this.order[place - 1]));
            }
        }
    }

    private readonly int GetCrossStreamOffset(int index) => (int)this.collection.GetMetrics(index).Offset.Y;

    private void Advance(int index, int value)
    {
        this.collection.Advance(this.fontMetrics, index, (short)value);
        this.advances[index - this.start] += value;
        this.Kerned = true;
    }

    private void Offset(int index, int value)
    {
        this.collection.Offset(this.fontMetrics, index, (short)value, 0);
        this.offsets[index - this.start] += value;
        this.Kerned = true;
    }
}
