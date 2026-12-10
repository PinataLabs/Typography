// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.HarfBuzzShapingSuite;

/// <summary>
/// One line of a HarfBuzz <c>.tests</c> file: <c>fontpath;options;unicodes;expected</c>, as test/shape/README.md and
/// test/shape/run-tests.py read it. The expected text is what <c>hb-shape</c> prints with the options.
/// </summary>
/// <param name="Key">The suite, the file and the line, such as <c>in-house/simple.tests:3</c>.</param>
/// <param name="FontPath">The full path of the font.</param>
/// <param name="Options">The <c>hb-shape</c> options.</param>
/// <param name="Text">The text of the unicodes.</param>
/// <param name="Expected">The glyphs that <c>hb-shape</c> prints, such as <c>[gid2=0+1000]</c>.</param>
internal sealed record ShapingSuiteCase(string Key, string FontPath, string Options, string Text, string Expected)
{
    // The shapers of HarfBuzz other than its own OpenType shaper, which a file may name in an @shapers header.
    private const string OpenTypeShaper = "ot";

    /// <summary>
    /// Reads the cases of a <c>.tests</c> file. A file whose <c>@shaper</c> or <c>@shapers</c> header does not name the
    /// OpenType shaper gives its cases with the reason that they are skipped, as does a line with unicodes that a string
    /// cannot hold.
    /// </summary>
    /// <param name="suite">The name of the suite, such as <c>in-house</c>.</param>
    /// <param name="path">The full path of the file.</param>
    /// <returns>Each case, and the reason it is skipped, or <see langword="null"/>.</returns>
    public static IEnumerable<(ShapingSuiteCase Case, string? Skip)> Read(string suite, string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        string? headerSkip = null;
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line[0] == '@')
            {
                headerSkip = ReadHeader(line, headerSkip);
                continue;
            }

            string[] fields = line.Split(';');
            if (fields.Length != 4)
            {
                throw new FormatException($"{path}:{i + 1} has {fields.Length} fields, not 4.");
            }

            string key = $"{suite}/{Path.GetFileName(path)}:{i + 1}";
            string fontPath = Path.GetFullPath(Path.Combine(directory, fields[0]));
            string? lineSkip = TryReadUnicodes(fields[2], out string text, out string? unicodesSkip) ? headerSkip : unicodesSkip;
            yield return (new(key, fontPath, fields[1], text, fields[3]), lineSkip);
        }
    }

    // Reads a list of code points as hb-shape reads --unicodes: hexadecimal numbers that may start with U+ or 0x, separated
    // by commas or white space. A value that is not a Unicode scalar value, which a string cannot hold as one code point,
    // skips the case with the reason.
    private static bool TryReadUnicodes(string unicodes, out string text, out string? skip)
    {
        StringBuilder builder = new();
        text = string.Empty;
        skip = null;
        foreach (string unicode in unicodes.Split([',', ' ', '	'], StringSplitOptions.RemoveEmptyEntries))
        {
            string hex = unicode.StartsWith("U+", StringComparison.OrdinalIgnoreCase) || unicode.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? unicode[2..]
                : unicode;
            if (!uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            {
                skip = $"The unicodes have '{unicode}', which is not a hexadecimal number.";
                return false;
            }

            if (!Rune.IsValid(value))
            {
                skip = $"The unicodes have {unicode}, which is not a Unicode scalar value, so a string cannot hold it as one code point.";
                return false;
            }

            builder.Append(char.ConvertFromUtf32((int)value));
        }

        text = builder.ToString();
        return true;
    }

    // Only the shapers of a file matter: the runner has one set of font functions and one face loader.
    private static string? ReadHeader(string line, string? current)
    {
        string header = line.Split('#')[0].Trim();
        if (header.StartsWith("@shaper=", StringComparison.Ordinal) || header.StartsWith("@shapers=", StringComparison.Ordinal))
        {
            string[] shapers = header[(header.IndexOf('=') + 1)..].Split(',');
            return shapers.Contains(OpenTypeShaper)
                ? null
                : $"The file runs only with the {string.Join(", ", shapers)} shaper of HarfBuzz.";
        }

        return current;
    }

    /// <summary>
    /// Gets the index of each UTF-16 unit of <see cref="Text"/> in its code points: <c>hb-shape</c> numbers the clusters
    /// of <c>--unicodes</c> input by code point.
    /// </summary>
    /// <returns>The code point index of each UTF-16 index.</returns>
    public int[] GetCodePointIndices()
    {
        int[] indices = new int[this.Text.Length];
        int codePoint = -1;
        for (int i = 0; i < this.Text.Length; i++)
        {
            if (!char.IsLowSurrogate(this.Text[i]) || i == 0 || !char.IsHighSurrogate(this.Text[i - 1]))
            {
                codePoint++;
            }

            indices[i] = codePoint;
        }

        return indices;
    }

    /// <summary>
    /// Gets a value indicating whether the text has a default ignorable code point.
    /// </summary>
    /// <returns><see langword="true"/> if it has one.</returns>
    public bool HasDefaultIgnorable()
    {
        foreach (Rune rune in this.Text.EnumerateRunes())
        {
            if (UnicodeUtility.IsDefaultIgnorableCodePoint((uint)rune.Value))
            {
                return true;
            }
        }

        return false;
    }
}
