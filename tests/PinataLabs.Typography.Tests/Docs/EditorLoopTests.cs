// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Docs;

/// <summary>
/// The hit testing page of the docs website shows the marked parts of EditorLoop.cs as its code blocks. These tests check that
/// the page shows each part as it compiles, and that each sample gives what the page says it gives. The font is the one
/// of <see cref="CaretPositionTests"/>, at 100 points, where <c>a b c</c> are 60 pixels wide each.
/// </summary>
public class EditorLoopTests
{
    private static readonly Font CaretFont = new FontCollection().Add(TestFonts.CaretPositionsFile).CreateFont(100);

    private static TextOptions Options => new(CaretFont);

    [Test]
    public async Task ThePageShowsEachSampleAsItCompiles()
    {
        string[] page = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Docs", "hit-testing-and-selection.md"));
        string[] source = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Docs", "EditorLoop.cs.txt"));

        string shown = string.Join("\n\n----\n\n", Blocks(page, "```csharp", "```"));
        string compiled = string.Join("\n\n----\n\n", Blocks(source, "// <docs>", "// </docs>"));

        await Assert.That(shown).IsEqualTo(compiled);
    }

    [Test]
    public async Task ACaretFromAHitIsAtThePointer()
    {
        LaidOutText laidOut = EditorLoop.LayOutOnce(Options);
        LineMetrics line = laidOut.Lines[0];

        // 100 is in the right half of "b", which runs from 60 to 120.
        (TextHit hit, CaretPosition caret) = EditorLoop.PlaceTheCaret(laidOut, new Vector2(line.Start.X + 100, line.Start.Y + 10));

        await Assert.That(hit.StringIndex).IsEqualTo(1);
        await Assert.That(hit.IsTrailing).IsTrue();
        await Assert.That(hit.IsInside).IsTrue();
        await Assert.That(caret.Start.X).IsEqualTo(line.Start.X + 120).Within(0.01F);
    }

    [Test]
    public async Task APointPastTheEndIsMovedToTheLastGrapheme()
    {
        (TextHit hit, CaretPosition caret) = EditorLoop.PastTheEnd(Options);

        await Assert.That(hit.StringIndex).IsEqualTo(2);
        await Assert.That(hit.IsTrailing).IsTrue();
        await Assert.That(hit.IsInside).IsFalse();
        await Assert.That(caret.Start.X).IsEqualTo(180F).Within(0.01F);
    }

    [Test]
    public async Task ABidiBoundaryHasTwoCarets()
    {
        (CaretPosition afterLatin, CaretPosition beforeHebrew) = EditorLoop.TwoCaretsAtABidiBoundary(Options);

        // "abc" ends at 180, and the Hebrew run, 150 wide, ends at 330.
        await Assert.That(afterLatin.Start.X).IsEqualTo(180F).Within(0.01F);
        await Assert.That(afterLatin.IsRightToLeft).IsFalse();
        await Assert.That(beforeHebrew.Start.X).IsEqualTo(330F).Within(0.01F);
        await Assert.That(beforeHebrew.IsRightToLeft).IsTrue();
    }

    [Test]
    public async Task TheCaretAndAHitBelowATrailingBreakAreOnTheEmptyLine()
    {
        (LaidOutText laidOut, CaretPosition caret, bool onTheEmptyLine, TextHit hit) = EditorLoop.TheEmptyLastLine(Options);

        await Assert.That(laidOut.Lines.Length).IsEqualTo(1);
        await Assert.That(onTheEmptyLine).IsTrue();
        await Assert.That(caret.LineIndex).IsEqualTo(1);
        await Assert.That(hit.StringIndex).IsEqualTo(laidOut.TextLength);
        await Assert.That(hit.LineIndex).IsEqualTo(1);
        await Assert.That(laidOut.GetCaretPosition(hit.StringIndex, hit.IsTrailing)).IsEqualTo(caret);
    }

    [Test]
    public async Task ThePointPastTheExtentOfASoftWrappedLineHitsTheSpace()
    {
        TextHit hit = EditorLoop.TheSpaceAtASoftBreak(Options);

        await Assert.That(hit.StringIndex).IsEqualTo(3);
        await Assert.That(hit.IsInside).IsTrue();
        await Assert.That(hit.LineIndex).IsEqualTo(0);
    }

    [Test]
    public async Task ASelectionSnapsToGraphemes()
    {
        (FontRectangle[] rectangles, FontRectangle[] snapped) = EditorLoop.Select(Options);

        // "a" with its accent is 60 wide, and so is "b".
        await Assert.That(rectangles.Length).IsEqualTo(1);
        await Assert.That(rectangles[0].Width).IsEqualTo(120F).Within(0.01F);
        await Assert.That(snapped.Length).IsEqualTo(1);
        await Assert.That(snapped[0].X).IsEqualTo(0F).Within(0.01F);
        await Assert.That(snapped[0].Width).IsEqualTo(60F).Within(0.01F);
    }

    [Test]
    public async Task ASelectedLineBreakDrawsNoRectangle()
    {
        (FontRectangle[] acrossTheBreak, FontRectangle[] theBreakAlone) = EditorLoop.SelectALineBreak(Options);

        await Assert.That(acrossTheBreak.Length).IsEqualTo(2);
        await Assert.That(acrossTheBreak[0].Width).IsEqualTo(120F).Within(0.01F);
        await Assert.That(acrossTheBreak[1].Width).IsEqualTo(60F).Within(0.01F);
        await Assert.That(theBreakAlone).IsEmpty();
    }

    [Test]
    public async Task TheTextBoxSelectsByDragging()
    {
        TextBox box = new(Options) { Text = "abc\nabc" };
        LaidOutText laidOut = TextMeasurer.Layout(box.Text, Options);
        LineMetrics first = laidOut.Lines[0];
        LineMetrics second = laidOut.Lines[1];

        // Press in the right half of "a" on the first line, and drag to the left half of "b" on the second.
        box.PointerDown(new Vector2(first.Start.X + 40, first.Start.Y + 10), shift: false);
        await Assert.That(box.Selection).IsEmpty();
        await Assert.That(box.Caret.Start.X).IsEqualTo(60F).Within(0.01F);

        box.PointerMove(new Vector2(second.Start.X + 70, second.Start.Y + 10));
        FontRectangle[] selection = box.Selection;

        // "bc\na": "bc" on the first line and "a" on the second.
        await Assert.That(selection.Length).IsEqualTo(2);
        await Assert.That(selection[0].X).IsEqualTo(60F).Within(0.01F);
        await Assert.That(selection[0].Width).IsEqualTo(120F).Within(0.01F);
        await Assert.That(selection[1].Width).IsEqualTo(60F).Within(0.01F);
        await Assert.That(box.Caret.LineIndex).IsEqualTo(1);

        // Shift and a press before "a" on the first line keep the anchor, so the selection is now the "a" alone.
        box.PointerDown(new Vector2(first.Start.X + 5, first.Start.Y + 10), shift: true);
        await Assert.That(box.Selection.Length).IsEqualTo(1);
        await Assert.That(box.Selection[0].Width).IsEqualTo(60F).Within(0.01F);
    }

    // Each block of lines between a line that starts with the opening text and the next line that is the closing text, both
    // trimmed, without the common indentation and the blank lines at the end.
    private static List<string> Blocks(string[] lines, string open, string close)
    {
        List<string> blocks = [];
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].TrimStart().StartsWith(open, StringComparison.Ordinal))
            {
                continue;
            }

            int end = Array.FindIndex(lines, i + 1, line => line.Trim() == close);
            int last = Array.FindLastIndex(lines, end - 1, line => line.Trim().Length > 0);
            string[] body = lines[(i + 1)..(last + 1)];
            int indent = body.Where(line => line.Trim().Length > 0).Min(line => line.Length - line.TrimStart().Length);
            blocks.Add(string.Join('\n', body.Select(line => line.Length >= indent ? line[indent..] : line.TrimStart())));
            i = end;
        }

        return blocks;
    }
}
