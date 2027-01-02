// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A lookup can delete every glyph of a run before the later stages of the shaper, and the run then has no glyphs, as in
/// HarfBuzz. tests/tools/generate_deleted_run_font.py builds the font and checks it with HarfBuzz.
/// </summary>
public class DeletedRunTests
{
    [Test]
    [Arguments("a")]
    [Arguments("\u0628")]
    [Arguments("\u1100")]
    [Arguments("\u0915")]
    [Arguments("\u1780")]
    [Arguments("\u1000")]
    [Arguments("\u1B13")]
    public async Task ARunWithoutGlyphsGivesNone(string letter)
    {
        Font font = new FontCollection().Add(TestFonts.DeletedRunFile).CreateFont(12);

        await Assert.That(TextShaper.Shape(font, letter + letter)).IsEmpty();
        await Assert.That(TextShaper.Shape(font, letter + " ").Length).IsEqualTo(1);
    }
}
