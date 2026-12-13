# PinataLabs.Typography

![A piñata donkey setting metal type on a letterpress, under the word Typography](assets/logo.png)

[![NuGet](https://img.shields.io/nuget/v/PinataLabs.Typography.svg)](https://www.nuget.org/packages/PinataLabs.Typography)
[![NuGet Unicode](https://img.shields.io/nuget/v/PinataLabs.Typography.Unicode.svg?label=nuget%20unicode)](https://www.nuget.org/packages/PinataLabs.Typography.Unicode)
[![License: Apache 2.0](https://img.shields.io/badge/license-Apache%202.0-blue.svg)](LICENSE)
[![Documentation](https://img.shields.io/badge/docs-pinatalabs.github.io-blue.svg)](https://pinatalabs.github.io/Typography/)

PinataLabs.Typography is a cross-platform .NET library that loads fonts and lays out and measures text. It is written in C# and has no native dependencies.

Read the [documentation](https://pinatalabs.github.io/Typography/) for guides, the API reference and troubleshooting.

## Features

- Read font descriptions: name, family, subfamily and other string metadata.
- Load OpenType fonts with CFF1, CFF2 and TrueType outlines.
- Load TrueType fonts and TrueType collections (`.ttc`).
- Load [WOFF](https://www.w3.org/Submission/WOFF/) and [WOFF2](https://www.w3.org/TR/WOFF2) fonts.
- Load all compatible fonts installed on the machine (Windows, Linux and macOS).
- Choose a face by weight, width and slope with CSS font matching.
- Variable fonts at any instance: `fvar`, `avar`, `gvar`, `cvar`, CFF2 blends, `HVAR`, `VVAR`, `MVAR`, and GPOS and feature variations.
- Line breaking based on [UAX #14](https://www.unicode.org/reports/tr14/).
- The Unicode algorithms and character properties are also published without any font code, as `PinataLabs.Typography.Unicode`. It reports the Unicode version of its data as `UnicodeInfo.Version`.
- Left-to-right, right-to-left and bidirectional text.
- Ligatures, and the OpenType glyph substitution ([GSUB](https://learn.microsoft.com/typography/opentype/spec/gsub)) and glyph positioning ([GPOS](https://learn.microsoft.com/typography/opentype/spec/gpos)) features.
- Measure the size, advance and bounds of laid-out text.
- Shape a run into glyph IDs with clusters, advances and offsets, matching HarfBuzz 15.
- Line breaking, bidi paragraphs (UAX #9) and script and direction itemization as public APIs.
- Read TrueType, CFF and Type 1 font programs by glyph ID, and subset CFF and TrueType fonts with their glyph IDs kept.
- Read PDF font descriptor metrics and OS/2 embedding permissions.
- Map glyph names to Unicode with the Adobe Glyph List and the PDF standard encodings.
- Trimmable and Native AOT compatible on `net8.0` and later.

## Requirements

- The library targets `netstandard2.1`, `net8.0`, `net10.0` and `net11.0`.
- To build the repository, you must install the **.NET 11 SDK, RC2 or later** (`11.0.100-rc.2`). `global.json` pins this SDK. If it is not installed, `dotnet build` stops with an SDK-not-found error.

## Install

Install the package from [NuGet](https://www.nuget.org/packages/PinataLabs.Typography):

```bash
dotnet add package PinataLabs.Typography
```

`PinataLabs.Typography` depends on `PinataLabs.Typography.Unicode`, so NuGet installs both.

To use only the Unicode algorithms and character properties, without the font code, install [`PinataLabs.Typography.Unicode`](https://www.nuget.org/packages/PinataLabs.Typography.Unicode) on its own:

```bash
dotnet add package PinataLabs.Typography.Unicode
```

To build the library from source, see [Build and test](#build-and-test).

## Quick start

### Read a font description

```csharp
using System.Globalization;
using PinataLabs.Typography;

FontDescription description = FontDescription.LoadDescription("path/to/font.ttf");
string name = description.FontName(CultureInfo.InvariantCulture);
```

### Load fonts into a collection

```csharp
using PinataLabs.Typography;

FontCollection fonts = new();
FontFamily family = fonts.Add("path/to/font.ttf");
fonts.Add("path/to/other-font.woff2");

Font font = family.CreateFont(12);
```

### Use a system font

```csharp
using PinataLabs.Typography;

if (SystemFonts.TryGet("Arial", out FontFamily arial))
{
    Font font = arial.CreateFont(16);
}
```

### Measure text

```csharp
using PinataLabs.Typography;

TextOptions options = new(font);
FontRectangle size = TextMeasurer.MeasureSize("Hello, world!", options);
```

### Shape text

```csharp
using PinataLabs.Typography;

// The glyphs of the run, in visual order. The advances and offsets are in font design units, and each
// glyph has the UTF-16 index of its first character, so the "ffi" of "office" is one glyph at index 1.
ShapedGlyph[] glyphs = TextShaper.Shape(font, "office");
```

## Build and test

```bash
git clone https://github.com/PinataLabs/Typography
cd Typography
dotnet build PinataLabs.Typography.slnx -c Release
dotnet test PinataLabs.Typography.slnx -c Release
```

The tests run on `net8.0`, `net10.0` and `net11.0`, so you must install those runtimes.

## Contributing

Read the [contribution guide](.github/CONTRIBUTING.md) before you open an issue or a pull request. Report bugs and suggest changes in [GitHub Issues](https://github.com/PinataLabs/Typography/issues). This project follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## License and attribution

PinataLabs.Typography is licensed under the [Apache License, Version 2.0](LICENSE).

This project is derived from [SixLabors.Fonts](https://github.com/SixLabors/Fonts), Copyright (c) Six Labors, licensed under the Apache License, Version 2.0. It was forked at commit `32bef429` and has been modified by PinataLabs. It also includes build files from SixLabors SharedInfrastructure. PinataLabs.Typography is not affiliated with or endorsed by Six Labors. See [NOTICE](NOTICE) for the full attribution.
