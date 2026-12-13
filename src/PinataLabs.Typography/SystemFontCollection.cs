// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using PinataLabs.Typography.Tables;
using PinataLabs.Typography.Tables.Cff;
using PinataLabs.Typography.Tables.TrueType.Glyphs;

namespace PinataLabs.Typography;

/// <summary>
/// Provides a collection of fonts.
/// </summary>
internal sealed class SystemFontCollection : IReadOnlySystemFontCollection, IReadOnlyFontMetricsCollection
{
    private readonly FontCollection collection;
    private readonly IReadOnlyCollection<string> searchDirectories;

    /// <summary>
    /// Gets the default set of locations we probe for System Fonts.
    /// </summary>
    private static readonly IReadOnlyCollection<string> StandardFontLocations;

    static SystemFontCollection()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            StandardFontLocations = new[]
            {
                @"%SYSTEMROOT%\Fonts",
                @"%APPDATA%\Microsoft\Windows\Fonts",
                @"%LOCALAPPDATA%\Microsoft\Windows\Fonts",
            };
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            StandardFontLocations = new[]
            {
                "%HOME%/.fonts/",
                "%HOME%/.local/share/fonts/",
                "/usr/local/share/fonts/",
                "/usr/share/fonts/",
            };
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            StandardFontLocations = new[]
            {
                // As documented on "Mac OS X: Font locations and their purposes"
                // https://web.archive.org/web/20191015122508/https://support.apple.com/en-us/HT201722
                "%HOME%/Library/Fonts/",
                "/Library/Fonts/",
                "/System/Library/Fonts/",
                "/Network/Library/Fonts/",
            };
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Create("Android")))
        {
            StandardFontLocations = new[]
            {
                "/system/fonts/"
            };
        }
        else
        {
            StandardFontLocations = [];
        }
    }

    public SystemFontCollection()
    {
        IEnumerable<string> paths;
        Native.MacSystemFontsEnumerator? nativeEnumerator = null;

        bool forceDirectoryEnumeration = AppContext.TryGetSwitch("Switch.PinataLabs.Typography.DoNotUseNativeSystemFontsEnumeration", out bool isEnabled) && isEnabled;
        if (!forceDirectoryEnumeration && RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            nativeEnumerator = new Native.MacSystemFontsEnumerator();

            // The CTFontManagerCopyAvailableFontURLs method might return duplicate paths, hence the call to Distinct()
            paths = nativeEnumerator.Distinct();

            this.searchDirectories = [];
        }
        else
        {
            string[] expanded = StandardFontLocations.Select(x => Environment.ExpandEnvironmentVariables(x)).ToArray();
            string[] existingDirectories = expanded.Where(x => Directory.Exists(x)).ToArray();

            // We do this to provide a consistent experience with case sensitive file systems.
            paths = existingDirectories
                .SelectMany(x => Directory.EnumerateFiles(x, "*.*", SearchOption.AllDirectories))
                .Where(x => Path.GetExtension(x).Equals(".ttf", StringComparison.OrdinalIgnoreCase)
                            || Path.GetExtension(x).Equals(".ttc", StringComparison.OrdinalIgnoreCase)
                            || Path.GetExtension(x).Equals(".otf", StringComparison.OrdinalIgnoreCase));

            this.searchDirectories = existingDirectories;
        }

        this.collection = CreateSystemFontCollection(paths, this.searchDirectories);

        nativeEnumerator?.Dispose();
    }

    /// <inheritdoc/>
    public IEnumerable<FontFamily> Families => this.collection.Families;

    /// <inheritdoc/>
    public IEnumerable<string> SearchDirectories => this.searchDirectories;

    /// <inheritdoc/>
    public FontFamily Get(string name) => this.collection.Get(name);

    /// <inheritdoc/>
    public bool TryGet(string name, out FontFamily family)
        => this.collection.TryGet(name, out family);

    /// <inheritdoc/>
    public IEnumerable<FontFamily> GetByCulture(CultureInfo culture)
        => this.collection.GetByCulture(culture);

    /// <inheritdoc/>
    public FontFamily Get(string name, CultureInfo culture)
        => this.collection.Get(name, culture);

    /// <inheritdoc/>
    public bool TryGet(string name, CultureInfo culture, out FontFamily family)
        => this.collection.TryGet(name, culture, out family);

    /// <inheritdoc/>
    IReadOnlyList<FontMetrics> IReadOnlyFontMetricsCollection.GetAllMetrics(string name, CultureInfo culture)
        => ((IReadOnlyFontMetricsCollection)this.collection).GetAllMetrics(name, culture);

    /// <inheritdoc/>
    IEnumerator<FontMetrics> IReadOnlyFontMetricsCollection.GetEnumerator()
        => ((IReadOnlyFontMetricsCollection)this.collection).GetEnumerator();

    internal static FontCollection CreateSystemFontCollection(IEnumerable<string> paths, IReadOnlyCollection<string> searchDirectories)
    {
        var collection = new FontCollection(searchDirectories);

        foreach (string path in paths)
        {
            try
            {
                foreach (FileFontMetrics face in LoadFacesWithOutlines(path))
                {
                    ((IFontMetricsCollection)collection).AddMetrics(face, CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                // We swallow exceptions installing system fonts as we hold no guarantees about permissions etc.
            }
        }

        return collection;
    }

    // A system font can be picked for fallback, so a face that draws nothing is left out, such as PingFang of macOS,
    // which keeps its outlines in Apple's 'hvgl' table. Only the table directory is read to decide.
    private static List<FileFontMetrics> LoadFacesWithOutlines(string path)
    {
        using FileStream fs = File.OpenRead(path);
        uint[] offsets = path.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase)
            ? TtcHeader.Read(new BigEndianBinaryReader(fs, true)).OffsetTable
            : [0];

        List<FileFontMetrics> faces = new(offsets.Length);
        foreach (uint offset in offsets)
        {
            fs.Position = offset;
            var reader = new FontReader(fs);
            if (reader.GetHeader(GlyphTable.TableName) is not null
                || reader.GetHeader(Cff1Table.TableName) is not null
                || reader.GetHeader(Cff2Table.TableName) is not null)
            {
                faces.Add(new FileFontMetrics(FontDescription.LoadDescription(reader), path, offset));
            }
        }

        return faces;
    }
}
