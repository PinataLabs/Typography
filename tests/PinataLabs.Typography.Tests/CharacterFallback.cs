// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// Runs the fallback pass of each character alone. The layout uses that pass for a grapheme cluster that no fallback
/// font draws whole. The test fonts of most fallback rows have the whole grapheme cluster, so the layout gives them the
/// glyphs of the fallback font alone, and only this pass shows how a fallback font draws a part of a grapheme cluster.
/// </summary>
internal static class CharacterFallback
{
    /// <summary>
    /// Shapes the text with the font, and then replaces each character with a missing glyph with the glyphs of the
    /// fallback font.
    /// </summary>
    /// <param name="text">The text, of one direction.</param>
    /// <param name="font">The font of the text.</param>
    /// <param name="fallback">The fallback font.</param>
    /// <returns>The glyphs in the order of the layout, by the character that each is at.</returns>
    public static List<GlyphMetrics> Shape(string text, Font font, Font fallback)
    {
        TextOptions options = new(font) { FallbackFontFamilies = [fallback.Family] };
        GlyphSubstitutionCollection substitutions = new(new ShapingContext(options));
        GlyphPositioningCollection positionings = new(new ShapingContext(options));
        TextRun[] textRuns = [new() { Start = 0, End = text.GetGraphemeCount(), Font = font }];
        int codePoints = CodePoint.GetCodePointCount(text);
        BidiRun[] bidiRuns = [new(BidiCharacterType.LeftToRight, 0, 0, codePoints)];
        foreach (FallbackUnit? unit in (ReadOnlySpan<FallbackUnit?>)[null, FallbackUnit.Character])
        {
            int textRunIndex = 0;
            int codePointIndex = 0;
            int bidiRunIndex = 0;
            FontRunShaper.Shape(text, [], [], 0, textRuns, ref textRunIndex, ref codePointIndex, ref bidiRunIndex, unit, unit is null ? font : fallback, bidiRuns, substitutions, positionings);
        }

        List<GlyphMetrics> glyphs = [];
        Dictionary<int, int> firstGlyphIndices = positionings.GetFirstGlyphIndices();
        for (int i = 0; i < codePoints; i++)
        {
            if (positionings.TryGetGlyphMetricsAtOffset(i, firstGlyphIndices, out _, out _, out _, out _, out _, out IReadOnlyList<GlyphMetrics>? metrics))
            {
                glyphs.AddRange(metrics);
            }
        }

        return glyphs;
    }
}
