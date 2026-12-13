// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.HarfBuzzShapingSuite;

/// <summary>
/// The runner reads whatever a <c>.tests</c> file holds, so a line it cannot map skips with a reason and never throws.
/// </summary>
public class ShapingSuiteParsingTests
{
    [Test]
    [Arguments("--features=kern=on")]
    [Arguments("--features=\"-kern=off,+liga\"")]
    [Arguments("--font-size=upem")]
    [Arguments("--font-size=1000,500")]
    [Arguments("--variations=wght=500")]
    [Arguments("--variations=\"wght 500,wdth=75\"")]
    public async Task OptionsThatTheRunnerMapsParse(string text)
    {
        await Assert.That(ShapingSuiteOptions.TryParse(text, string.Empty, out _, out string? skip)).IsTrue();
        await Assert.That(skip).IsNull();
    }

    [Test]
    [Arguments("--features=kern=maybe")]
    [Arguments("--features=kern=-1")]
    [Arguments("--features=+")]
    [Arguments("--font-size=large")]
    [Arguments("--font-size=1,2,3")]
    [Arguments("--variations=wght")]
    [Arguments("--variations=wght=heavy")]
    [Arguments("--variations==500")]
    [Arguments("--direction=")]
    public async Task OptionsThatTheRunnerCannotMapSkipWithAReason(string text)
    {
        await Assert.That(ShapingSuiteOptions.TryParse(text, string.Empty, out _, out string? skip)).IsFalse();
        await Assert.That(skip).IsNotNull();
    }

    [Test]
    public async Task FeatureValuesOnAndOffAreOneAndZero()
    {
        ShapingSuiteOptions.TryParse("--features=kern=off,liga=on,calt", string.Empty, out ShapingSuiteOptions? options, out _);

        await Assert.That(options!.Options.Features.Select(f => f.Enabled).ToArray()).IsEquivalentTo([false, true, true]);
    }

    // Without --direction, hb-shape takes the direction of the script of the first character that is not Common,
    // Inherited or Unknown, as hb_buffer_t::guess_segment_properties does, and left to right when there is none.
    [Test]
    [Arguments("", "\u061B\u061F", TextDirection.LeftToRight)]
    [Arguments("", "\u061B\u0628", TextDirection.RightToLeft)]
    [Arguments("", "\u064E\u05D0", TextDirection.RightToLeft)]
    [Arguments("", "abc", TextDirection.LeftToRight)]
    [Arguments("", "\u16A0", TextDirection.LeftToRight)]
    [Arguments("--script=arab", "\u061B\u061F", TextDirection.RightToLeft)]
    [Arguments("--script=latn", "\u0628", TextDirection.LeftToRight)]
    [Arguments("--direction=ltr", "\u0628", TextDirection.LeftToRight)]
    [Arguments("--direction=rtl", "abc", TextDirection.RightToLeft)]
    public async Task WithoutADirectionTheDirectionIsGuessedAsHbShapeGuessesIt(string text, string input, TextDirection expected)
    {
        ShapingSuiteOptions.TryParse(text, input, out ShapingSuiteOptions? options, out _);

        await Assert.That(options!.Options.Direction).IsEqualTo(expected);
    }

    // hb-shape reads hexadecimal code points with or without U+ or 0x, separated by commas or white space. A value that
    // is no scalar value skips the line, and a good line of the file still runs.
    [Test]
    public async Task UnicodesAreReadAsHbShapeReadsThem()
    {
        string path = Path.GetTempFileName();
        try
        {
            string[] lines =
            [
                "font.ttf;;U+0041,0x42 43,u+1F600;[]",
                "font.ttf;;U+D800;[]",
                "font.ttf;;U+110000;[]",
                "font.ttf;;U+zz;[]",
                "font.ttf;;U+0041;[]",
            ];
            File.WriteAllLines(path, lines);

            (ShapingSuiteCase Case, string? Skip)[] cases = [.. ShapingSuiteCase.Read("suite", path)];

            await Assert.That(cases[0].Case.Text).IsEqualTo("ABC\U0001F600");
            await Assert.That(cases[0].Skip).IsNull();
            await Assert.That(cases[1].Skip).IsNotNull();
            await Assert.That(cases[2].Skip).IsNotNull();
            await Assert.That(cases[3].Skip).IsNotNull();
            await Assert.That(cases[4].Skip).IsNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [Arguments(new byte[0])]
    [Arguments(new byte[] { 0, 1, 0, 0 })]
    [Arguments(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF })]
    [Arguments(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 })]
    public async Task AFontWithNoTableDirectoryIsNotSkippedAsAat(byte[] data)
    {
        await Assert.That(HarfBuzzShapingSuiteTests.LoadedFont.GetAatSkip(data)).IsNull();
    }
}
