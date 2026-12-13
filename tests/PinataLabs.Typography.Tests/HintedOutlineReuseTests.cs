// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

// A hinted outline that one layout makes may be drawn again by a later layout of the same font. Each test draws text
// on a font that has already drawn other text and on a font that has drawn nothing, and expects the same outline.
public class HintedOutlineReuseTests
{
    [Test]
    public async Task TextDrawnAgainHasTheSameHintedOutline()
    {
        Font font = CreateFont();
        TextOptions options = new(font) { HintingMode = HintingMode.Standard };
        List<Vector2> first = Render("Hello World", options);

        await Assert.That(Render("Hello World", options).SequenceEqual(first)).IsTrue();
    }

    // The base glyphs give the mark different offsets, which the mark is hinted at.
    [Test]
    public async Task MarkHintedAtAnotherOffsetIsNotReused()
    {
        const string text = "q́";
        Font font = CreateFont();
        Render("Q́", new TextOptions(font) { HintingMode = HintingMode.Standard });

        List<Vector2> actual = Render(text, new TextOptions(font) { HintingMode = HintingMode.Standard });
        List<Vector2> expected = Render(text, new TextOptions(CreateFont()) { HintingMode = HintingMode.Standard });

        await Assert.That(actual.SequenceEqual(expected)).IsTrue();
    }

    [Test]
    public async Task GlyphHintedUnrotatedIsNotReusedRotated()
    {
        const string text = "ab";
        Font font = CreateFont();
        Render(text, new TextOptions(font) { HintingMode = HintingMode.Standard });

        List<Vector2> actual = Render(text, new TextOptions(font) { HintingMode = HintingMode.Standard, LayoutMode = LayoutMode.VerticalMixedLeftRight });
        List<Vector2> expected = Render(text, new TextOptions(CreateFont()) { HintingMode = HintingMode.Standard, LayoutMode = LayoutMode.VerticalMixedLeftRight });

        await Assert.That(actual.SequenceEqual(expected)).IsTrue();
    }

    private static Font CreateFont() => new FontCollection().Add(TestFonts.OpenSansFile).CreateFont(15);

    private static List<Vector2> Render(string text, TextOptions options)
    {
        GlyphRenderer renderer = new();
        TextRenderer.RenderTextTo(renderer, text, options);
        return renderer.ControlPoints;
    }
}
