// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.HarfBuzzShapingSuite;

/// <summary>
/// The <c>hb-shape</c> options of a case as the arguments of <see cref="TextShaper.Shape"/>, and what of each glyph
/// <c>hb-shape</c> prints.
/// </summary>
internal sealed class ShapingSuiteOptions
{
    // The options that take a value, given as --name=value or as --name value.
    private static readonly HashSet<string> ValueOptions =
    [
        "features", "variations", "script", "language", "direction", "font-size", "font-ptem", "font-funcs", "shaper",
        "shapers", "cluster-level", "face-index", "unicodes-before", "unicodes-after", "font-slant", "font-bold",
        "not-found-variation-selector-glyph",
    ];

    // The options that TextShaper.Shape has no counterpart for. A case with one is skipped with the reason.
    private static readonly Dictionary<string, string> Unsupported = new()
    {
        ["language"] = "The language is BCP 47. ShapingOptions takes an OpenType language tag, and the runner does not map one to the other.",
        ["font-ptem"] = "The point size picks a track of the AAT trak table, which the library does not read.",
        ["face-index"] = "The font is a face of a collection. The runner loads single fonts.",
        ["unicodes-before"] = "TextShaper.Shape has no text before the run for context.",
        ["unicodes-after"] = "TextShaper.Shape has no text after the run for context.",
        ["bot"] = "TextShaper.Shape has no flag for the beginning of the text.",
        ["eot"] = "TextShaper.Shape has no flag for the end of the text.",
        ["show-flags"] = "ShapedGlyph has no glyph flags.",
        ["unsafe-to-concat"] = "ShapedGlyph has no unsafe-to-concat flag.",
        ["show-extents"] = "The runner compares no glyph extents.",
        ["font-slant"] = "TextShaper.Shape has no synthetic slant.",
        ["font-bold"] = "TextShaper.Shape has no synthetic bold.",
        ["not-found-variation-selector-glyph"] = "TextShaper.Shape has no glyph for a variation selector the font lacks.",
    };

    private ShapingSuiteOptions(
        ShapingOptions options,
        FontVariation[] variations,
        (float X, float Y)? fontSize,
        bool glyphNames,
        bool clusters,
        bool positions,
        bool advances,
        bool removeDefaultIgnorables)
    {
        this.Options = options;
        this.Variations = variations;
        this.FontSize = fontSize;
        this.GlyphNames = glyphNames;
        this.Clusters = clusters;
        this.Positions = positions;
        this.Advances = advances;
        this.RemoveDefaultIgnorables = removeDefaultIgnorables;
    }

    public ShapingOptions Options { get; }

    public FontVariation[] Variations { get; }

    /// <summary>
    /// Gets the horizontal and vertical size of <c>--font-size</c>, which scale the positions from font units, or
    /// <see langword="null"/>.
    /// </summary>
    public (float X, float Y)? FontSize { get; }

    public bool GlyphNames { get; }

    public bool Clusters { get; }

    public bool Positions { get; }

    /// <summary>
    /// Gets a value indicating whether <c>hb-shape</c> prints advances. Without them it prints each glyph at its place
    /// from the start of the run.
    /// </summary>
    public bool Advances { get; }

    public bool RemoveDefaultIgnorables { get; }

    /// <summary>
    /// Reads the options of a case.
    /// </summary>
    /// <param name="text">The options, such as <c>--features="test" --no-glyph-names</c>.</param>
    /// <param name="input">The text that the case shapes.</param>
    /// <param name="options">The options, when the runner can map them.</param>
    /// <param name="skip">Why the case is skipped, when it cannot.</param>
    /// <returns><see langword="true"/> when the runner can map every option.</returns>
    public static bool TryParse(string text, string input, out ShapingSuiteOptions? options, out string? skip)
    {
        options = null;
        List<ShapingFeature> features = [];
        List<FontVariation> variations = [];
        ScriptClass? script = null;
        TextDirection? direction = null;
        (float X, float Y)? fontSize = null;
        bool glyphNames = true, clusters = true, positions = true, advances = true, removeDefaultIgnorables = false;

        foreach ((string name, string value) in Tokenize(text))
        {
            if (Unsupported.TryGetValue(name, out string? reason))
            {
                skip = $"--{name}: {reason}";
                return false;
            }

            switch (name)
            {
                case "no-glyph-names":
                    glyphNames = false;
                    break;
                case "no-clusters":
                    clusters = false;
                    break;
                case "no-positions":
                    positions = false;
                    break;
                case "no-advances":
                    advances = false;
                    break;
                case "ned":
                    // No extents, no clusters and no advances.
                    clusters = false;
                    advances = false;
                    break;
                case "remove-default-ignorables":
                    removeDefaultIgnorables = true;
                    break;
                case "single-par":
                case "font-funcs":
                    // One paragraph is how TextShaper.Shape reads a run, and the font functions give the same output.
                    break;
                case "shaper":
                case "shapers":
                    if (value != "ot")
                    {
                        skip = $"--{name}={value}: the runner has only the OpenType shaper.";
                        return false;
                    }

                    break;
                case "cluster-level":
                    if (value != "0")
                    {
                        skip = $"--cluster-level={value}: TextShaper.Shape gives the clusters of HarfBuzz cluster level 0 only.";
                        return false;
                    }

                    break;
                case "font-size":
                    // One size, or a horizontal and a vertical size, or upem for the units of the font.
                    if (value == "upem")
                    {
                        fontSize = null;
                        break;
                    }

                    string[] sizeParts = value.Split(',');
                    if (sizeParts.Length > 2 || !TryParseNumber(sizeParts[0], out float sizeX) || !TryParseNumber(sizeParts[^1], out float sizeY))
                    {
                        skip = $"--font-size={value}: the runner reads a size or two sizes separated by a comma.";
                        return false;
                    }

                    fontSize = (sizeX, sizeY);
                    break;
                case "direction":
                    switch (value.Length > 0 ? char.ToLowerInvariant(value[0]) : ' ')
                    {
                        case 'l':
                            direction = TextDirection.LeftToRight;
                            break;
                        case 'r':
                            direction = TextDirection.RightToLeft;
                            break;
                        default:
                            skip = $"--direction={value}: TextShaper.Shape shapes horizontal runs only.";
                            return false;
                    }

                    break;
                case "script":
                    script = FindScript(value);
                    if (script is null)
                    {
                        skip = $"--script={value}: ScriptClass has no script of this code.";
                        return false;
                    }

                    break;
                case "features":
                    foreach (string feature in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!TryParseFeature(feature, out ShapingFeature parsed, out skip))
                        {
                            return false;
                        }

                        features.Add(parsed);
                    }

                    break;
                case "variations":
                    foreach (string variation in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] parts = variation.Split(['=', ' '], 2, StringSplitOptions.TrimEntries);
                        if (parts.Length != 2 || parts[0].Length == 0 || !TryParseNumber(parts[1], out float axisValue))
                        {
                            skip = $"--variations={variation}: the runner reads a variation as tag=value.";
                            return false;
                        }

                        variations.Add(new(ToTag(parts[0]), axisValue));
                    }

                    break;
                default:
                    skip = $"--{name}: the runner does not map this option.";
                    return false;
            }
        }

        skip = null;
        options = new(
            new ShapingOptions { Script = script, Direction = direction ?? GuessDirection(script, input), Features = features },
            [.. variations],
            fontSize,
            glyphNames,
            clusters,
            positions,
            advances,
            removeDefaultIgnorables);
        return true;
    }

    // hb-shape leaves an unset direction to hb_buffer_t::guess_segment_properties, which takes the script of the first
    // character that is not Common, Inherited or Unknown, and the direction of that script. TextShaper.Shape with
    // TextDirection.Auto takes the first strong character instead, so text of only Common characters could differ.
    private static TextDirection GuessDirection(ScriptClass? script, string input)
    {
        if (script is null)
        {
            foreach (Rune rune in input.EnumerateRunes())
            {
                ScriptClass runeScript = CodePoint.GetScriptClass(new CodePoint(rune.Value));
                if (runeScript is not (ScriptClass.Common or ScriptClass.Inherited or ScriptClass.Unknown))
                {
                    script = runeScript;
                    break;
                }
            }
        }

        return (script is ScriptClass guessed ? AdvancedTypographicUtils.GetHorizontalDirection(guessed) : null) ?? TextDirection.LeftToRight;
    }

    private static bool TryParseNumber(string text, out float value)
        => float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    // HarfBuzz reads the first four characters of a tag, and pads a shorter tag with spaces.
    private static Tag ToTag(string text) => Tag.Parse((text.Length > 4 ? text[..4] : text).PadRight(4));

    // HarfBuzz reads the first four letters of a script, in any case, as its ISO 15924 code.
    private static ScriptClass? FindScript(string value)
    {
        string code = value.Length > 4 ? value[..4] : value;
        foreach (ScriptClass script in Enum.GetValues<ScriptClass>())
        {
            if (string.Equals(script.GetIso15924Code(), code, StringComparison.OrdinalIgnoreCase))
            {
                return script;
            }
        }

        return null;
    }

    // A feature of hb_feature_from_string: [+|-]tag[[start:end]][=value]. ShapingFeature is on or off for the whole run.
    private static bool TryParseFeature(string text, out ShapingFeature feature, out string? skip)
    {
        feature = default;
        skip = null;
        if (text.Contains('['))
        {
            skip = $"--features={text}: ShapingFeature applies to the whole run, not to a range of it.";
            return false;
        }

        text = text.Trim();
        bool enabled = !text.StartsWith('-');
        string tag = text.TrimStart('+', '-');
        int equals = tag.IndexOf('=');
        if (equals >= 0)
        {
            string valueText = tag[(equals + 1)..].Trim();
            tag = tag[..equals];

            // hb_feature_from_string reads on and off as 1 and 0.
            int value;
            if (valueText == "on")
            {
                value = 1;
            }
            else if (valueText == "off")
            {
                value = 0;
            }
            else if (!int.TryParse(valueText, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                skip = $"--features={text}: the runner reads a value that is on, off or a number.";
                return false;
            }

            if (value > 1)
            {
                skip = $"--features={text}: ShapingFeature is on or off, and has no alternate index.";
                return false;
            }

            enabled = value == 1;
        }

        if (tag.Length == 0)
        {
            skip = $"--features={text}: the feature has no tag.";
            return false;
        }

        feature = new(ToTag(tag), enabled);
        return true;
    }

    // Splits the options on spaces outside double quotes and drops the quotes.
    private static IEnumerable<(string Name, string Value)> Tokenize(string text)
    {
        List<string> tokens = [];
        System.Text.StringBuilder token = new();
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == ' ' && !quoted)
            {
                if (token.Length > 0)
                {
                    tokens.Add(token.ToString());
                    token.Clear();
                }
            }
            else
            {
                token.Append(c);
            }
        }

        if (token.Length > 0)
        {
            tokens.Add(token.ToString());
        }

        for (int i = 0; i < tokens.Count; i++)
        {
            string name = tokens[i].TrimStart('-');
            string value = string.Empty;
            int equals = name.IndexOf('=');
            if (equals >= 0)
            {
                value = name[(equals + 1)..];
                name = name[..equals];
            }
            else if (ValueOptions.Contains(name) && i + 1 < tokens.Count)
            {
                value = tokens[++i];
            }

            yield return (name, value);
        }
    }
}
