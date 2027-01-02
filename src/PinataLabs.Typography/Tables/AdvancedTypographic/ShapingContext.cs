// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The inputs that decide how a text run is shaped. It holds no setting that only rendering reads, such as the DPI.
/// </summary>
/// <remarks>
/// Two contexts are equal only when they are one instance, because <see cref="ShapingRunEnumerator"/> ends a run where the
/// instance changes. <see cref="TextRun.SetShapingContexts"/> gives text runs that shape alike one instance.
/// </remarks>
internal sealed class ShapingContext
{
    // One call shapes the text of a context, on one thread.
    private List<(PlanKey Key, ShapePlan Plan)>? plans;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapingContext"/> class for text with the settings of the options.
    /// </summary>
    /// <param name="options">The options of the text.</param>
    public ShapingContext(TextOptions options)
        : this(options, ResolvedFeatures.Of(options), options.Language)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapingContext"/> class for a text run, which can have other features
    /// and another language than the options.
    /// </summary>
    /// <param name="options">The options of the text.</param>
    /// <param name="features">The features of the run.</param>
    /// <param name="language">The language of the run.</param>
    public ShapingContext(TextOptions options, ResolvedFeatures features, Tag? language)
    {
        this.Features = features;
        this.Language = language;
        this.LayoutMode = options.LayoutMode;
        this.HasFallbackFonts = options.FallbackFontFamilies?.Count > 0;
        this.ColorFontSupport = options.ColorFontSupport;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapingContext"/> class for a run that a caller shapes on its own, as
    /// horizontal text with no fallback fonts and plain glyphs.
    /// </summary>
    /// <param name="features">The features of the run.</param>
    /// <param name="language">The language of the run.</param>
    /// <param name="script">The script of the run, or <see langword="null"/> for the scripts of its characters.</param>
    public ShapingContext(ResolvedFeatures features, Tag? language, ScriptClass? script)
    {
        this.Features = features;
        this.Language = language;
        this.Script = script;
        this.LayoutMode = LayoutMode.HorizontalTopBottom;
        this.ColorFontSupport = ColorFontSupport.None;
    }

    private ShapingContext(ShapingContext context, ScriptClass? script)
        : this(context.Features, context.Language, script)
    {
        this.LayoutMode = context.LayoutMode;
        this.HasFallbackFonts = context.HasFallbackFonts;
    }

    /// <summary>
    /// Gets the features that the caller turns on and off, and the kerning mode.
    /// </summary>
    public ResolvedFeatures Features { get; }

    /// <summary>
    /// Gets the OpenType language system, or <see langword="null"/> for the default one.
    /// </summary>
    public Tag? Language { get; }

    /// <summary>
    /// Gets the script of the text, for a caller that shapes one run and knows it. The shapers and the lookups then take
    /// every character as of this script, as HarfBuzz does with the script of its buffer. When it is
    /// <see langword="null"/>, each character has the script that Unicode gives it, and the characters of no script of
    /// their own join the script next to them.
    /// </summary>
    public ScriptClass? Script { get; }

    /// <summary>
    /// Gets the layout mode.
    /// </summary>
    public LayoutMode LayoutMode { get; }

    /// <summary>
    /// Gets a value indicating whether a fallback font can draw a glyph that the font of the text lacks.
    /// </summary>
    public bool HasFallbackFonts { get; }

    /// <summary>
    /// Gets the kinds of color glyphs that the text can take.
    /// </summary>
    public ColorFontSupport ColorFontSupport { get; }

    /// <summary>
    /// Gets a context for plain text of the script that takes the rest from this one. A color glyph in it has no layers.
    /// </summary>
    /// <param name="script">The script, or <see langword="null"/> for the scripts of the characters.</param>
    /// <returns>The context.</returns>
    public ShapingContext ForPlainText(ScriptClass? script) => new(this, script);

    /// <summary>
    /// Gets the shape plan of a run: one shaper for GSUB, GPOS, the <c>kern</c> table and the fallback mark placement. The
    /// first call for a font, a script, a direction and an orientation takes it from the font, or makes it. The runs of
    /// GPOS do not line up with those of GSUB, which end where a text run ends, so each step finds the plan by these and
    /// not by the run.
    /// </summary>
    /// <remarks>
    /// Before <see cref="GlyphSubstitutionCollection.ResolveRunOrientations"/>, no glyph is known to be upright, so an
    /// upright run gets the plan of a run that is not. Only its <see cref="BaseShaper.DisabledFeatureTags"/> apply to both.
    /// </remarks>
    /// <param name="fontMetrics">The font that shapes the run.</param>
    /// <param name="script">The script of the run.</param>
    /// <param name="first">The first glyph of the run, which has the direction and the orientation of the run.</param>
    /// <returns>The plan.</returns>
    public BaseShaper GetPlan(FontMetrics fontMetrics, ScriptClass script, GlyphShapingData first)
    {
        PlanKey key = new(fontMetrics, script, first.Direction, first.IsInUprightRun);
        this.plans ??= new(1);
        foreach ((PlanKey Key, ShapePlan Plan) known in this.plans)
        {
            if (known.Key == key)
            {
                return known.Plan.Shaper;
            }
        }

        ShapePlan plan = fontMetrics.GetShapePlans().Take(script, first.Direction, first.IsInUprightRun, this)
            ?? new(fontMetrics, script, first.Direction, first.IsInUprightRun, this);
        this.plans.Add((key, plan));
        return plan.Shaper;
    }

    /// <summary>
    /// Gives the shape plans back to their fonts once the text is shaped. The text runs of a text that is laid out keep
    /// their contexts.
    /// </summary>
    public void ReleasePlans()
    {
        if (this.plans is null)
        {
            return;
        }

        foreach ((PlanKey key, ShapePlan plan) in this.plans)
        {
            key.Font.GetShapePlans().Return(plan);
        }

        this.plans = null;
    }

    /// <summary>
    /// Gets the script of a character for the shapers: <see cref="Script"/>, or else the script that Unicode gives the
    /// character.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <returns>The script.</returns>
    public ScriptClass GetScriptClass(CodePoint codePoint) => this.Script ?? CodePoint.GetScriptClass(codePoint);

    private readonly record struct PlanKey(FontMetrics Font, ScriptClass Script, TextDirection Direction, bool IsUpright);
}
