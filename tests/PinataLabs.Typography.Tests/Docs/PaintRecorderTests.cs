// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Docs;

/// <summary>
/// The color font page of the docs website shows <see cref="PaintRecorder"/> as its example. These tests run the example,
/// and check that the page shows the code of PaintRecorder.cs, so the page cannot drift from code that compiles.
/// </summary>
public class PaintRecorderTests
{
    private const string Fence = "```csharp title=\"PaintRecorder.cs\"";

    private static readonly Font PaintFont = new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(100);

    [Test]
    public async Task TheColorFontPageShowsTheExampleAsItCompiles()
    {
        string[] page = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Docs", "color-fonts.md"));
        int start = Array.IndexOf(page, Fence);
        await Assert.That(start).IsGreaterThanOrEqualTo(0);
        int end = Array.IndexOf(page, "```", start + 1);
        string shown = string.Join('\n', page[(start + 1)..end]);

        await Assert.That(shown).IsEqualTo(ExampleWithoutHeaderAndNamespace());
    }

    [Test]
    public async Task ASolidFillIsClippedToTheGlyphOutline()
    {
        // Glyph 4 of ColrPaint.ttf, at U+E000, fills the outline of glyph 1, a box, with palette entry 0.
        PaintRecorder recorder = Record("\uE000");

        await Assert.That(string.Join('\n', recorder.Lines)).IsEqualTo(
            """
            glyph 4 ColrPaint
            push clip of 4 points
            fill #FF0000FF
            pop clip
            end glyph
            """.ReplaceLineEndings("\n"));
    }

    [Test]
    public async Task ACompositeIsTwoGroupsInsideTheClipBox()
    {
        // Glyph 57, composite_src_over, draws a triangle with a gradient as the backdrop, and a box in red at alpha 191 as the source.
        PaintRecorder recorder = Record(char.ConvertFromUtf32(0xE000 + 57 - 4));

        await Assert.That(string.Join('\n', recorder.Lines)).IsEqualTo(
            """
            glyph 57 ColrPaint
            push clip of 4 points
            push group
            push clip of 3 points
            linear gradient, 2 stops, Pad
            pop clip
            push group
            push clip of 4 points
            fill #FF0000BF
            pop clip
            pop group SourceOver
            pop group SourceOver
            pop clip
            end glyph
            """.ReplaceLineEndings("\n"));
    }

    private static PaintRecorder Record(string text)
    {
        PaintRecorder recorder = new();
        TextRenderer.RenderTextTo(recorder, text, new TextOptions(PaintFont));
        return recorder;
    }

    // The page shows the file from its first using directive, without the namespace declaration and the blank line after it.
    private static string ExampleWithoutHeaderAndNamespace()
    {
        string[] lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Docs", "PaintRecorder.cs.txt"));
        int first = Array.FindIndex(lines, line => line.StartsWith("using ", StringComparison.Ordinal));
        int ns = Array.FindIndex(lines, line => line.StartsWith("namespace ", StringComparison.Ordinal));
        return string.Join('\n', lines[first..ns].Concat(lines[(ns + 2)..]));
    }
}
