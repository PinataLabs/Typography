// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Diagnostics;
using System.Numerics;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.Unicode.Resources;

namespace PinataLabs.Typography;

/// <summary>
/// Contains supplementary data that allows the shaping of glyphs.
/// </summary>
[DebuggerDisplay("{DebuggerDisplay,nq}")]
internal sealed class GlyphShapingData
{
    // A text has one of these for each character, so the fields are as small as their values allow.
    private CodePoint codePoint;
    private short runScript = -1;
    private sbyte substitutedGlyphClass = -1;
    private sbyte direction;
    private sbyte ligatureComponent = -1;
    private object? shapingEngineInfo;
    private GlyphMetrics[]? metrics;
    private GlyphShapingBounds bounds;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphShapingData"/> class.
    /// </summary>
    public GlyphShapingData(TextRun textRun) => this.TextRun = textRun;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphShapingData"/> class.
    /// </summary>
    /// <param name="data">The data to copy properties from.</param>
    /// <param name="clearFeatures">Whether to clear features.</param>
    public GlyphShapingData(GlyphShapingData data, bool clearFeatures = false)
    {
        this.GlyphId = data.GlyphId;
        this.CodePoint = data.CodePoint;
        this.UnicodePropertiesCodePoint = data.UnicodePropertiesCodePoint;
        this.SubstitutedGlyphClass = data.SubstitutedGlyphClass;
        this.IsUnclassified = data.IsUnclassified;
        this.IsOtherLetter = data.IsOtherLetter;
        this.CodePointCount = data.CodePointCount;
        this.HoldsInsertedGlyph = data.HoldsInsertedGlyph;
        this.SourceOffset = data.SourceOffset;
        this.Cluster = data.Cluster;
        this.Grapheme = data.Grapheme;
        this.Direction = data.Direction;
        this.TextRun = data.TextRun;
        this.LigatureId = data.LigatureId;
        this.IsLigated = data.IsLigated;
        this.LigatureComponent = data.LigatureComponent;
        this.LigatureComponentCount = data.LigatureComponentCount;
        this.MarkAttachment = data.MarkAttachment;
        this.CursiveAttachment = data.CursiveAttachment;
        this.JoinsNext = data.JoinsNext;
        this.IsSubstituted = data.IsSubstituted;
        this.IsDecomposed = data.IsDecomposed;
        this.IsVowelSignPart = data.IsVowelSignPart;
        this.IsInClusterWithVariationSelector = data.IsInClusterWithVariationSelector;
        this.IsMultiplied = data.IsMultiplied;
        this.StretchTile = data.StretchTile;
        this.IsUnhiddenJoiner = data.IsUnhiddenJoiner;
        this.HasVerticalForm = data.HasVerticalForm;
        this.IsInUprightRun = data.IsInUprightRun;
        this.IsShapedInReverse = data.IsShapedInReverse;
        this.RunScript = data.RunScript;
        this.SubstitutionFailed = data.SubstitutionFailed;
        this.SpaceFallback = data.SpaceFallback;
        this.JamoFeature = data.JamoFeature;
        this.shapingEngineInfo = data.shapingEngineInfo switch
        {
            UniversalShapingEngineInfo info => new UniversalShapingEngineInfo(info.Category, info.SyllableType, info.Syllable),
            IndicShapingEngineInfo info => new IndicShapingEngineInfo(info.Category, info.Position, info.SyllableType, info.Syllable),
            MyanmarShapingEngineInfo info => new MyanmarShapingEngineInfo(info.Category, info.Position, info.SyllableType, info.Syllable),
            _ => null,
        };

        if (!clearFeatures)
        {
            this.Features = data.Features;
        }

        this.bounds = data.bounds;
        this.metrics = data.metrics;
        this.LayoutOffset = data.LayoutOffset;
        this.PointSize = data.PointSize;
        this.AdvanceWidth = data.AdvanceWidth;
        this.AdvanceHeight = data.AdvanceHeight;
        this.DrawOffset = data.DrawOffset;
    }

    /// <summary>
    /// Gets or sets the glyph id.
    /// </summary>
    public ushort GlyphId { get; set; }

    /// <summary>
    /// Gets or sets the leading codepoint. Setting it gives the glyph the Unicode properties of the codepoint.
    /// </summary>
    public CodePoint CodePoint
    {
        get => this.codePoint;
        set
        {
            this.codePoint = value;
            this.UnicodePropertiesCodePoint = value;
        }
    }

    /// <summary>
    /// Gets or sets the codepoint whose Unicode properties the glyph has: the general category that makes it a mark,
    /// and the combining class that sorts it. It is <see cref="CodePoint"/>, except for the dotted circle that breaks an
    /// invalid vowel sequence. As in HarfBuzz, that circle has the properties of the character after it.
    /// </summary>
    public CodePoint UnicodePropertiesCodePoint { get; set; }

    /// <summary>
    /// Gets or sets the class that GSUB gave the glyph, which a font without glyph classes takes in place of the class of
    /// its character. As in HarfBuzz, a ligature of components that are not all marks is a ligature glyph, even when its
    /// first component is a mark.
    /// </summary>
    public GlyphClassDef? SubstitutedGlyphClass
    {
        get => this.substitutedGlyphClass < 0 ? null : (GlyphClassDef)this.substitutedGlyphClass;
        set => this.substitutedGlyphClass = (sbyte)(value is GlyphClassDef glyphClass ? (int)glyphClass : -1);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph has no class: the dotted circle of a broken cluster. HarfBuzz
    /// inserts it after it gives each glyph its class, and gives it none, so it is no base, ligature or mark, and no
    /// lookup flag skips it. A ligature gives it a class, and in a font with glyph classes so does any substitution.
    /// </summary>
    public bool IsUnclassified { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph has the general category Lo where the character whose properties
    /// it has is Mn. As in HarfBuzz, a ligature of components that are not all marks takes it in any font, and the glyphs
    /// that a substitution makes of the ligature keep it, whatever class they get.
    /// </summary>
    public bool IsOtherLetter { get; set; }

    /// <summary>
    /// Gets or sets the codepoint count represented by this glyph.
    /// </summary>
    public int CodePointCount { get; set; } = 1;

    /// <summary>
    /// Gets a value indicating whether a shaper inserted the glyph, as a dotted circle, so that it stands for no
    /// character of the text.
    /// </summary>
    public bool IsInserted => this.CodePointCount == 0;

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is one that a shaper inserted or a ligature that took one in, as a
    /// font can make one glyph of a dotted circle and a sign.
    /// </summary>
    public bool HoldsInsertedGlyph { get; set; }

    /// <summary>
    /// Gets or sets the offset, within the input codepoint collection, of the character that the glyph comes from. It
    /// moves with the glyph when a shaper reorders the glyphs, and a glyph that is made from another keeps it. So a
    /// fallback font finds its own glyphs of the character, wherever the shaper put the glyph.
    /// </summary>
    public int SourceOffset { get; set; }

    /// <summary>
    /// Gets or sets the cluster of the glyph, as HarfBuzz keeps it at its default cluster level: the UTF-16 index in
    /// the text of the first character that the glyph stands for. A glyph that a ligature, a reordering or a mark
    /// joins shares the lowest cluster of the glyphs it joins, so the clusters of a run never decrease.
    /// </summary>
    public int Cluster { get; set; }

    /// <summary>
    /// Gets the index in the text of the grapheme cluster of the character that the glyph comes from, as UAX #29
    /// forms it and as <see cref="TextRun"/> counts it. No ligature or reordering changes it. A caller of HarfBuzz
    /// itemizes text by grapheme cluster: a browser takes the orientation of each grapheme cluster in vertical text and a
    /// font for each grapheme cluster. So the glyphs of one grapheme cluster share a run of one orientation, and a
    /// default-ignorable character takes the font of the rest of its grapheme cluster. <see cref="Cluster"/> is the
    /// cluster of HarfBuzz instead, which a ligature or a reordering can widen, and which starts at ZWNJ and joins an
    /// emoji after a letter and ZWJ, where no grapheme cluster does.
    /// </summary>
    public int Grapheme { get; init; }

    /// <summary>
    /// Gets or sets the text direction.
    /// </summary>
    public TextDirection Direction
    {
        get => (TextDirection)this.direction;
        set => this.direction = (sbyte)value;
    }

    /// <summary>
    /// Gets or sets the text run this glyph belongs to.
    /// </summary>
    public TextRun TextRun { get; set; }

    /// <summary>
    /// Gets or sets the id of any ligature this glyph is a member of.
    /// </summary>
    public int LigatureId { get; set; } = 0;

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is ligated.
    /// </summary>
    public bool IsLigated { get; set; } = false;

    /// <summary>
    /// Gets or sets the ligature component index of the glyph. HarfBuzz keeps the component in four bits
    /// (_hb_glyph_info_set_lig_props_for_mark), so the glyph keeps the low four bits, and component 16 becomes 0.
    /// </summary>
    public int LigatureComponent
    {
        get => this.ligatureComponent;
        set => this.ligatureComponent = (sbyte)(value < 0 ? -1 : value & 0x0F);
    }

    /// <summary>
    /// Gets or sets the number of components of the ligature that formed the glyph, as HarfBuzz counts them, which need
    /// not be the number of characters that it holds. It counts while the glyph is a ligature: see
    /// <see cref="Tables.AdvancedTypographic.AdvancedTypographicUtils.GetLigatureComponentCount"/>.
    /// </summary>
    public int LigatureComponentCount { get; set; } = 1;

    /// <summary>
    /// Gets or sets the index of any mark attachment.
    /// </summary>
    public int MarkAttachment { get; set; } = -1;

    /// <summary>
    /// Gets or sets the offset from the glyph to the glyph that it is cursively attached to, or 0 when it is not attached.
    /// </summary>
    public int CursiveAttachment { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the letter of a cursive script joins the next letter in the text. It does
    /// when the joining forms that the shaper gives the two letters join each other, and the caller turned neither form
    /// off. A font without a lookup for a form draws the letters apart, but they still count as joined. A ligature takes
    /// the value of its last letter in the text. A transparent character, such as a mark, joins nothing.
    /// </summary>
    public bool JoinsNext { get; set; }

    /// <summary>
    /// Gets or sets the features of the glyph, which other glyphs can share.
    /// </summary>
    public GlyphFeatures Features { get; set; } = GlyphFeatures.None;

    /// <summary>
    /// Gets a reference to the shaping bounds.
    /// </summary>
    public ref GlyphShapingBounds Bounds => ref this.bounds;

    /// <summary>
    /// Gets or sets a value indicating whether this glyph is the result of a substitution.
    /// </summary>
    public bool IsSubstituted { get; set; }

    /// <summary>
    /// Gets a value indicating whether the glyph is of a default-ignorable character that GSUB did not substitute. As in
    /// HarfBuzz, a lookup can skip such a glyph between the glyphs it matches, and the glyph takes no room after shaping.
    /// </summary>
    public bool IsDefaultIgnorable => !this.IsSubstituted && UnicodeUtility.IsHiddenAfterShaping((uint)this.CodePoint.Value);

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is of a COMBINING GRAPHEME JOINER that keeps no mark from moving
    /// past another. As in HarfBuzz, a lookup may then skip it as any other default-ignorable glyph, in GSUB too.
    /// </summary>
    public bool IsUnhiddenJoiner { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this glyph is the result of a decomposition substitution
    /// </summary>
    public bool IsDecomposed { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is a part of a vowel sign that a shaper split. A part can have the
    /// code point of the whole sign, as the second part of Khmer U+17BE has, so the code point alone does not tell them apart.
    /// </summary>
    public bool IsVowelSignPart { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph was in a cluster with a variation selector when the text was
    /// normalized. As in HarfBuzz, a vowel sign of such a cluster is not split, even after the selector is gone.
    /// </summary>
    public bool IsInClusterWithVariationSelector { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is one of the glyphs that a multiple substitution made of one.
    /// As in HarfBuzz, a ligature that the glyph then forms is not.
    /// </summary>
    public bool IsMultiplied { get; set; }

    /// <summary>
    /// Gets or sets the part that the glyph plays in a glyph that the <c>stch</c> feature stretches.
    /// </summary>
    public StretchTile StretchTile { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this glyph was resolved to a vertical form (the font's
    /// <c>vert</c> substitution or a cmap vertical presentation form). It is only set for <c>Tr</c>
    /// (transform-rotate) codepoints in vertical mixed layout; such glyphs are laid out upright when set
    /// and rotated, with horizontal features and metrics, otherwise.
    /// </summary>
    public bool HasVerticalForm { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the glyph is shaped in a run of upright glyphs: whether the first glyph
    /// of its grapheme cluster is upright. A caller of HarfBuzz takes the orientation of each grapheme cluster before it
    /// shapes the text, so a ligature, a reordering or a fallback font leaves it as it is, and a mark keeps the
    /// orientation of its base.
    /// </summary>
    public bool IsInUprightRun { get; set; }

    /// <summary>
    /// Gets or sets the script of the script run that the glyph had in the text, for a run of a script of its own.
    /// <see cref="Tables.AdvancedTypographic.Shapers.GlyphNormalizer"/> gives it before it sorts the marks of the run, so a
    /// mark of no script of its own that the sort puts first stays in the run, as in HarfBuzz, whose caller splits the
    /// text into runs before HarfBuzz sorts the marks.
    /// </summary>
    public ScriptClass? RunScript
    {
        get => this.runScript < 0 ? null : (ScriptClass)this.runScript;
        set => this.runScript = (short)(value is ScriptClass script ? (int)script : -1);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the run of the glyph is shaped with its clusters in reverse, as HarfBuzz
    /// shapes a horizontal buffer against the direction of its script (<c>hb_ensure_native_direction</c>), so that GSUB
    /// and GPOS see the last cluster of the text first. GSUB sets it for each run. An upright run of a vertical line never
    /// is: it reads from top to bottom in the order of its characters and is shaped as a HarfBuzz top-to-bottom buffer.
    /// </summary>
    public bool IsShapedInReverse { get; set; }

    /// <summary>
    /// Gets the direction that the run of the glyph is shaped in: the opposite of <see cref="Direction"/> for a run that is
    /// shaped in reverse, as HarfBuzz turns the direction of such a buffer for GSUB and GPOS. The features that depend on
    /// the direction, and the mirrored characters, follow <see cref="Direction"/>.
    /// </summary>
    public TextDirection ShapingDirection
        => !this.IsShapedInReverse ? this.Direction
            : this.Direction == TextDirection.LeftToRight ? TextDirection.RightToLeft
            : TextDirection.LeftToRight;

    /// <summary>
    /// Gets or sets a value indicating whether a nested GSUB lookup of the glyph's script run would have gone past
    /// <see cref="AdvancedTypographicUtils.MaxNestingLevel"/>, or past the operation budget of the run. HarfBuzz keeps
    /// the buffer in error, so no GPOS lookup applies to the run either.
    /// </summary>
    public bool SubstitutionFailed { get; set; }

    /// <summary>
    /// Gets or sets the space that this glyph of U+0020 stands for, when the font lacks that space.
    /// </summary>
    public SpaceFallbackKind SpaceFallback { get; set; }

    /// <summary>
    /// Gets or sets the jamo feature, <c>ljmo</c>, <c>vjmo</c> or <c>tjmo</c>, that the Hangul shaper gives the glyph of a
    /// jamo in a syllable that it does not compose. GSUB and GPOS apply only that one of the three to the glyph.
    /// </summary>
    public Tag? JamoFeature { get; set; }

    /// <summary>
    /// Gets or sets the universal shaping information.
    /// </summary>
    public UniversalShapingEngineInfo? UniversalShapingEngineInfo
    {
        get => this.shapingEngineInfo as UniversalShapingEngineInfo;
        set => this.shapingEngineInfo = value;
    }

    /// <summary>
    /// Gets or sets the Indic shaping information.
    /// </summary>
    public IndicShapingEngineInfo? IndicShapingEngineInfo
    {
        get => this.shapingEngineInfo as IndicShapingEngineInfo;
        set => this.shapingEngineInfo = value;
    }

    /// <summary>
    /// Gets or sets the Myanmar shaping information.
    /// </summary>
    public MyanmarShapingEngineInfo? MyanmarShapingEngineInfo
    {
        get => this.shapingEngineInfo as MyanmarShapingEngineInfo;
        set => this.shapingEngineInfo = value;
    }

    /// <summary>
    /// Gets or sets the offset, within the input codepoint collection, of the character that the layout draws the glyph at,
    /// once the glyph has its metrics. A reordering gives the glyphs of a run the offsets of the run in order, so this can
    /// be another character than that of <see cref="SourceOffset"/>.
    /// </summary>
    public int LayoutOffset { get; set; }

    /// <summary>
    /// Gets or sets the size in points of the font that draws the glyph.
    /// </summary>
    public float PointSize { get; set; }

    /// <summary>
    /// Gets or sets the metrics that the font shares: those of the glyph, or those of its color layers, which have the
    /// advances and the offset of the glyph. New metrics give the glyph their advances and offset.
    /// </summary>
    public GlyphMetrics[] Metrics
    {
        get => this.metrics!;
        set
        {
            this.metrics = value;
            this.AdvanceWidth = value[0].AdvanceWidth;
            this.AdvanceHeight = value[0].AdvanceHeight;
            this.DrawOffset = value[0].Offset;
        }
    }

    /// <summary>
    /// Gets or sets the advance along a horizontal line that positioning gives the glyph, in font units.
    /// </summary>
    public int AdvanceWidth { get; set; }

    /// <summary>
    /// Gets or sets the advance down a vertical line that positioning gives the glyph, in font units.
    /// </summary>
    public int AdvanceHeight { get; set; }

    /// <summary>
    /// Gets or sets the offset that positioning gives the glyph from the place that the advances give it, in font units.
    /// </summary>
    public Vector2 DrawOffset { get; set; }

    private string DebuggerDisplay
        => FormattableString
        .Invariant($" {this.GlyphId} : {this.CodePoint.ToDebuggerDisplay()} : {CodePoint.GetScriptClass(this.CodePoint)} : {this.Direction} : {this.TextRun.TextAttributes} : {this.LigatureId} : {this.LigatureComponent} : {this.IsDecomposed}");

    internal string ToDebuggerDisplay() => this.DebuggerDisplay;
}

/// <summary>
/// Represents information required for universal shaping.
/// </summary>
internal sealed class UniversalShapingEngineInfo
{
    public UniversalShapingEngineInfo(string category, string syllableType, int syllable)
    {
        this.Category = category;
        this.SyllableType = syllableType;
        this.Syllable = syllable;
    }

    public string Category { get; set; }

    public string SyllableType { get; }

    public int Syllable { get; }
}

/// <summary>
/// Represents information required for Myanmar shaping.
/// </summary>
internal sealed class MyanmarShapingEngineInfo
{
    public MyanmarShapingEngineInfo(
        MyanmarShaper.Categories category,
        MyanmarShaper.Positions position,
        string syllableType,
        int syllable)
    {
        this.Category = category;
        this.Position = position;
        this.SyllableType = syllableType;
        this.Syllable = syllable;
    }

    public MyanmarShaper.Categories Category { get; set; }

    public MyanmarShaper.Positions Position { get; set; }

    public string SyllableType { get; }

    public int Syllable { get; }
}

internal sealed class IndicShapingEngineInfo
{
    public IndicShapingEngineInfo(
        IndicShapingData.Categories category,
        IndicShapingData.Positions position,
        string syllableType,
        int syllable)
    {
        this.Category = category;
        this.Position = position;
        this.SyllableType = syllableType;
        this.Syllable = syllable;
    }

    public IndicShapingData.Categories Category { get; set; }

    public IndicShapingData.Positions Position { get; set; }

    public string SyllableType { get; }

    public int Syllable { get; }
}
