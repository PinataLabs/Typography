// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Tables.Variations;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Represents a font face with metrics, which is a set of glyphs with a specific style (regular, italic, bold etc).
/// </summary>
public abstract class FontMetrics
{
    internal FontMetrics()
    {
    }

    /// <summary>
    /// Gets the basic description of the face.
    /// </summary>
    public abstract FontDescription Description { get; }

    /// <summary>
    /// Gets the number of font units per EM square for this face.
    /// </summary>
    public abstract ushort UnitsPerEm { get; }

    /// <summary>
    /// Gets the scale factor that is applied to all glyphs in this face.
    /// Calculated as 72 * <see cref="UnitsPerEm"/> so that 1pt = 1px.
    /// </summary>
    public abstract float ScaleFactor { get; }

    /// <summary>
    /// Gets the metrics specific to horizontal text.
    /// </summary>
    public abstract HorizontalMetrics HorizontalMetrics { get; }

    /// <summary>
    /// Gets the metrics specific to vertical text.
    /// </summary>
    public abstract VerticalMetrics VerticalMetrics { get; }

    /// <summary>
    /// Gets the recommended horizontal size in font design units for subscripts for this font.
    /// </summary>
    public abstract short SubscriptXSize { get; }

    /// <summary>
    /// Gets the recommended vertical size in font design units for subscripts for this font.
    /// </summary>
    public abstract short SubscriptYSize { get; }

    /// <summary>
    /// Gets the recommended horizontal offset in font design units for subscripts for this font.
    /// </summary>
    public abstract short SubscriptXOffset { get; }

    /// <summary>
    /// Gets the recommended vertical offset in font design units for subscripts for this font.
    /// </summary>
    public abstract short SubscriptYOffset { get; }

    /// <summary>
    /// Gets the recommended horizontal size in font design units for superscripts for this font.
    /// </summary>
    public abstract short SuperscriptXSize { get; }

    /// <summary>
    /// Gets the recommended vertical size in font design units for superscripts for this font.
    /// </summary>
    public abstract short SuperscriptYSize { get; }

    /// <summary>
    /// Gets the recommended horizontal offset in font design units for superscripts for this font.
    /// </summary>
    public abstract short SuperscriptXOffset { get; }

    /// <summary>
    /// Gets the recommended vertical offset in font design units for superscripts for this font.
    /// </summary>
    public abstract short SuperscriptYOffset { get; }

    /// <summary>
    /// Gets thickness of the strikeout stroke in font design units.
    /// </summary>
    public abstract short StrikeoutSize { get; }

    /// <summary>
    /// Gets the position of the top of the strikeout stroke relative to the baseline in font design units.
    /// </summary>
    public abstract short StrikeoutPosition { get; }

    /// <summary>
    /// Gets the suggested distance of the top of the underline from the baseline (negative values indicate below baseline).
    /// </summary>
    public abstract short UnderlinePosition { get; }

    /// <summary>
    /// Gets the suggested values for the underline thickness. In general, the underline thickness should match the thickness of
    /// the underscore character (U+005F LOW LINE), and should also match the strikeout thickness, which is specified in the OS/2 table.
    /// </summary>
    public abstract short UnderlineThickness { get; }

    /// <summary>
    /// Gets the italic angle in counter-clockwise degrees from the vertical. Zero for upright text, negative for text that leans to the right (forward).
    /// </summary>
    public abstract float ItalicAngle { get; }

    /// <summary>
    /// Gets the values that a PDF font descriptor is written from. See <see cref="FontDescriptorMetrics"/>.
    /// </summary>
    public abstract FontDescriptorMetrics DescriptorMetrics { get; }

    /// <summary>
    /// Gets the embedding permissions that the <c>fsType</c> field of the <c>OS/2</c> table gives.
    /// </summary>
    public abstract FontEmbeddingPermissions EmbeddingPermissions { get; }

    /// <summary>
    /// Gets the variation axes of the font, in the order of its <c>fvar</c> table. The list is empty for a static font,
    /// and for a variable font whose <c>fvar</c> table is malformed, which loads as a static font.
    /// </summary>
    public abstract IReadOnlyList<FontVariationAxis> VariationAxes { get; }

    /// <summary>
    /// Gets the instances that the font names in its <c>fvar</c> table. The list is empty for a static font.
    /// To draw a named instance, pass its <see cref="FontNamedInstance.Variations"/> to
    /// <see cref="FontFamily.CreateFont"/>.
    /// </summary>
    public abstract IReadOnlyList<FontNamedInstance> NamedInstances { get; }

    /// <summary>
    /// Gets the user coordinates of this instance, one for each axis in the order of <see cref="VariationAxes"/>.
    /// The list is empty for a static font, and the default of each axis for the face of a variable font.
    /// Requests whose values normalise to the same coordinates share one instance, which gives the values of the request
    /// that made it, each clamped to the range of its axis.
    /// </summary>
    public abstract IReadOnlyList<FontVariation> Variations { get; }

    /// <summary>
    /// Gets the normalised coordinates of this instance. A face is at the coordinates 0 on every axis.
    /// </summary>
    internal virtual NormalizedCoordinates Coordinates => this.Description.Fvar?.DefaultCoordinates ?? default;

    /// <summary>
    /// Gets the face that this instance varies, as <see cref="FontFamily.Faces"/> lists it. A face is its own face.
    /// A face that a file holds is the <see cref="FileFontMetrics"/> that knows the path.
    /// </summary>
    internal virtual FontMetrics Face => this;

    /// <summary>
    /// Gets the metrics that the glyph metrics of this font refer to in <see cref="GlyphMetrics.FontMetrics"/>: these
    /// metrics, or those that a font file loads when it is first used.
    /// </summary>
    internal abstract StreamFontMetrics StreamMetrics { get; }

    /// <summary>
    /// Gets the specified glyph id matching the codepoint.
    /// </summary>
    /// <param name="codePoint">The codepoint.</param>
    /// <param name="glyphId">
    /// When this method returns, contains the glyph id associated with the specified codepoint,
    /// if the codepoint is found; otherwise, <value>0</value>.
    /// This parameter is passed uninitialized.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the face contains a glyph for the specified codepoint; otherwise, <see langword="false"/>.
    /// </returns>
    internal abstract bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId);

    /// <summary>
    /// Gets the variation instance of the face at some coordinates. Two requests for the same coordinates give the same
    /// object while one of them is alive. The coordinates 0 on every axis give the face itself.
    /// </summary>
    /// <param name="coordinates">The normalised coordinates of the instance.</param>
    /// <param name="userCoordinates">
    /// The user coordinates that the request normalised to <paramref name="coordinates"/>, one for each axis. They
    /// are the values that <see cref="Variations"/> reports when the call makes the instance. When another request
    /// that gives the same coordinates made the instance first, they are that request's values.
    /// </param>
    /// <returns>The instance.</returns>
    internal abstract FontMetrics GetInstance(NormalizedCoordinates coordinates, ReadOnlySpan<double> userCoordinates);

    /// <summary>
    /// Gets the glyph of a character and the variation selector after it, which the format 14 subtable of the cmap table
    /// maps. The glyph of a sequence that the subtable maps to the default glyph is the glyph of the character.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <param name="selector">The variation selector.</param>
    /// <param name="glyphId">When this method returns, the glyph of the sequence, or 0.</param>
    /// <returns><see langword="true"/> if the face has a glyph for the sequence; otherwise, <see langword="false"/>.</returns>
    internal abstract bool TryGetVariationGlyph(CodePoint codePoint, CodePoint selector, out ushort glyphId);

    /// <summary>
    /// Tries to get the glyph class for a given glyph id.
    /// The font needs to have a GDEF table defined.
    /// </summary>
    /// <param name="glyphId">The glyph identifier.</param>
    /// <param name="glyphClass">The glyph class.</param>
    /// <returns>true, if the glyph class could be retrieved.</returns>
    internal abstract bool TryGetGlyphClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? glyphClass);

    /// <summary>
    /// Tries to get the mark attachment class for a given glyph id.
    /// The font needs to have a GDEF table defined.
    /// </summary>
    /// <param name="glyphId">The glyph identifier.</param>
    /// <param name="markAttachmentClass">The mark attachment class.</param>
    /// <returns>true, if the mark attachment class could be retrieved.</returns>
    internal abstract bool TryGetMarkAttachmentClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? markAttachmentClass);

    /// <summary>
    /// Gets a value indicating whether a mark glyph set of the GDEF table has a glyph.
    /// A font without the set has no glyph in it.
    /// </summary>
    /// <param name="markGlyphSet">The zero-based index of the mark glyph set.</param>
    /// <param name="glyphId">The glyph identifier.</param>
    /// <returns><see langword="true"/> if the set has the glyph.</returns>
    internal abstract bool IsInMarkGlyphSet(ushort markGlyphSet, ushort glyphId);

    /// <summary>
    /// Gets the palettes of the CPAL table, which <see cref="TextOptions.ColorPalette"/> chooses from.
    /// </summary>
    /// <param name="culture">
    /// The culture of the palette names. A name in another language falls back to US English, then to the first name
    /// of the font. <see langword="null"/> is the invariant culture, which gives US English.
    /// </param>
    /// <returns>The palettes in index order. The list is empty when the font has no CPAL table.</returns>
    public abstract IReadOnlyList<FontColorPalette> GetColorPalettes(CultureInfo? culture = null);

    /// <summary>
    /// Gets the names of the palette entries. CPAL gives one label to each entry, and every palette shares it.
    /// </summary>
    /// <param name="culture">The culture of the names, as for <see cref="GetColorPalettes"/>.</param>
    /// <returns>
    /// One name for each entry, which is <see langword="null"/> for an entry with no label. The list is empty when the
    /// font has no CPAL table.
    /// </returns>
    public abstract IReadOnlyList<string?> GetColorPaletteEntryNames(CultureInfo? culture = null);

    /// <summary>
    /// Gets the glyph metrics for a given code point.
    /// </summary>
    /// <param name="codePoint">The Unicode code point to get the glyph for.</param>
    /// <param name="textAttributes">The text attributes applied to the glyph.</param>
    /// <param name="textDecorations">The text decorations applied to the glyph.</param>
    /// <param name="layoutMode">The layout mode applied to the glyph.</param>
    /// <param name="support">Options for enabling color font support during layout and rendering.</param>
    /// <param name="metrics">
    /// When this method returns, contains the metrics for the given codepoint and color support if the metrics
    /// are found; otherwise the default value. This parameter is passed uninitialized.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the face contains glyph metrics for the specified codepoint; otherwise, <see langword="false"/>.
    /// </returns>
    public abstract bool TryGetGlyphMetrics(
        CodePoint codePoint,
        TextAttributes textAttributes,
        TextDecorations textDecorations,
        LayoutMode layoutMode,
        ColorFontSupport support,
        [NotNullWhen(true)] out IReadOnlyList<GlyphMetrics>? metrics);

    /// <summary>
    /// Gets the code points that the cmap table of the font lists.
    /// </summary>
    /// <returns>The <see cref="IReadOnlyList{CodePoint}"/>.</returns>
    internal abstract IReadOnlyList<CodePoint> GetAvailableCodePoints();

    /// <summary>
    /// Gets the glyph metrics for a given code point and glyph id.
    /// </summary>
    /// <param name="codePoint">The Unicode codepoint.</param>
    /// <param name="glyphId">
    /// The previously matched or substituted glyph id for the codepoint in the face.
    /// If this value equals <value>0</value> the default fallback metrics are returned.
    /// </param>
    /// <param name="textAttributes">The text attributes applied to the glyph.</param>
    /// <param name="textDecorations">The text decorations applied to the glyph.</param>
    /// <param name="layoutMode">The layout mode applied to the glyph.</param>
    /// <param name="support">Options for enabling color font support during layout and rendering.</param>
    /// <param name="hasVerticalForm">
    /// Whether a <c>Tr</c> glyph was resolved to its vertical form. When <see langword="false"/> such a glyph
    /// is rotated and uses horizontal metrics in vertical mixed layout.
    /// </param>
    /// <returns>The metrics, which the font shares between its callers. A caller clones them to change them.</returns>
    internal abstract GlyphMetrics[] GetGlyphMetrics(
        CodePoint codePoint,
        ushort glyphId,
        TextAttributes textAttributes,
        TextDecorations textDecorations,
        LayoutMode layoutMode,
        ColorFontSupport support,
        bool hasVerticalForm = false);

    /// <summary>
    /// Lists the features of the font: the union of the features that its GSUB and GPOS tables list, one entry for
    /// each tag, sorted by tag. When a table lists a tag more than once, the names come from the first feature of that tag
    /// that has FeatureParams.
    /// </summary>
    /// <param name="culture">
    /// The culture of the names of <c>ssXX</c> and <c>cvXX</c> features. The name is the record of the font
    /// for the culture (its LCID), else the US English one, else the first Windows record, else the first record. <see langword="null"/> gives the names the same way as
    /// <see cref="CultureInfo.InvariantCulture"/>.
    /// </param>
    /// <returns>The features.</returns>
    public IReadOnlyList<OpenTypeFeature> GetFeatures(CultureInfo? culture)
        => OpenTypeFeature.List(this, null, null, culture);

    /// <summary>
    /// Lists the features of the font, with names as <see cref="CultureInfo.InvariantCulture"/> gives them.
    /// See <see cref="GetFeatures(CultureInfo?)"/>.
    /// </summary>
    /// <returns>The features.</returns>
    public IReadOnlyList<OpenTypeFeature> GetFeatures() => this.GetFeatures(null);

    /// <summary>
    /// Lists the optional features of the language system that the shapers choose for text of a script, and optionally
    /// a language. The script is chosen as the shapers choose it: its OpenType script tags, then <c>DFLT</c>, <c>dflt</c>
    /// and <c>latn</c>. The language system is the one with the language tag, or the default one when the font has no
    /// system for the language. The required feature of the system is always on, so the result leaves it out, as
    /// HarfBuzz does. The result is empty when the font has no script that applies. The names are those of the
    /// features that the language system refers to.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <param name="language">The tag of the OpenType language system, such as <c>Tag.Parse("SRB ")</c>, or <see langword="null"/> for the default.</param>
    /// <param name="culture">The culture of the names. See <see cref="GetFeatures(CultureInfo?)"/>.</param>
    /// <returns>The features.</returns>
    public IReadOnlyList<OpenTypeFeature> GetFeatures(ScriptClass script, Tag? language = null, CultureInfo? culture = null)
        => OpenTypeFeature.List(this, script, language, culture);

    /// <summary>
    /// Gets the GSUB table that the font is shaped with. A font without a GSUB table gives an empty one, so that
    /// a shaper does the same work for it.
    /// </summary>
    /// <returns>The GSUB table.</returns>
    internal abstract GSubTable GetGSubTable();

    /// <summary>
    /// Gets the shape plans that are ready for the next text in the font.
    /// </summary>
    /// <returns>The shape plans.</returns>
    internal abstract ShapePlanPool GetShapePlans();

    /// <summary>
    /// Gets the GPOS table that the font is positioned with, if it has one.
    /// </summary>
    /// <returns>The GPOS table, or <see langword="null"/>.</returns>
    internal abstract GPosTable? GetGPosTable();

    /// <summary>
    /// Gets the delta that the GDEF Item Variation Store gives to the <c>VariationIndex</c> device table of a GPOS value
    /// record or anchor, for the coordinates of this font. The face of a variable font has no delta, because its
    /// coordinates are the default ones.
    /// </summary>
    /// <param name="index">The index of the delta.</param>
    /// <returns>The delta in font units, which is 0 when the font has no such delta.</returns>
    internal abstract float GetDeviceDelta(VariationIndex index);

    /// <summary>
    /// Gets the caret positions that the GDEF ligature caret list gives inside a ligature glyph, along its advance
    /// direction, in font units at the coordinates of this font. They are in the order of the font, which lists them by
    /// increasing coordinate. A format 2 caret takes a contour point of the unhinted outline, and is 0 where the font has none.
    /// </summary>
    /// <param name="glyphId">The ID of the ligature glyph.</param>
    /// <param name="vertical"><see langword="true"/> to read a format 2 caret from the y axis of its point, as vertical text advances along it.</param>
    /// <param name="alongTheOutline">
    /// <see langword="true"/> to give a vertical format 2 caret as the y coordinate of its point, in the space of the glyph
    /// outline, as a format 1 or 3 caret is. <see langword="false"/> to give it as HarfBuzz does, which is the distance of
    /// the point from the vertical origin of the glyph, and is a different measure from the other two formats. A horizontal
    /// caret is the same either way.
    /// </param>
    /// <returns>The carets, which are empty when the font has none for the glyph.</returns>
    internal abstract float[] GetLigatureCarets(ushort glyphId, bool vertical, bool alongTheOutline = false);

    /// <summary>
    /// Gets what the Arabic fallback shaper needs from the font. The font builds it once.
    /// </summary>
    /// <returns>The plan.</returns>
    internal abstract ArabicFallbackPlan GetArabicFallbackPlan();

    /// <summary>
    /// Gets a value indicating whether the GPOS language system that the font uses for the script and the language
    /// lists a <c>mark</c> feature, and the caller did not turn it off.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <param name="context">The shaping context of the text, which gives its language and its shape plan.</param>
    /// <param name="first">The first glyph of the run, as <see cref="ShapingContext.GetPlan"/> takes it.</param>
    /// <returns><see langword="true"/> if the font attaches marks for the script.</returns>
    internal abstract bool HasMarkPositioning(ScriptClass script, ShapingContext context, GlyphShapingData first);

    /// <summary>
    /// Gets the bounds of a glyph that has a COLR version 1 paint graph. They are the clip box of the glyph when it has one,
    /// and otherwise the box that the graph draws in, which is computed once.
    /// </summary>
    /// <param name="glyphId">The base glyph.</param>
    /// <param name="bounds">The bounds in font units, with y up.</param>
    /// <returns><see langword="true"/> if the glyph has a paint graph in the font.</returns>
    internal abstract bool TryGetColrPaintBounds(ushort glyphId, out Bounds bounds);

    /// <summary>
    /// Applies any available substitutions to the collection of glyphs.
    /// </summary>
    /// <param name="collection">The glyph substitution collection.</param>
    internal abstract void ApplySubstitution(GlyphSubstitutionCollection collection);

    /// <summary>
    /// Gets the amount, in font units, the <paramref name="currentId"/> glyph should be offset if it is proceeded by
    /// the <paramref name="previousId"/> glyph.
    /// </summary>
    /// <param name="previousId">The previous glyph id.</param>
    /// <param name="currentId">The current glyph id.</param>
    /// <param name="vector">
    /// When this method returns, contains the offset, in font units, that should be applied to the
    /// <paramref name="currentId"/> glyph, if the offset is found; otherwise the default vector value.
    /// This parameter is passed uninitialized.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the face contains and offset for the glyph combination; otherwise, <see langword="false"/>.
    /// </returns>
    internal abstract bool TryGetKerningOffset(ushort previousId, ushort currentId, out Vector2 vector);

    /// <summary>
    /// Applies any available positioning updates to the collection of glyphs. The default-ignorable glyphs stay until
    /// every font has positioned its glyphs, and <see cref="GlyphPositioningCollection.HideDefaultIgnorables"/> hides
    /// them.
    /// </summary>
    /// <param name="collection">The glyph positioning collection.</param>
    internal abstract void UpdatePositions(GlyphPositioningCollection collection);
}
