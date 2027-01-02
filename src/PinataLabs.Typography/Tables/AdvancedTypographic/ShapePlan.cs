// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The shaper that planned a run, with everything that its plan depends on apart from the font.
/// </summary>
internal sealed class ShapePlan
{
    private readonly ScriptClass script;
    private readonly TextDirection direction;
    private readonly bool isUpright;
    private readonly Tag? language;
    private readonly LayoutMode layoutMode;
    private readonly ResolvedFeatures features;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapePlan"/> class.
    /// </summary>
    /// <param name="fontMetrics">The font that shapes the run.</param>
    /// <param name="script">The script of the run.</param>
    /// <param name="direction">The direction of the run.</param>
    /// <param name="isUpright">Whether the glyphs of the run are upright in vertical text.</param>
    /// <param name="context">The shaping context of the run.</param>
    public ShapePlan(FontMetrics fontMetrics, ScriptClass script, TextDirection direction, bool isUpright, ShapingContext context)
    {
        this.script = script;
        this.direction = direction;
        this.isUpright = isUpright;
        this.language = context.Language;
        this.layoutMode = context.LayoutMode;
        this.features = context.Features;
        this.Shaper = ShaperFactory.Create(script, fontMetrics.GetGSubTable().GetScriptTag(script), context, isUpright);
    }

    /// <summary>
    /// Gets the shaper. It changes while it shapes, so one call at a time uses it.
    /// </summary>
    public BaseShaper Shaper { get; }

    /// <summary>
    /// Gets a value indicating whether the plan is that of a run, in the font of the plan.
    /// </summary>
    /// <param name="script">The script of the run.</param>
    /// <param name="direction">The direction of the run.</param>
    /// <param name="isUpright">Whether the glyphs of the run are upright in vertical text.</param>
    /// <param name="context">The shaping context of the run.</param>
    /// <returns><see langword="true"/> if the plan is that of the run.</returns>
    public bool IsFor(ScriptClass script, TextDirection direction, bool isUpright, ShapingContext context)
        => this.script == script
        && this.direction == direction
        && this.isUpright == isUpright
        && this.language == context.Language
        && this.layoutMode == context.LayoutMode
        && this.features.EqualsInOrder(context.Features);
}
