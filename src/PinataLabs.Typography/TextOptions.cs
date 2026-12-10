// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Provides configuration options for rendering and shaping text.
/// </summary>
public class TextOptions
{
    private float dpi = 72F;
    private float lineSpacing = 1F;
    private Font? font;
    private IReadOnlyList<ShapingFeature> features = [];
    private IReadOnlyDictionary<Tag, HyphenationPatterns> hyphenationPatterns = new Dictionary<Tag, HyphenationPatterns>();
    private ResolvedFeatures? resolvedFeatures;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextOptions"/> class.
    /// </summary>
    /// <param name="font">The font.</param>
    public TextOptions(Font font) => this.Font = font;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextOptions"/> class from properties
    /// copied from the given instance.
    /// </summary>
    /// <param name="options">The options whose properties are copied into this instance.</param>
    public TextOptions(TextOptions options)
    {
        this.Font = options.Font;
        this.FallbackFontFamilies = new List<FontFamily>(options.FallbackFontFamilies ?? []);
        this.TabWidth = options.TabWidth;
        this.HintingMode = options.HintingMode;
        this.Dpi = options.Dpi;
        this.LineSpacing = options.LineSpacing;
        this.Origin = options.Origin;
        this.WrappingLength = options.WrappingLength;
        this.WordBreaking = options.WordBreaking;
        this.Hyphens = options.Hyphens;
        this.HyphenationPatterns = options.HyphenationPatterns;
        this.TextDirection = options.TextDirection;
        this.TextAlignment = options.TextAlignment;
        this.TextJustification = options.TextJustification;
        this.HorizontalAlignment = options.HorizontalAlignment;
        this.VerticalAlignment = options.VerticalAlignment;
        this.LayoutMode = options.LayoutMode;
        this.KerningMode = options.KerningMode;
        this.ColorFontSupport = options.ColorFontSupport;
        this.ColorPalette = options.ColorPalette;
        this.FeatureTags = new List<Tag>(options.FeatureTags ?? []);
        this.TextRuns = new List<TextRun>(options.TextRuns ?? []);
        this.Script = options.Script;
        this.Features = new List<ShapingFeature>(options.Features);
        this.Language = options.Language;
    }

    /// <summary>
    /// Gets or sets the font.
    /// </summary>
    public Font Font
    {
        get => this.font!;
        set
        {
            ArgumentNullException.ThrowIfNull(value, nameof(this.Font));
            this.font = value;
        }
    }

    /// <summary>
    /// Gets or sets the collection of fallback font families to use when
    /// a specific glyph is missing from <see cref="Font"/>.
    /// </summary>
    public IReadOnlyList<FontFamily> FallbackFontFamilies { get; set; } = [];

    /// <summary>
    /// Gets or sets the DPI (Dots Per Inch) to render/measure the text at.
    /// <para/>
    /// Defaults to 72.
    /// </summary>
    public float Dpi
    {
        get => this.dpi;

        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0, nameof(this.Dpi));
            this.dpi = value;
        }
    }

    /// <summary>
    /// Gets or sets the width of the tab. Measured as the distance in spaces (U+0020).
    /// </summary>
    /// <remarks>
    /// If value is -1 then the font default tab width is used.
    /// </remarks>
    public float TabWidth { get; set; } = -1F;

    /// <summary>
    /// Gets or sets a value indicating whether to apply hinting - The use of mathematical instructions
    /// to adjust the display of an outline font so that it lines up with a rasterized grid.
    /// </summary>
    public HintingMode HintingMode { get; set; }

    /// <summary>
    /// Gets or sets the line spacing. Applied as a multiple of the line height.
    /// <para/>
    /// Defaults to 1.
    /// </summary>
    public float LineSpacing
    {
        get => this.lineSpacing;

        set
        {
            if (value == 0)
            {
                throw new ArgumentException("Value must not be equal to 0.", nameof(this.LineSpacing));
            }

            this.lineSpacing = value;
        }
    }

    /// <summary>
    /// Gets or sets the rendering origin.
    /// </summary>
    public Vector2 Origin { get; set; } = Vector2.Zero;

    /// <summary>
    /// Gets or sets the length in pixel units (px) at which text will automatically wrap onto a new line.
    /// This property also affects the width or height (depending on the <see cref="LayoutMode"/>) of the text box
    /// for alignment of text.
    /// </summary>
    /// <remarks>
    /// If value is -1 then wrapping is disabled.
    /// </remarks>
    public float WrappingLength { get; set; } = -1F;

    /// <summary>
    /// Gets or sets the word breaking mode to use when wrapping text.
    /// </summary>
    public WordBreaking WordBreaking { get; set; }

    /// <summary>
    /// Gets or sets whether a line that breaks after a soft hyphen (U+00AD), or inside a word at a place that the
    /// <see cref="HyphenationPatterns"/> allow, shows a hyphen, as CSS <c>hyphens</c> does.
    /// The default is <see cref="Hyphens.Manual"/>, the initial value of CSS.
    /// </summary>
    /// <remarks>
    /// With <see cref="Hyphens.Manual"/> or <see cref="Hyphens.Auto"/> the hyphen is a glyph of the font of the word
    /// before the break, shaped with the script, direction, features and language of that word. It counts toward the
    /// length of the line when the line is fitted to <see cref="WrappingLength"/>, the measuring methods include it, and
    /// its glyph has the <see cref="GlyphType"/> <see cref="GlyphType.Hyphen"/>. Its text index is that of the soft
    /// hyphen, or, where <see cref="Hyphens.Auto"/> broke the word and there is none, that of the last letter of the
    /// word before the hyphen. A font with neither U+2010 nor U+002D shows no hyphen. <see cref="Hyphens.Auto"/> breaks no
    /// word where no glyph starts, such as inside a ligature, and no text that has no <see cref="WrappingLength"/>. <see cref="Hyphens.None"/> lays the text out as 1.0.x did.
    /// </remarks>
    public Hyphens Hyphens { get; set; } = Hyphens.Manual;

    /// <summary>
    /// Gets or sets the hyphenation patterns of the languages of the text, by the tag of the OpenType language system,
    /// such as <c>Tag.Parse("ENG ")</c>. <see cref="Hyphens.Auto"/> breaks a word at the places that the patterns of its
    /// language allow, where the language is the <see cref="TextRun.Language"/> of its text run or else
    /// <see cref="Language"/>. A word whose language has no entry, or has none, breaks at its soft hyphens only. The
    /// default has no entry: the package ships no patterns, so the caller loads them with
    /// <see cref="HyphenationPatterns.Load"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public IReadOnlyDictionary<Tag, HyphenationPatterns> HyphenationPatterns
    {
        get => this.hyphenationPatterns;
        set
        {
            ArgumentNullException.ThrowIfNull(value, nameof(this.HyphenationPatterns));
            this.hyphenationPatterns = value;
        }
    }

    /// <summary>
    /// Gets or sets the base (paragraph) direction of the text.
    /// The Unicode Bidirectional Algorithm is always applied, so runs of the other direction keep their own order.
    /// A paragraph separator, such as a line feed, ends a paragraph, and with <see cref="TextDirection.Auto"/> each
    /// paragraph takes the direction of its own first strong character. Each line is ordered and aligned in the direction
    /// of its paragraph, so <see cref="TextAlignment.Start"/> puts the lines of a right-to-left paragraph at the right.
    /// <see cref="LayoutMode.VerticalLeftRight"/> and <see cref="LayoutMode.VerticalRightLeft"/> lay every glyph upright,
    /// and, as CSS <c>text-orientation: upright</c>, read every character as left to right, so the text goes down the
    /// column in the order of its characters and this direction has no effect. In vertical mixed text an upright glyph
    /// also reads down the column in that order, and the sideways glyphs keep the order of the bidirectional algorithm.
    /// </summary>
    public TextDirection TextDirection { get; set; } = TextDirection.Auto;

    /// <summary>
    /// Gets or sets the text alignment of the text within the box.
    /// </summary>
    public TextAlignment TextAlignment { get; set; }

    /// <summary>
    /// Gets or sets the justification of the text within the box.
    /// </summary>
    public TextJustification TextJustification { get; set; }

    /// <summary>
    /// Gets or sets the horizontal alignment of the text box.
    /// </summary>
    public HorizontalAlignment HorizontalAlignment { get; set; }

    /// <summary>
    /// Gets or sets the vertical alignment of the text box.
    /// </summary>
    public VerticalAlignment VerticalAlignment { get; set; }

    /// <summary>
    /// Gets or sets the layout mode for the text lines.
    /// </summary>
    public LayoutMode LayoutMode { get; set; }

    /// <summary>
    /// Gets or sets the kerning mode indicating whether to apply kerning (character spacing adjustments)
    /// to the glyph positions from information found within the font.
    /// </summary>
    public KerningMode KerningMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to enable various color font formats. The default is
    /// <see cref="ColorFontSupport.MicrosoftColrFormat"/> and <see cref="ColorFontSupport.ColrV1"/>. With
    /// <see cref="ColorFontSupport.MicrosoftColrFormat"/> alone the library ignores the COLR version 1 records of a font.
    /// </summary>
    public ColorFontSupport ColorFontSupport { get; set; } = ColorFontSupport.MicrosoftColrFormat | ColorFontSupport.ColrV1;

    /// <summary>
    /// Gets or sets the CPAL palette that colors the layers of color glyphs. The default is palette 0.
    /// A font that has no palette of the choice uses palette 0, and the choice has no effect when
    /// <see cref="ColorFontSupport"/> is <see cref="ColorFontSupport.None"/>.
    /// </summary>
    public ColorPalette ColorPalette { get; set; }

    /// <summary>
    /// Gets or sets the collection of additional feature tags to apply during glyph shaping.
    /// </summary>
    /// <remarks>
    /// In <see cref="LayoutMode.VerticalMixedLeftRight"/> and <see cref="LayoutMode.VerticalMixedRightLeft"/>
    /// layouts the <c>vrt2</c> feature is only applied to upright glyphs. Its glyphs are pre-rotated, and
    /// sideways glyphs are already rotated by the layout engine.
    /// </remarks>
    public IReadOnlyList<Tag> FeatureTags { get; set; } = [];

    /// <summary>
    /// Gets or sets the OpenType features that the shaping turns on or off, such as <c>-liga</c> or <c>+tnum</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The features of a grapheme are <see cref="FeatureTags"/>, each turned on, then these, then the
    /// <see cref="TextRun.Features"/> of the run that covers it. When a tag is listed more than once, the last entry
    /// counts. A shaper still turns on the features that its script needs unless one of these turns them off.
    /// </para>
    /// <para>
    /// <see cref="KerningMode"/> applies first, and a <c>kern</c> entry here or in <see cref="TextRun.Features"/> overrides
    /// it: <c>-kern</c> turns kerning off, also the <c>kern</c> table, and <c>+kern</c> turns it on when
    /// <see cref="KerningMode"/> is <see cref="KerningMode.None"/>. CSS takes the same order for
    /// <c>font-feature-settings</c> and <c>font-kerning</c>. A <c>kern</c> tag in <see cref="FeatureTags"/> does not
    /// override it.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public IReadOnlyList<ShapingFeature> Features
    {
        get => this.features;
        set
        {
            ArgumentNullException.ThrowIfNull(value, nameof(this.Features));
            this.features = value;
        }
    }

    /// <summary>
    /// Gets or sets the tag of the OpenType language system of the text, such as <c>Tag.Parse("TRK ")</c>. The lookups of
    /// the language system of the font for the script apply, and the default language system when the font has none for
    /// this tag. <see langword="null"/>, the default, is the default language system. <see cref="TextRun.Language"/>
    /// overrides it for a run.
    /// </summary>
    public Tag? Language { get; set; }

    /// <summary>
    /// Gets or sets an optional collection of text runs to apply to the body of text.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Runs are normalised before layout and the caller's instances are never modified.
    /// <see cref="TextRun.Start"/> and <see cref="TextRun.End"/> are clamped to the grapheme count of the text.
    /// Runs that are empty after clamping (zero length, inverted, or entirely past the end) are dropped.
    /// </para>
    /// <para>
    /// Where runs overlap or nest, the run later in the list wins inside the overlap and the earlier run
    /// resumes after it, like nested CSS spans. Start order does not matter, and runs with equal starts are
    /// ordered by their position in the list. Graphemes not covered by any run use <see cref="Font"/>.
    /// </para>
    /// </remarks>
    public IReadOnlyList<TextRun> TextRuns { get; set; } = [];

    /// <summary>
    /// Gets or sets the script of the text, for a caller that shapes one run and knows it. The shapers and the lookups
    /// then take every character as of this script, as HarfBuzz does with the script of its buffer. When it is
    /// <see langword="null"/>, each character has the script that Unicode gives it, and the characters of no script of
    /// their own join the script next to them.
    /// </summary>
    internal ScriptClass? Script { get; set; }

    /// <summary>
    /// Gets the features that the shaping turns on and off, and the kerning mode that follows from them. The options of
    /// <see cref="ForShaping"/> keep them, and other options resolve them on each call.
    /// </summary>
    internal ResolvedFeatures ResolvedFeatures => this.resolvedFeatures ?? ResolvedFeatures.Of(this);

    /// <summary>
    /// Gets a copy of these options that shapes text with other features and language, and keeps the features resolved.
    /// The copy shares the lists of these options, such as <see cref="TextRuns"/>, and nothing changes them while it
    /// shapes.
    /// </summary>
    /// <param name="features">The features of the copy.</param>
    /// <param name="language">The language of the copy.</param>
    /// <param name="resolvedFeatures">The features of the copy, resolved.</param>
    /// <returns>The copy.</returns>
    internal TextOptions ForShaping(IReadOnlyList<ShapingFeature> features, Tag? language, ResolvedFeatures resolvedFeatures)
    {
        TextOptions copy = (TextOptions)this.MemberwiseClone();
        copy.features = features;
        copy.Language = language;
        copy.resolvedFeatures = resolvedFeatures;
        return copy;
    }

    /// <summary>
    /// Gets the script of a character for the shapers: the script of the text when it has one, and otherwise the
    /// script that Unicode gives the character.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <returns>The script.</returns>
    internal ScriptClass GetScriptClass(CodePoint codePoint) => this.Script ?? CodePoint.GetScriptClass(codePoint);
}
