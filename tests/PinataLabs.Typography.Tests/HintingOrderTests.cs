// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

// FreeType hints each glyph from the control values and storage that the 'prep' program leaves, so the glyph programs of
// Sumana, which write both, give the same outline whatever text the font hinted before.
public class HintingOrderTests
{
    [Test]
    [Arguments(12F)]
    [Arguments(16F)]
    [Arguments(21F)]
    [Arguments(33F)]
    public async Task TextHintedInEitherOrderHasTheSameOutline(float size)
    {
        const string first = "The quick brown fox";
        const string second = "Déjà vu (Ā)";

        Font forward = CreateFont(size);
        List<Vector2> firstThenSecond = Render(first, forward);
        List<Vector2> secondAfterFirst = Render(second, forward);

        Font reverse = CreateFont(size);
        List<Vector2> secondThenFirst = Render(second, reverse);
        List<Vector2> firstAfterSecond = Render(first, reverse);

        await Assert.That(firstAfterSecond.SequenceEqual(firstThenSecond)).IsTrue();
        await Assert.That(secondAfterFirst.SequenceEqual(secondThenFirst)).IsTrue();
    }

    private static Font CreateFont(float size) => new FontCollection().Add(TestFonts.SumanaRegularFile).CreateFont(size);

    private static List<Vector2> Render(string text, Font font)
    {
        GlyphRenderer renderer = new();
        TextRenderer.RenderTextTo(renderer, text, new TextOptions(font) { HintingMode = HintingMode.Standard });
        return renderer.ControlPoints;
    }
}
