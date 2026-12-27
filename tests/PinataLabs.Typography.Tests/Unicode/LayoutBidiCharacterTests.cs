// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Unicode;

/// <summary>
/// Text layout gives a line the direction, the levels and the order of BidiCharacterTest.txt, as
/// <see cref="BidiParagraphTests"/> checks for <see cref="PinataLabs.Typography.Unicode.BidiParagraph"/> (issue #360).
/// </summary>
public class LayoutBidiCharacterTests
{
    [Test]
    public async Task PassesBidiCharacterTest()
    {
        List<Case> cases = [.. ReadCases()];
        Font font = TextLayoutTests.CreateFont(string.Concat(cases.SelectMany(c => c.Text.EnumerateRunes()).Distinct()));

        List<string> failures = [];
        foreach (Case c in cases)
        {
            string actual = Describe(c, font);
            if (actual != c.Expected)
            {
                failures.Add($"line {c.LineNumber} {c.Direction}: expected {c.Expected} but was {actual}");
            }
        }

        await Assert.That(failures.Take(10)).IsEmpty();
        await Assert.That(cases.Count).IsGreaterThan(90_000);
    }

    // The paragraph level, then the index and the level of each character in visual order. The file gives no place to a
    // character that rule X9 removes, which it marks with the level x, and layout keeps one, so this leaves it out. A
    // second line would show as a separator.
    private static string Describe(Case c, Font font)
    {
        TextLayout.TextBox box = TextLayout.ProcessText(c.Text, new TextOptions(font) { TextDirection = c.Direction });
        return string.Join(" | ", box.TextLines.Select(line => Describe(
            line.Direction == TextDirection.RightToLeft ? "1" : "0",
            Enumerable.Range(0, line.Count).Where(i => c.Levels[line[i].Offset] != "x").Select(i => $"{line[i].Offset}@{line[i].BidiLevel}"))));
    }

    private static string Describe(string paragraphLevel, IEnumerable<string> characters)
        => $"{paragraphLevel}: {string.Join(' ', characters)}";

    private static IEnumerable<Case> ReadCases()
    {
        int lineNumber = 0;
        foreach (string line in File.ReadLines(Path.Combine(TestEnvironment.UnicodeTestDataFullPath, "BidiCharacterTest.txt")))
        {
            lineNumber++;
            string content = line.Split('#')[0].Trim();
            if (content.Length == 0)
            {
                continue;
            }

            string[] fields = content.Split(';');
            string text = string.Concat(fields[0].Split(' ').Select(x => char.ConvertFromUtf32(Convert.ToInt32(x, 16))));
            TextDirection direction = fields[1] switch
            {
                "0" => TextDirection.LeftToRight,
                "1" => TextDirection.RightToLeft,
                _ => TextDirection.Auto,
            };

            string[] levels = fields[3].Split(' ');
            string expected = Describe(fields[2], fields[4].Split(' ').Select(x => $"{x}@{levels[int.Parse(x)]}"));
            yield return new(lineNumber, text, direction, levels, expected);
        }
    }

    private sealed record Case(int LineNumber, string Text, TextDirection Direction, string[] Levels, string Expected);
}
