// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Globalization;
using PinataLabs.Typography.Tables.General;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography;

/// <content>
/// Contains the CPAL palettes.
/// </content>
internal partial class StreamFontMetrics
{
    /// <inheritdoc/>
    public override IReadOnlyList<FontColorPalette> GetColorPalettes(CultureInfo? culture = null)
    {
        if (this.Cpal is not CpalTable cpal)
        {
            return [];
        }

        culture ??= CultureInfo.InvariantCulture;
        FontColorPalette[] palettes = new FontColorPalette[cpal.PaletteCount];
        for (int i = 0; i < palettes.Length; i++)
        {
            GlyphColor[] colors = new GlyphColor[cpal.EntryCount];
            for (int entry = 0; entry < colors.Length; entry++)
            {
                colors[entry] = cpal.GetGlyphColor(i, entry) ?? default;
            }

            palettes[i] = new FontColorPalette(i, this.GetName(culture, cpal.GetPaletteLabel(i)), cpal.GetPaletteTypes(i), colors);
        }

        return palettes;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<string?> GetColorPaletteEntryNames(CultureInfo? culture = null)
    {
        if (this.Cpal is not CpalTable cpal)
        {
            return [];
        }

        culture ??= CultureInfo.InvariantCulture;
        string?[] names = new string?[cpal.EntryCount];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = this.GetName(culture, cpal.GetEntryLabel(i));
        }

        return names;
    }

    private string? GetName(CultureInfo culture, ushort nameId)
    {
        if (nameId == CpalTable.NoLabel)
        {
            return null;
        }

        string name = this.description.GetNameById(culture, (KnownNameIds)nameId);
        return name.Length == 0 ? null : name;
    }
}
