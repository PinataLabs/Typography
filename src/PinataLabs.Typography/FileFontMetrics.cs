// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Numerics;
using PinataLabs.Typography.Tables;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Tables.Variations;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// <para>
/// Represents a font face with metrics, which is a set of glyphs with a specific style (regular, italic, bold etc).
/// </para>
/// <para>The font source is a filesystem path.</para>
/// </summary>
internal sealed class FileFontMetrics : FontMetrics
{
    private readonly Lazy<StreamFontMetrics> fontMetrics;

    public FileFontMetrics(string path)
        : this(path, 0)
    {
    }

    public FileFontMetrics(string path, long offset)
        : this(LoadDescription(path, offset), path, offset)
    {
    }

    internal FileFontMetrics(FontDescription description, string path, long offset)
    {
        this.Description = description;
        this.Path = path;
        this.fontMetrics = new Lazy<StreamFontMetrics>(() =>
        {
            StreamFontMetrics loaded = StreamFontMetrics.LoadFont(path, offset);
            loaded.Owner = this;
            return loaded;
        });
    }

    /// <inheritdoc cref="FontMetrics.Description"/>
    public override FontDescription Description { get; }

    /// <summary>
    /// Gets the filesystem path to the font face source.
    /// </summary>
    public string Path { get; }

    /// <inheritdoc />
    public override ushort UnitsPerEm => this.fontMetrics.Value.UnitsPerEm;

    /// <inheritdoc />
    internal override StreamFontMetrics StreamMetrics => this.fontMetrics.Value;

    /// <inheritdoc />
    public override float ScaleFactor => this.fontMetrics.Value.ScaleFactor;

    /// <inheritdoc/>
    public override HorizontalMetrics HorizontalMetrics => this.fontMetrics.Value.HorizontalMetrics;

    /// <inheritdoc/>
    public override VerticalMetrics VerticalMetrics => this.fontMetrics.Value.VerticalMetrics;

    /// <inheritdoc/>
    public override short SubscriptXSize => this.fontMetrics.Value.SubscriptXSize;

    /// <inheritdoc/>
    public override short SubscriptYSize => this.fontMetrics.Value.SubscriptYSize;

    /// <inheritdoc/>
    public override short SubscriptXOffset => this.fontMetrics.Value.SubscriptXOffset;

    /// <inheritdoc/>
    public override short SubscriptYOffset => this.fontMetrics.Value.SubscriptYOffset;

    /// <inheritdoc/>
    public override short SuperscriptXSize => this.fontMetrics.Value.SuperscriptXSize;

    /// <inheritdoc/>
    public override short SuperscriptYSize => this.fontMetrics.Value.SuperscriptYSize;

    /// <inheritdoc/>
    public override short SuperscriptXOffset => this.fontMetrics.Value.SuperscriptXOffset;

    /// <inheritdoc/>
    public override short SuperscriptYOffset => this.fontMetrics.Value.SuperscriptYOffset;

    /// <inheritdoc/>
    public override short StrikeoutSize => this.fontMetrics.Value.StrikeoutSize;

    /// <inheritdoc/>
    public override short StrikeoutPosition => this.fontMetrics.Value.StrikeoutPosition;

    /// <inheritdoc/>
    public override short UnderlinePosition => this.fontMetrics.Value.UnderlinePosition;

    /// <inheritdoc/>
    public override short UnderlineThickness => this.fontMetrics.Value.UnderlineThickness;

    /// <inheritdoc/>
    public override float ItalicAngle => this.fontMetrics.Value.ItalicAngle;

    /// <inheritdoc/>
    public override FontDescriptorMetrics DescriptorMetrics => this.fontMetrics.Value.DescriptorMetrics;

    /// <inheritdoc/>
    public override FontEmbeddingPermissions EmbeddingPermissions => this.fontMetrics.Value.EmbeddingPermissions;

    /// <inheritdoc/>
    public override IReadOnlyList<FontVariationAxis> VariationAxes => this.Description.Fvar?.Axes ?? [];

    /// <inheritdoc/>
    public override IReadOnlyList<FontNamedInstance> NamedInstances => this.Description.Fvar?.NamedInstances ?? [];

    /// <inheritdoc/>
    public override IReadOnlyList<FontVariation> Variations => this.Description.Fvar?.DefaultVariations ?? [];

    /// <inheritdoc/>
    public override IReadOnlyList<FontColorPalette> GetColorPalettes(CultureInfo? culture = null)
        => this.fontMetrics.Value.GetColorPalettes(culture);

    /// <inheritdoc/>
    public override IReadOnlyList<string?> GetColorPaletteEntryNames(CultureInfo? culture = null)
        => this.fontMetrics.Value.GetColorPaletteEntryNames(culture);

    /// <inheritdoc/>
    internal override FontMetrics GetInstance(NormalizedCoordinates coordinates, ReadOnlySpan<double> userCoordinates)
        => coordinates.IsDefault ? this : this.fontMetrics.Value.GetInstance(coordinates, userCoordinates);

    /// <inheritdoc/>
    internal override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
        => this.fontMetrics.Value.TryGetGlyphId(codePoint, out glyphId);

    /// <inheritdoc/>
    internal override bool TryGetGlyphId(
        CodePoint codePoint,
        CodePoint? nextCodePoint,
        out ushort glyphId,
        out bool skipNextCodePoint)
        => this.fontMetrics.Value.TryGetGlyphId(codePoint, nextCodePoint, out glyphId, out skipNextCodePoint);

    /// <inheritdoc/>
    internal override bool TryGetGlyphClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? glyphClass)
        => this.fontMetrics.Value.TryGetGlyphClass(glyphId, out glyphClass);

    /// <inheritdoc/>
    internal override bool TryGetMarkAttachmentClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? markAttachmentClass)
        => this.fontMetrics.Value.TryGetMarkAttachmentClass(glyphId, out markAttachmentClass);

    /// <inheritdoc/>
    internal override bool IsInMarkGlyphSet(ushort markGlyphSet, ushort glyphId)
        => this.fontMetrics.Value.IsInMarkGlyphSet(markGlyphSet, glyphId);

    /// <inheritdoc />
    public override bool TryGetGlyphMetrics(
        CodePoint codePoint,
        TextAttributes textAttributes,
        TextDecorations textDecorations,
        LayoutMode layoutMode,
        ColorFontSupport support,
        [NotNullWhen(true)] out IReadOnlyList<GlyphMetrics>? metrics)
          => this.fontMetrics.Value.TryGetGlyphMetrics(codePoint, textAttributes, textDecorations, layoutMode, support, out metrics);

    /// <inheritdoc />
    internal override IReadOnlyList<GlyphMetrics> GetGlyphMetrics(
        CodePoint codePoint,
        ushort glyphId,
        TextAttributes textAttributes,
        TextDecorations textDecorations,
        LayoutMode layoutMode,
        ColorFontSupport support,
        bool hasVerticalForm = false)
        => this.fontMetrics.Value.GetGlyphMetrics(codePoint, glyphId, textAttributes, textDecorations, layoutMode, support, hasVerticalForm);

    /// <inheritdoc />
    internal override IReadOnlyList<CodePoint> GetAvailableCodePoints()
        => this.fontMetrics.Value.GetAvailableCodePoints();

    /// <inheritdoc/>
    internal override GSubTable GetGSubTable()
        => this.fontMetrics.Value.GetGSubTable();

    /// <inheritdoc/>
    internal override GPosTable? GetGPosTable()
        => this.fontMetrics.Value.GetGPosTable();

    /// <inheritdoc/>
    internal override float GetDeviceDelta(VariationIndex index)
        => this.fontMetrics.Value.GetDeviceDelta(index);

    /// <inheritdoc/>
    internal override float[] GetLigatureCarets(ushort glyphId, bool vertical, bool alongTheOutline)
        => this.fontMetrics.Value.GetLigatureCarets(glyphId, vertical, alongTheOutline);

    /// <inheritdoc/>
    internal override ArabicFallbackPlan GetArabicFallbackPlan()
        => this.fontMetrics.Value.GetArabicFallbackPlan();

    /// <inheritdoc/>
    internal override bool HasMarkPositioning(ScriptClass script, TextOptions options)
        => this.fontMetrics.Value.HasMarkPositioning(script, options);

    /// <inheritdoc/>
    internal override bool TryGetColrPaintBounds(ushort glyphId, out Bounds bounds)
        => this.fontMetrics.Value.TryGetColrPaintBounds(glyphId, out bounds);

    /// <inheritdoc/>
    internal override void ApplySubstitution(GlyphSubstitutionCollection collection)
        => this.fontMetrics.Value.ApplySubstitution(collection);

    /// <inheritdoc/>
    internal override bool TryGetKerningOffset(ushort previousId, ushort currentId, out Vector2 vector)
        => this.fontMetrics.Value.TryGetKerningOffset(previousId, currentId, out vector);

    /// <inheritdoc/>
    internal override void UpdatePositions(GlyphPositioningCollection collection)
        => this.fontMetrics.Value.UpdatePositions(collection);

    /// <summary>
    /// Reads a <see cref="StreamFontMetrics"/> from the specified stream.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>a <see cref="StreamFontMetrics"/>.</returns>
    public static FileFontMetrics[] LoadFontCollection(string path)
    {
        using FileStream fs = File.OpenRead(path);
        long startPos = fs.Position;
        var reader = new BigEndianBinaryReader(fs, true);
        var ttcHeader = TtcHeader.Read(reader);
        var fonts = new FileFontMetrics[(int)ttcHeader.NumFonts];

        for (int i = 0; i < ttcHeader.NumFonts; ++i)
        {
            fs.Position = startPos + ttcHeader.OffsetTable[i];
            fonts[i] = new FileFontMetrics(LoadDescription(fs), path, ttcHeader.OffsetTable[i]);
        }

        return fonts;
    }

    private static FontDescription LoadDescription(string path, long offset)
    {
        using FileStream fs = File.OpenRead(path);
        fs.Position = offset;
        return LoadDescription(fs);
    }

    // The metrics of a face load when the face is first used, so a face that cannot load must fail here, when it is added.
    private static FontDescription LoadDescription(Stream stream)
    {
        var reader = new FontReader(stream);
        StreamFontMetrics.ThrowIfNoSupportedOutlines(reader);
        return FontDescription.LoadDescription(reader);
    }
}
