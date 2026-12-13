// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// The 'cmap' table maps a character and the variation selector after it to one glyph (#331). Segoe UI Emoji has a
/// format 14 subtable with U+FE0F, so the glyph IDs here are those that HarfBuzz 15.0.0 gives for the font.
/// </summary>
public class VariationSequenceTests
{
    [Test]
    [Arguments("\U0001F481\U0001F3FB\u200D\u2642\uFE0F", 7133)]
    [Arguments("\U0001F481\U0001F3FB\u200D\u2642", 7133)]
    [Arguments("\U0001F481\u200D\u2642\uFE0F", 7116)]
    [Arguments("\U0001F481\u200D\u2642", 7116)]
    [Arguments("\U0001F3F3\uFE0F\u200D\U0001F308", 6000)]
    public async Task ZwjSequenceWithVariationSequenceFormsItsLigature(string text, int glyphId)
    {
        Font font = new FontCollection().Add(TestFonts.SegoeuiEmojiFile).CreateFont(12);

        ShapedGlyph[] glyphs = TextShaper.Shape(font, text);

        await Assert.That(glyphs.Select(g => (int)g.GlyphId)).IsEquivalentTo([glyphId]);
    }
}
