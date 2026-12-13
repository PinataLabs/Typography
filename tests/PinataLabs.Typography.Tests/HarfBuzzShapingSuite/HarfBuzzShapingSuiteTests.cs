// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.General.Post;

namespace PinataLabs.Typography.Tests.HarfBuzzShapingSuite;

/// <summary>
/// Runs the shaping suites of HarfBuzz 15.0.0 (issue #252): its own tests, Adobe's OpenType tests (aots) and Unicode's
/// text-rendering-tests. <c>tests/tools/fetch_harfbuzz_shaping_tests.py</c> fetches them into
/// <c>tests/HarfBuzzShapingData</c>. Each line of a <c>.tests</c> file is shaped with <see cref="TextShaper.Shape"/>,
/// printed as <c>hb-shape</c> prints it, and compared with the line.
/// </summary>
/// <remarks>
/// A case skips, with the reason in the results, when it has an option that <see cref="ShapingSuiteOptions"/> cannot map,
/// when its file runs only with another shaper of HarfBuzz or is in <c>text-rendering-tests/DISABLED</c>, or when HarfBuzz
/// would shape its font with AAT tables. <c>known-failures.txt</c> lists the cases that are known to fail, each with a
/// reason. The test fails for a case that fails and is not listed, and for a listed failure that passes.
/// Set <c>HARFBUZZ_SHAPING_RESULTS</c> to a folder to write the outcome of every case to a TSV file there.
/// </remarks>
public class HarfBuzzShapingSuiteTests
{
    private const string ResultsVariable = "HARFBUZZ_SHAPING_RESULTS";

    private static readonly string DataPath = Path.Combine(TestEnvironment.SolutionDirectoryFullPath, "tests", "HarfBuzzShapingData");

    private static readonly Lazy<Dictionary<string, string>> KnownFailures = new(ReadKnownFailures);

    private enum Outcome
    {
        Pass,
        Skip,
        KnownFailure,
        Fail,
        StaleFailure,
    }

    [Test]
    [Arguments("in-house")]
    [Arguments("aots")]
    [Arguments("text-rendering-tests")]
    public async Task SuiteShapesAsHarfBuzzDoes(string suite)
    {
        if (!File.Exists(Path.Combine(DataPath, "VERSION")))
        {
            // CI fetches the data before the tests, so there a missing folder is an error.
            if (Environment.GetEnvironmentVariable("CI") == "true")
            {
                throw new InvalidOperationException($"{DataPath} is missing. Run python tests/tools/fetch_harfbuzz_shaping_tests.py.");
            }

            Skip.Test($"{DataPath} is missing. Run python tests/tools/fetch_harfbuzz_shaping_tests.py to fetch it.");
        }

        HashSet<string> disabled = ReadDisabled(suite);
        Dictionary<string, LoadedFont> fonts = [];
        List<(string Key, Outcome Outcome, string Detail)> results = [];
        foreach (string file in Directory.GetFiles(Path.Combine(DataPath, suite, "tests"), "*.tests").Order(StringComparer.Ordinal))
        {
            foreach ((ShapingSuiteCase test, string? caseSkip) in ShapingSuiteCase.Read(suite, file))
            {
                string? skip = caseSkip
                    ?? (disabled.Contains(Path.GetFileName(file)) ? "HarfBuzz lists the file in text-rendering-tests/DISABLED." : null);
                results.Add(skip is null ? Run(test, fonts) : (test.Key, Outcome.Skip, skip));
            }
        }

        WriteResults(suite, results);

        string[] problems = [.. results
            .Where(r => r.Outcome is Outcome.Fail or Outcome.StaleFailure)
            .Select(r => $"{r.Key}: {(r.Outcome == Outcome.Fail ? r.Detail : "is listed as a known failure but passes")}")];
        await Assert.That(problems).IsEmpty();
    }

    private static (string Key, Outcome Outcome, string Detail) Run(ShapingSuiteCase test, Dictionary<string, LoadedFont> fonts)
    {
        if (!ShapingSuiteOptions.TryParse(test.Options, test.Text, out ShapingSuiteOptions? options, out string? skip))
        {
            return (test.Key, Outcome.Skip, skip!);
        }

        if (!File.Exists(test.FontPath))
        {
            return (test.Key, Outcome.Skip, "The font is not in the suite, such as a system font of macOS.");
        }

        if (options!.RemoveDefaultIgnorables && test.HasDefaultIgnorable())
        {
            return (test.Key, Outcome.Skip, "--remove-default-ignorables: TextShaper.Shape keeps default ignorables as glyphs.");
        }

        string actual;
        bool threw = false;
        try
        {
            string fontKey = test.FontPath + "|" + string.Join(',', options.Variations);
            if (!fonts.TryGetValue(fontKey, out LoadedFont? font))
            {
                font = new LoadedFont(test.FontPath, options.Variations);
                fonts[fontKey] = font;
            }

            if (font.AatSkip is not null)
            {
                return (test.Key, Outcome.Skip, font.AatSkip);
            }

            actual = Print(test, options, font, TextShaper.Shape(font.Font, test.Text, options.Options));
        }
        catch (Exception ex)
        {
            actual = $"{ex.GetType().Name}: {ex.Message} {GetLibraryFrame(ex)}";
            threw = true;
        }

        string? knownFailure = GetKnownFailure(test.Key);
        bool listed = knownFailure is not null;

        // HarfBuzz expects any output for *: the case checks that shaping ends.
        if (actual == test.Expected || (test.Expected == "*" && !threw))
        {
            return (test.Key, listed ? Outcome.StaleFailure : Outcome.Pass, string.Empty);
        }

        string detail = $"expected {test.Expected} got {actual} ({test.Options})";
        return (test.Key, listed ? Outcome.KnownFailure : Outcome.Fail, listed ? $"{knownFailure}; {detail}" : detail);
    }

    // Gives the method of the library that threw, without the file and line, which differ between machines.
    private static string GetLibraryFrame(Exception ex)
    {
        string? frame = ex.StackTrace?.Split('\n')
            .Select(f => f.Trim())
            .FirstOrDefault(f => f.StartsWith("at PinataLabs.Typography.", StringComparison.Ordinal));
        return frame is null ? string.Empty : frame.Split(" in ")[0].Split('(')[0];
    }

    // Prints the glyphs as hb_buffer_serialize_glyphs does in its text format: name=cluster@x,y+advance.
    private static string Print(ShapingSuiteCase test, ShapingSuiteOptions options, LoadedFont font, ShapedGlyph[] glyphs)
    {
        int[] codePoints = test.GetCodePointIndices();
        int unitsPerEm = font.Font.FontMetrics.UnitsPerEm;
        (double X, double Y) scale = options.FontSize is { } size ? (size.X / unitsPerEm, size.Y / unitsPerEm) : (1, 1);
        StringBuilder text = new("[");

        // Without advances, hb-shape prints the place of each glyph from the start of the run.
        long penX = 0;
        for (int i = 0; i < glyphs.Length; i++)
        {
            ShapedGlyph glyph = glyphs[i];
            if (i > 0)
            {
                text.Append('|');
            }

            string? name = options.GlyphNames ? font.GetGlyphName(glyph.GlyphId) : null;
            text.Append(options.GlyphNames ? (string.IsNullOrEmpty(name) ? $"gid{glyph.GlyphId}" : name) : glyph.GlyphId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (options.Clusters)
            {
                text.Append('=').Append(codePoints[glyph.Cluster]);
            }

            if (options.Positions)
            {
                long x = penX + Scale(glyph.XOffset, scale.X);
                long y = Scale(glyph.YOffset, scale.Y);
                if (x != 0 || y != 0)
                {
                    text.Append('@').Append(x).Append(',').Append(y);
                }

                if (options.Advances)
                {
                    text.Append('+').Append(Scale(glyph.XAdvance, scale.X));
                }
                else
                {
                    penX += Scale(glyph.XAdvance, scale.X);
                }
            }
        }

        return text.Append(']').ToString();
    }

    // HarfBuzz scales a position by a 16.16 multiplier and rounds half up.
    private static long Scale(int value, double scale) => (long)Math.Floor((value * scale) + 0.5);

    // An entry for a file applies to each of its lines.
    private static string? GetKnownFailure(string key)
        => KnownFailures.Value.TryGetValue(key, out string? line) ? line
        : KnownFailures.Value.GetValueOrDefault(key[..key.LastIndexOf(':')]);

    // text-rendering-tests/DISABLED lists the files that HarfBuzz itself does not run.
    private static HashSet<string> ReadDisabled(string suite)
    {
        string path = Path.Combine(DataPath, suite, "DISABLED");
        return File.Exists(path)
            ? [.. File.ReadAllLines(path).Where(l => l.StartsWith("tests/", StringComparison.Ordinal)).Select(l => l["tests/".Length..].Trim())]
            : [];
    }

    // Each line is a key and a reason, separated by a tab. The key is a file, such as in-house/kern-format2.tests, or a
    // line of a file, such as in-house/sinhala.tests:1.
    private static Dictionary<string, string> ReadKnownFailures()
    {
        string path = Path.Combine(TestEnvironment.SolutionDirectoryFullPath, "tests", "PinataLabs.Typography.Tests", "HarfBuzzShapingSuite", "known-failures.txt");
        Dictionary<string, string> failures = [];
        foreach (string line in File.ReadAllLines(path))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] fields = line.Split('\t');
            if (fields.Length != 2)
            {
                throw new FormatException($"{path}: '{line}' is not a key and a reason separated by a tab.");
            }

            failures.Add(fields[0], fields[1]);
        }

        return failures;
    }

    private static void WriteResults(string suite, List<(string Key, Outcome Outcome, string Detail)> results)
    {
        string? directory = Environment.GetEnvironmentVariable(ResultsVariable);
        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        Directory.CreateDirectory(directory);
        File.WriteAllLines(
            Path.Combine(directory, suite + ".tsv"),
            results.Select(r => $"{r.Key}\t{r.Outcome}\t{r.Detail.Replace('\t', ' ')}"));
    }

    // A font of the suite, loaded when a case first shapes with it.
    internal sealed class LoadedFont
    {
        private readonly string path;
        private readonly FontVariation[] variations;
        private readonly Lazy<Font> font;
        private readonly Lazy<Func<ushort, string?>> names;

        public LoadedFont(string path, FontVariation[] variations)
        {
            this.path = path;
            this.variations = variations;
            this.font = new(this.LoadFont);
            this.names = new(this.LoadNames);
            this.AatSkip = GetAatSkip(File.ReadAllBytes(path));
        }

        public Font Font => this.font.Value;

        /// <summary>
        /// Gets why the font is skipped when HarfBuzz shapes it with AAT tables, or <see langword="null"/>.
        /// </summary>
        public string? AatSkip { get; }

        public string? GetGlyphName(ushort glyphId) => this.names.Value(glyphId);

        // HarfBuzz gives each axis that a case does not set its default. Font gives the wght, wdth, slnt, ital and opsz
        // axes the values of its style and size, so the runner sets every axis.
        private Font LoadFont()
        {
            FontFamily family = new FontCollection().Add(this.path);
            IReadOnlyList<FontVariationAxis> axes = family.CreateFont(12).FontMetrics.VariationAxes;
            FontVariation[] defaults = [.. axes.Select(axis => new FontVariation(axis.Tag, axis.DefaultValue))];
            return family.CreateFont(12, default, [.. defaults, .. this.variations]);
        }

        // HarfBuzz prints the name of a glyph from a post table of format 2, or else from the CFF charset, and gid and
        // the ID for a glyph with no name. FontProgram reads the CFF charset. It cannot load a CFF2 font, which has
        // no charset.
        private Func<ushort, string?> LoadNames()
        {
            using (FileStream stream = File.OpenRead(this.path))
            {
                PostTable? post = PostTable.Load(new FontReader(stream));
                if (post is { FormatMajor: 2 })
                {
                    return id => id < post.PostRecords.Length ? post.PostRecords[id].Name : null;
                }
            }

            try
            {
                FontProgram program = FontProgram.Load(File.ReadAllBytes(this.path));
                return program.GetGlyphName;
            }
            catch (InvalidFontFileException)
            {
                return _ => null;
            }
        }

        // HarfBuzz shapes with morx when a font has it and no GSUB, and positions with kerx or trak when it has no GPOS.
        // The library reads none of these tables. A file that is not a single sfnt font, or whose table directory is cut
        // short, has no skip: the library decides what to do with it.
        internal static string? GetAatSkip(byte[] data)
        {
            const int headerSize = 12;
            const int recordSize = 16;
            if (data.Length < headerSize || !IsSfntVersion(BinaryPrimitives.ReadUInt32BigEndian(data)))
            {
                return null;
            }

            int count = Math.Min(BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4)), (data.Length - headerSize) / recordSize);
            HashSet<string> tables = [];
            for (int i = 0; i < count; i++)
            {
                tables.Add(Encoding.ASCII.GetString(data, headerSize + (recordSize * i), 4));
            }

            if ((tables.Contains("morx") || tables.Contains("mort")) && !tables.Contains("GSUB"))
            {
                return "The font has an AAT morx or mort table and no GSUB. The library does not read AAT tables.";
            }

            if ((tables.Contains("kerx") || tables.Contains("trak")) && !tables.Contains("GPOS"))
            {
                return "The font has an AAT kerx or trak table and no GPOS. The library does not read AAT tables.";
            }

            return null;
        }

        // 0x00010000, OTTO, true and typ1 start a single font. ttcf starts a collection, which the runner does not load.
        private static bool IsSfntVersion(uint version) => version is 0x00010000 or 0x4F54544F or 0x74727565 or 0x74797031;
    }
}
