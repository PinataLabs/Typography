// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// Upright text in a vertical line reads from the top of the column to its bottom in the order of its characters, as CSS
/// <c>text-orientation: upright</c> reads it, which treats every character as strong left to right for bidi. A
/// right-to-left script that vertical mixed text turns sideways keeps its direction (issue #226).
/// </summary>
public class VerticalRightToLeftTests
{
    private const string Hebrew = "שלום";
    private const string Arabic = "كتاب";

    [Test]
    [Arguments(Hebrew, LayoutMode.VerticalLeftRight, TextDirection.Auto)]
    [Arguments(Hebrew, LayoutMode.VerticalRightLeft, TextDirection.Auto)]
    [Arguments(Hebrew, LayoutMode.VerticalLeftRight, TextDirection.RightToLeft)]
    [Arguments(Arabic, LayoutMode.VerticalLeftRight, TextDirection.Auto)]
    public async Task UprightRightToLeftWordGoesDownTheColumnInLogicalOrder(string text, LayoutMode mode, TextDirection direction)
    {
        IReadOnlyList<GlyphLayout> glyphs = Layout(text, new TextOptions(CreateFont()) { LayoutMode = mode, TextDirection = direction });

        await Assert.That(CodePointsFromTop(glyphs)).IsEqualTo(text);
        await Assert.That(CodePointsInLayoutOrder(glyphs)).IsEqualTo(text);
    }

    [Test]
    [Arguments(TextDirection.Auto)]
    [Arguments(TextDirection.RightToLeft)]
    public async Task UprightRightToLeftLineAlignedToStartBeginsAtTheTopOfTheColumn(TextDirection direction)
    {
        Font font = CreateFont();
        TextOptions options = new(font)
        {
            LayoutMode = LayoutMode.VerticalLeftRight,
            TextDirection = direction,
            TextAlignment = TextAlignment.Start,
            WrappingLength = 2000,
        };

        IReadOnlyList<GlyphLayout> glyphs = Layout(Hebrew, options);

        await Assert.That(glyphs.Min(g => g.PenLocation.Y)).IsEqualTo(0F);
        await Assert.That(glyphs[0].CodePoint.Value).IsEqualTo(Hebrew[0]);
    }

    [Test]
    public async Task SidewaysRightToLeftWordOfVerticalMixedTextGoesUpTheColumn()
    {
        IReadOnlyList<GlyphLayout> glyphs = Layout(Hebrew, new TextOptions(CreateFont()) { LayoutMode = LayoutMode.VerticalMixedLeftRight });

        await Assert.That(CodePointsFromTop(glyphs)).IsEqualTo(Reverse(Hebrew));
    }

    // The copyright and registered signs are upright in vertical mixed text and take the direction of the Hebrew
    // letters around them. The sideways letters go up the column and the upright signs go down it, where bidi puts them.
    [Test]
    public async Task UprightRunInsideSidewaysRightToLeftTextOfVerticalMixedTextGoesDownTheColumn()
    {
        const string text = "א©®ב";
        IReadOnlyList<GlyphLayout> glyphs = Layout(text, new TextOptions(CreateFont()) { LayoutMode = LayoutMode.VerticalMixedLeftRight });

        await Assert.That(CodePointsFromTop(glyphs)).IsEqualTo("ב©®א");
    }

    private static Font CreateFont() => new FontCollection().Add(TestFonts.GetPath("DejaVuSans.ttf")).CreateFont(20);

    private static IReadOnlyList<GlyphLayout> Layout(string text, TextOptions options)
        => TextLayout.GenerateLayout(text.AsSpan(), options);

    private static string CodePointsFromTop(IReadOnlyList<GlyphLayout> glyphs)
        => string.Concat(glyphs.OrderBy(g => g.PenLocation.Y).Select(g => char.ConvertFromUtf32(g.CodePoint.Value)));

    private static string CodePointsInLayoutOrder(IReadOnlyList<GlyphLayout> glyphs)
        => string.Concat(glyphs.Select(g => char.ConvertFromUtf32(g.CodePoint.Value)));

    private static string Reverse(string text) => new([.. text.Reverse()]);
}
