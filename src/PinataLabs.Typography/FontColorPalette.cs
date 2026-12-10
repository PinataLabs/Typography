// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;

namespace PinataLabs.Typography;

/// <summary>
/// A palette of the CPAL table of a font, as <see cref="FontMetrics.GetColorPalettes"/> lists it.
/// </summary>
public sealed class FontColorPalette
{
    internal FontColorPalette(int index, string? name, ColorPaletteTypes types, IReadOnlyList<GlyphColor> colors)
    {
        this.Index = index;
        this.Name = name;
        this.Types = types;
        this.Colors = colors;
    }

    /// <summary>
    /// Gets the zero-based index of the palette, which <see cref="ColorPalette.FromIndex(int)"/> takes.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Gets the name of the palette, or <see langword="null"/> when the font gives it none.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// Gets the backgrounds that the palette is designed for.
    /// </summary>
    public ColorPaletteTypes Types { get; }

    /// <summary>
    /// Gets the colors of the palette, one for each entry.
    /// </summary>
    public IReadOnlyList<GlyphColor> Colors { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{this.Index}: {this.Name ?? "(unnamed)"}, {this.Types}, {this.Colors.Count} colors";
}
