// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

public class ArabicStretchLayoutTests
{
    // The piastre font of the HarfBuzz suite in-house/arabic-stch.tests, where U+0891 stretches over the four digits after it.
    private static readonly string PiastreFontPath = Path.Combine(
        TestEnvironment.SolutionDirectoryFullPath, "tests", "HarfBuzzShapingData", "in-house", "fonts", "507637795ce4f2975593da54d12b46f76c7cc4cc.ttf");

    [Test]
    public async Task TextLayoutStretchesAPiastreSignOverTheDigitsAfterIt()
    {
        if (!File.Exists(PiastreFontPath))
        {
            Skip.Test($"{PiastreFontPath} is missing. Run python tests/tools/fetch_harfbuzz_shaping_tests.py to fetch it.");
        }

        Font font = new FontCollection().Add(PiastreFontPath).CreateFont(1000);
        TextOptions options = new(font) { TextDirection = TextDirection.LeftToRight };

        IReadOnlyList<GlyphLayout> glyphs = TextLayout.GenerateLayout("\u0891\u0661\u0662\u0663\u0664\u066B".AsSpan(), options);

        // HarfBuzz gives the head, eight repeats and the tail for U+0891, then the five glyphs of the number.
        await Assert.That(glyphs.Count).IsEqualTo(15);
    }
}
