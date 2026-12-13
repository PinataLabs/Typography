---
title: Installation
description: Add PinataLabs.Typography to a .NET project from NuGet, or build it from source.
---

## Requirements

- Your project must target **.NET Standard 2.1**, **.NET 8**, **.NET 10** or **.NET 11**. The package
  contains builds for `netstandard2.1`, `net8.0`, `net10.0` and `net11.0`.
- The library has no native dependencies. It depends on `PinataLabs.Typography.Unicode`, at exactly its
  own version. That package is part of the same repository and has no font code. The `netstandard2.1`
  build also depends on `System.Runtime.CompilerServices.Unsafe`. The other builds have no other
  package dependency. It runs on Windows, Linux, macOS and any other platform that .NET supports.

## Get the package

Install the package from [NuGet](https://www.nuget.org/packages/PinataLabs.Typography):

```bash
dotnet add package PinataLabs.Typography
```

NuGet also installs `PinataLabs.Typography.Unicode`, at the same version.

To use only the Unicode algorithms and character properties, without the font code, install
[`PinataLabs.Typography.Unicode`](https://www.nuget.org/packages/PinataLabs.Typography.Unicode) on its own:

```bash
dotnet add package PinataLabs.Typography.Unicode
```

## Versions and these guides

The latest package on NuGet is version 1.0.1. These guides describe the `main` branch of the
repository, so they also cover changes that are not on NuGet yet. The
[Unreleased section of the changelog](https://github.com/PinataLabs/Typography/blob/main/CHANGELOG.md#unreleased)
lists those changes. They come to NuGet in the next release. To use them now,
[build from source](#build-from-source).

## Build from source

Build from source to try a change that is not yet released.

1. Clone the repository and build it:

   ```bash
   git clone https://github.com/PinataLabs/Typography
   cd Typography
   dotnet build PinataLabs.Typography.slnx -c Release
   ```

   To build the repository you must install the **.NET 11 SDK**, version `11.0.100` or later.
   The file `global.json` pins this SDK. If it is not installed, `dotnet build`
   stops with an SDK-not-found error. This applies only to building the library. Your own project
   can use any SDK that supports its target framework.

2. Choose one of these ways to use the library from your project.

### Option 1: project reference

Add a reference to the library project:

```bash
dotnet add reference path/to/Typography/src/PinataLabs.Typography/PinataLabs.Typography.csproj
```

### Option 2: local NuGet package

1. Make the packages in a local folder. `PinataLabs.Typography` depends on `PinataLabs.Typography.Unicode`
   at the same version, so pack both:

   ```bash
   dotnet pack src/PinataLabs.Typography.Unicode -c Release -o ./artifacts
   dotnet pack src/PinataLabs.Typography -c Release -o ./artifacts
   ```

2. In your project, install the package from that folder:

   ```bash
   dotnet add package PinataLabs.Typography --source path/to/Typography/artifacts
   ```

   A local build has the version `0.0.1`. Official builds take their version from the Git tag.

## Software bill of materials

Each released package contains an SPDX software bill of materials at
`_manifest/spdx_2.2/manifest.spdx.json` inside the `.nupkg`. Each GitHub release also has a CycloneDX
file (`.cdx.json`) for each package. Both list the package and its NuGet dependencies. A package that
you build yourself has no bill of materials.

## Check the installation

Add this code to a console application. It lists the font families installed on the machine:

```csharp
using PinataLabs.Typography;

foreach (FontFamily family in SystemFonts.Families)
{
    Console.WriteLine(family.Name);
}
```

If the program prints font names, the library works. On a container or a server with no fonts
installed, the list is empty. [System fonts](./fonts/system-fonts.md) tells you where the library
looks for fonts.

## Next step

Go to [Getting started](./getting-started.md) to load a font and measure text.
