// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The code to glyph name table of each <c>SimpleFontEncoding</c>, 256 entries each.
/// </summary>
internal static partial class PdfEncodingData
{
    static PdfEncodingData()
    {
        using BinaryReader reader = Deflated.OpenReader(DeflatedData);

        Standard = ReadEncoding(reader);
        WinAnsi = ReadEncoding(reader);
        MacRoman = ReadEncoding(reader);
        MacExpert = ReadEncoding(reader);
        Symbol = ReadEncoding(reader);
        ZapfDingbats = ReadEncoding(reader);
    }

    /// <summary>Gets the glyph name of each code of the Standard encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] Standard { get; }

    /// <summary>Gets the glyph name of each code of the WinAnsi encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] WinAnsi { get; }

    /// <summary>Gets the glyph name of each code of the MacRoman encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] MacRoman { get; }

    /// <summary>Gets the glyph name of each code of the MacExpert encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] MacExpert { get; }

    /// <summary>Gets the glyph name of each code of the Symbol encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] Symbol { get; }

    /// <summary>Gets the glyph name of each code of the ZapfDingbats encoding, <see langword="null"/> for a code without one.</summary>
    public static string?[] ZapfDingbats { get; }

    private static string?[] ReadEncoding(BinaryReader reader)
    {
        string?[] names = new string?[256];
        for (int code = 0; code < names.Length; code++)
        {
            names[code] = reader.ReadBoolean() ? reader.ReadString() : null;
        }

        return names;
    }
}
