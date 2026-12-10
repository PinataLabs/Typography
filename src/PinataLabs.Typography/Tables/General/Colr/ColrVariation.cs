// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// The deltas that the <c>ItemVariationStore</c> of the COLR table gives the <c>Var</c> paints and the variable clip boxes at
/// the normalised coordinates of one instance. The region scalars are computed once, when the instance is made. A
/// <see langword="default"/> value gives every delta as 0, which is the default instance.
/// </summary>
/// <remarks>
/// A field of a <c>Var</c> format has the delta at <c>varIndexBase + n</c> for its <c>n</c>-th variable field, in field order.
/// The index goes through the <c>DeltaSetIndexMap</c> when the table has one, and else its high 16 bits are the outer index
/// of the store and its low 16 bits the inner index. A <c>varIndexBase</c> of <see cref="NoVariation"/> means no deltas. A
/// delta is in the unit of its field: an F2Dot14 field takes it as a count of 1/16384, and a Fixed field as a count of
/// 1/65536, so the reader adds it to the raw value of the field before it converts it.
/// </remarks>
internal readonly struct ColrVariation
{
    /// <summary>
    /// The <c>varIndexBase</c> of a paint whose fields have no deltas.
    /// </summary>
    public const uint NoVariation = 0xFFFFFFFF;

    private readonly ItemVariationScalars scalars;
    private readonly DeltaSetIndexMap? map;
    private readonly bool hasDeltas;

    /// <summary>
    /// Initializes a new instance of the <see cref="ColrVariation"/> struct.
    /// </summary>
    /// <param name="scalars">The region scalars of the store for the coordinates of the instance.</param>
    /// <param name="map">The map from an index to the outer and inner index of a delta, or <see langword="null"/> when the table has none.</param>
    public ColrVariation(in ItemVariationScalars scalars, DeltaSetIndexMap? map)
    {
        this.scalars = scalars;
        this.map = map;

        // An instance that no region reaches, which is the default instance, has no deltas to look up.
        foreach (float scalar in scalars.Regions)
        {
            if (scalar != 0)
            {
                this.hasDeltas = true;
                return;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether every delta is 0, so that a reader can skip the lookups.
    /// </summary>
    public bool IsEmpty => !this.hasDeltas;

    /// <summary>
    /// Gets the delta of a field.
    /// </summary>
    /// <param name="varIndexBase">The <c>varIndexBase</c> of the paint, or <see cref="NoVariation"/>.</param>
    /// <param name="field">The position of the field among the variable fields of the paint, from 0.</param>
    /// <returns>The delta in the unit of the field, which is 0 when there is none.</returns>
    public float GetDelta(uint varIndexBase, int field)
    {
        if (this.IsEmpty || varIndexBase == NoVariation)
        {
            return 0;
        }

        uint index = unchecked(varIndexBase + (uint)field);
        if (this.map is DeltaSetIndexMap indexMap)
        {
            // An index past the last entry takes the last entry, and an index that does not fit in an int is past it.
            return indexMap.TryGet((int)Math.Min(index, int.MaxValue), out int mappedOuter, out int mappedInner)
                ? this.scalars.GetDelta(mappedOuter, mappedInner)
                : 0;
        }

        return this.scalars.GetDelta((int)(index >> 16), (int)(index & 0xFFFF));
    }

    /// <summary>
    /// Reads a 16-bit signed field, the <c>FWORD</c> of the chapter, with its delta.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the field.</param>
    /// <param name="varIndexBase">The <c>varIndexBase</c> of the paint.</param>
    /// <param name="field">The position of the field among the variable fields.</param>
    /// <returns>The value in font units.</returns>
    public float Int16(ReadOnlySpan<byte> data, int position, uint varIndexBase, int field)
        => ColrBytes.Int16(data, position) + this.GetDelta(varIndexBase, field);

    /// <summary>
    /// Reads a 16-bit unsigned field, the <c>UFWORD</c> of the chapter, with its delta.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the field.</param>
    /// <param name="varIndexBase">The <c>varIndexBase</c> of the paint.</param>
    /// <param name="field">The position of the field among the variable fields.</param>
    /// <returns>The value in font units.</returns>
    public float UInt16(ReadOnlySpan<byte> data, int position, uint varIndexBase, int field)
        => ColrBytes.UInt16(data, position) + this.GetDelta(varIndexBase, field);

    /// <summary>
    /// Reads an F2Dot14 field with its delta, which is added before the field is converted.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the field.</param>
    /// <param name="varIndexBase">The <c>varIndexBase</c> of the paint.</param>
    /// <param name="field">The position of the field among the variable fields.</param>
    /// <returns>The value.</returns>
    public float F2Dot14(ReadOnlySpan<byte> data, int position, uint varIndexBase, int field)
        => (ColrBytes.Int16(data, position) + this.GetDelta(varIndexBase, field)) / 16384f;

    /// <summary>
    /// Reads a Fixed (16.16) field with its delta, which is added before the field is converted.
    /// </summary>
    /// <param name="data">The table.</param>
    /// <param name="position">The position of the field.</param>
    /// <param name="varIndexBase">The <c>varIndexBase</c> of the paint.</param>
    /// <param name="field">The position of the field among the variable fields.</param>
    /// <returns>The value.</returns>
    public float Fixed(ReadOnlySpan<byte> data, int position, uint varIndexBase, int field)
        => (ColrBytes.Int32(data, position) + this.GetDelta(varIndexBase, field)) / 65536f;
}
