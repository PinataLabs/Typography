// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The Adobe Glyph List, the ITC Zapf Dingbats glyph list and the preferred glyph name of each code point.
/// </summary>
internal static partial class AdobeGlyphListData
{
    static AdobeGlyphListData()
    {
        using BinaryReader reader = Deflated.OpenReader(DeflatedData);

        GlyphList = GlyphNameTable.Read(reader);
        ZapfDingbatsList = GlyphNameTable.Read(reader);

        PreferredCodePoints = new int[reader.ReadInt32()];
        for (int i = 0; i < PreferredCodePoints.Length; i++)
        {
            PreferredCodePoints[i] = reader.ReadInt32();
        }

        PreferredNames = new string[PreferredCodePoints.Length];
        for (int i = 0; i < PreferredNames.Length; i++)
        {
            PreferredNames[i] = reader.ReadString();
        }
    }

    /// <summary>Gets the glyph names of glyphlist.txt.</summary>
    public static GlyphNameTable GlyphList { get; }

    /// <summary>Gets the glyph names of zapfdingbats.txt.</summary>
    public static GlyphNameTable ZapfDingbatsList { get; }

    /// <summary>Gets the code points of aglfn.txt in ascending order. <see cref="PreferredNames"/> has their names.</summary>
    public static int[] PreferredCodePoints { get; }

    /// <summary>Gets the glyph name that aglfn.txt gives each of <see cref="PreferredCodePoints"/>.</summary>
    public static string[] PreferredNames { get; }
}
