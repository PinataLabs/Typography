// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

internal abstract class BaseShaper
{
    /// <summary>
    /// Gets a value indicating whether <see cref="Plan"/> has planned the features. A later call only assigns them to
    /// glyphs, so it must find no feature that is not planned.
    /// </summary>
    protected bool IsPlanned { get; private set; }

    public ScriptClass ScriptClass { get; protected set; }

    public MarkZeroingMode MarkZeroingMode { get; protected set; }

    /// <summary>
    /// Gets the tags of the features whose lookups do not apply: those that the caller turned off, and those that the
    /// shaper turns off whatever the caller asks for, without those that the shaper turns on.
    /// </summary>
    public abstract IReadOnlyList<Tag> DisabledFeatureTags { get; }

    /// <summary>
    /// Plans the features on the first call, and assigns them to each glyph of a run. Every run that the shaper is the
    /// plan of calls it, for GSUB and for GPOS.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    public void Plan(IGlyphShapingCollection collection, int index, int count)
    {
        int collectionCount = collection.Count;

        this.PlanPreprocessingFeatures(collection, index, count);

        RecalculateCount(collection, ref collectionCount, ref count);

        this.PlanFeatures(collection, index, count);

        RecalculateCount(collection, ref collectionCount, ref count);

        this.PlanPostprocessingFeatures(collection, index, count);

        RecalculateCount(collection, ref collectionCount, ref count);

        // Planning changes neither the glyphs nor their features, so the glyphs take the planned features in one step.
        this.AssignPlannedFeatures(collection);

        // HarfBuzz sets up the masks of the automatic fractions before those of the shaper, for every shaper.
        this.AssignAutomaticFractions(collection, index, count);
        this.AssignFeatures(collection, index, count);
        this.IsPlanned = true;
    }

    /// <summary>
    /// Assigns the features to each glyph within the collection.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    protected abstract void PlanFeatures(IGlyphShapingCollection collection, int index, int count);

    /// <summary>
    /// Assigns the preprocessing features to each glyph within the collection.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    protected abstract void PlanPreprocessingFeatures(IGlyphShapingCollection collection, int index, int count);

    /// <summary>
    /// Assigns the postprocessing features to each glyph within the collection.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    protected abstract void PlanPostprocessingFeatures(IGlyphShapingCollection collection, int index, int count);

    /// <summary>
    /// Assigns the shaper specific substitution features to each glyph within the collection.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    protected virtual void AssignFeatures(IGlyphShapingCollection collection, int index, int count)
    {
    }

    /// <summary>
    /// Assigns the fraction features to the decimal digits around each fraction slash within the collection.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the elements to assign.</param>
    /// <param name="count">The number of elements to assign.</param>
    protected abstract void AssignAutomaticFractions(IGlyphShapingCollection collection, int index, int count);

    public abstract IReadOnlyList<ShapingStage> GetShapingStages();

    /// <summary>
    /// Gets the features of every shaping stage, in the order of the stages.
    /// </summary>
    /// <returns>The features.</returns>
    public abstract IReadOnlyList<PlannedFeature> GetPlannedFeatures();

    /// <summary>
    /// Assigns to the glyphs the features that the planning methods gave them.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    protected abstract void AssignPlannedFeatures(IGlyphShapingCollection collection);

    private static void RecalculateCount(IGlyphShapingCollection collection, ref int oldCount, ref int count)
    {
        // If the collection has changed size we need to recalculate the count.
        int delta = collection.Count - oldCount;
        count += delta;
        oldCount += delta;
    }
}
