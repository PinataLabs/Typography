// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections;
using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// An individual shaping stage.
/// A stage holds the features whose lookups are applied together, in LookupList order.
/// It can also contain pre and post processing operations, which run before and after those lookups.
/// </summary>
internal sealed class ShapingStage : IReadOnlyList<PlannedFeature>
{
    private readonly List<PlannedFeature> plannedFeatures;
    private readonly int start;
    private readonly Action<IGlyphShapingCollection, int, int>? preAction;
    private Action<IGlyphShapingCollection, int, int>? postAction;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapingStage"/> class.
    /// </summary>
    /// <param name="plannedFeatures">The features of all the stages of the shaper. This stage has those added from now until the next stage starts.</param>
    /// <param name="preAction">The operation to run before the lookups, or <see langword="null"/> for none.</param>
    public ShapingStage(List<PlannedFeature> plannedFeatures, Action<IGlyphShapingCollection, int, int>? preAction)
    {
        this.plannedFeatures = plannedFeatures;
        this.start = plannedFeatures.Count;
        this.preAction = preAction;
    }

    /// <summary>
    /// Gets the features of the stage, in the order in which the shaper planned them.
    /// </summary>
    public IReadOnlyList<PlannedFeature> Features => this;

    /// <summary>
    /// Gets or sets the GSUB lookups of the features, or <see langword="null"/> before GSUB selects them.
    /// </summary>
    public List<(ushort Index, LookupFeatures Features)>? Lookups { get; set; }

    /// <inheritdoc/>
    public int Count { get; private set; }

    /// <inheritdoc/>
    public PlannedFeature this[int index] => this.plannedFeatures[this.start + index];

    /// <summary>
    /// Adds a feature to the stage, which is the last one of the shaper.
    /// </summary>
    /// <param name="feature">The feature.</param>
    public void AddFeature(PlannedFeature feature)
    {
        this.plannedFeatures.Add(feature);
        this.Count++;
    }

    /// <inheritdoc/>
    public IEnumerator<PlannedFeature> GetEnumerator()
    {
        for (int i = 0; i < this.Count; i++)
        {
            yield return this[i];
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

    public void SetPostAction(Action<IGlyphShapingCollection, int, int> action) => this.postAction = action;

    public void PreProcessFeatures(IGlyphShapingCollection collection, int index, int count)
        => this.preAction?.Invoke(collection, index, count);

    public void PostProcessFeatures(IGlyphShapingCollection collection, int index, int count)
        => this.postAction?.Invoke(collection, index, count);
}
