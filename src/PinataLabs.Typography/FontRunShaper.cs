// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Shapes the text of one font run: it maps the characters to glyphs, applies GSUB and fills the positioning collection.
/// </summary>
internal static class FontRunShaper
{
    /// <summary>
    /// Shapes a text of one font, one direction and, when the options name it, one script: the same steps as the layout
    /// takes for one text run, with GPOS and the kerning after them. The text is not split into lines or into bidi runs.
    /// </summary>
    /// <param name="font">The font of the text.</param>
    /// <param name="text">The text.</param>
    /// <param name="options">The options of the shaping.</param>
    /// <param name="direction">The direction of every character, which is not <see cref="TextDirection.Auto"/>.</param>
    /// <param name="style">The run whose text attributes and decorations the glyphs take, or <see langword="null"/> for none.</param>
    /// <returns>The glyphs of the text in logical order, with their advances and offsets in font units.</returns>
    public static GlyphPositioningCollection Shape(Font font, ReadOnlySpan<char> text, TextOptions options, TextDirection direction, TextRun? style = null)
    {
        GlyphSubstitutionCollection substitutions = new(options);
        GlyphPositioningCollection positionings = new(options);
        TextRun[] textRuns =
        [
            new()
            {
                Start = 0,
                End = text.GetGraphemeCount(),
                Font = font,
                TextAttributes = style?.TextAttributes ?? default,
                TextDecorations = style?.TextDecorations ?? default,
            }
        ];
        BidiRun[] bidiRuns = [new((BidiCharacterType)direction, (int)direction, 0, CodePoint.GetCodePointCount(text))];
        int textRunIndex = 0;
        int codePointIndex = 0;
        int bidiRunIndex = 0;
        Shape(text, default, default, 0, textRuns, ref textRunIndex, ref codePointIndex, ref bidiRunIndex, null, font, bidiRuns, substitutions, positionings);
        font.FontMetrics.UpdatePositions(positionings);
        positionings.HideDefaultIgnorables();
        ArabicShaper.ApplyStretch(positionings);
        return positionings;
    }

    /// <summary>
    /// Maps the characters of a text run to the glyphs of a font, applies GSUB to them, and adds the glyphs to the
    /// positioning collection, or updates its fallback glyphs when the run is a fallback run. GPOS comes after, with
    /// <see cref="FontMetrics.UpdatePositions"/>, once every run has its glyphs.
    /// </summary>
    /// <param name="text">The text of the run.</param>
    /// <param name="textBefore">The text before the run, which gives the letters at its start their joining form.</param>
    /// <param name="textAfter">The text after the run.</param>
    /// <param name="start">The index of the first grapheme of the run in the text.</param>
    /// <param name="textRuns">The text runs of the text.</param>
    /// <param name="textRunIndex">The index of the text run that the next grapheme belongs to.</param>
    /// <param name="codePointIndex">The index of the next codepoint in the text.</param>
    /// <param name="bidiRunIndex">The index of the bidi run that the next codepoint belongs to.</param>
    /// <param name="fallbackUnit">
    /// What the font replaces of the glyphs that an earlier font lacks, or <see langword="null"/> for the font of the run.
    /// </param>
    /// <param name="font">The font of the run.</param>
    /// <param name="bidiRuns">The bidi runs of the text.</param>
    /// <param name="substitutions">The collection of glyphs to shape, which this method clears first.</param>
    /// <param name="positionings">The collection that receives the shaped glyphs.</param>
    /// <returns><see langword="true"/> if no glyph of the text needs a fallback font any more.</returns>
    public static bool Shape(
        ReadOnlySpan<char> text,
        ReadOnlySpan<char> textBefore,
        ReadOnlySpan<char> textAfter,
        int start,
        IReadOnlyList<TextRun> textRuns,
        ref int textRunIndex,
        ref int codePointIndex,
        ref int bidiRunIndex,
        FallbackUnit? fallbackUnit,
        Font font,
        BidiRun[] bidiRuns,
        GlyphSubstitutionCollection substitutions,
        GlyphPositioningCollection positionings)
    {
        // For each run we start with a fresh substitution collection to avoid
        // overwriting the glyph ids.
        substitutions.Clear();
        substitutions.SetContext(textBefore, textAfter);
        HashSet<int>? unresolvedGraphemes = fallbackUnit == FallbackUnit.GraphemeCluster ? positionings.GetUnresolvedGraphemes() : null;
        substitutions.UnresolvedOffsets = fallbackUnit switch
        {
            FallbackUnit.GraphemeCluster => [],
            FallbackUnit.Character => positionings.GetUnresolvedOffsets(),
            _ => null,
        };
        substitutions.GraphemeOffsets = fallbackUnit == FallbackUnit.GraphemeCluster ? [] : null;

        // Enumerate through each grapheme in the text.
        int graphemeIndex = start;
        int textIndex = textBefore.Length;
        var graphemeEnumerator = new SpanGraphemeEnumerator(text);
        while (graphemeEnumerator.MoveNext())
        {
            int graphemeMax = graphemeEnumerator.Current.Length - 1;
            int graphemeCodePointIndex = 0;
            int charIndex = 0;
            substitutions.GraphemeOffsets?.Add(codePointIndex);

            if (graphemeIndex == textRuns[textRunIndex].End)
            {
                textRunIndex++;
            }

            // Now enumerate through each codepoint in the grapheme.
            bool skipNextCodePoint = false;
            var codePointEnumerator = new SpanCodePointEnumerator(graphemeEnumerator.Current);
            while (codePointEnumerator.MoveNext())
            {
                if (unresolvedGraphemes?.Contains(graphemeIndex) == true)
                {
                    substitutions.UnresolvedOffsets!.Add(codePointIndex);
                }

                int codePointTextIndex = textIndex;
                textIndex += codePointEnumerator.Current.Utf16SequenceLength;
                if (codePointIndex == bidiRuns[bidiRunIndex].End)
                {
                    bidiRunIndex++;
                }

                if (skipNextCodePoint)
                {
                    codePointIndex++;
                    graphemeCodePointIndex++;
                    continue;
                }

                int charsConsumed = 0;
                CodePoint current = codePointEnumerator.Current;
                charIndex += current.Utf16SequenceLength;
                CodePoint? next = graphemeCodePointIndex < graphemeMax
                    ? CodePoint.DecodeFromUtf16At(graphemeEnumerator.Current, charIndex, out charsConsumed)
                    : null;

                charIndex += charsConsumed;

                // Get the glyph id for the codepoint and add to the collection.
                font.FontMetrics.TryGetGlyphId(current, next, out ushort glyphId, out skipNextCodePoint);
                substitutions.AddGlyph(glyphId, current, (TextDirection)bidiRuns[bidiRunIndex].Direction, textRuns[textRunIndex], codePointIndex, codePointTextIndex, graphemeIndex);

                codePointIndex++;
                graphemeCodePointIndex++;
            }

            graphemeIndex++;
        }

        // Apply the simple and complex substitutions.
        GlyphNormalizer.Normalize(font.FontMetrics, substitutions);
        SubstituteBidiMirrors(font.FontMetrics, substitutions);
        SubstituteVerticalForms(font.FontMetrics, substitutions);
        font.FontMetrics.ApplySubstitution(substitutions);

        return fallbackUnit is null
            ? positionings.TryAdd(font, substitutions)
            : positionings.TryUpdate(font, substitutions, fallbackUnit.Value);
    }

    /// <summary>
    /// Replaces the glyphs that the fonts of the text runs lack with the glyphs of the fallback fonts. A grapheme cluster
    /// takes the first fallback font that has a glyph for each of its characters, as a browser takes one font for a
    /// grapheme cluster (CSS Fonts Level 4, cluster matching). When no fallback font has them all, each character with a
    /// missing glyph takes the first fallback font that has it, and the other characters keep their font.
    /// </summary>
    /// <param name="text">The whole text.</param>
    /// <param name="textRuns">The text runs of the text.</param>
    /// <param name="fallbackFonts">The fallback fonts, in the order of their use.</param>
    /// <param name="bidiRuns">The bidi runs of the text.</param>
    /// <param name="substitutions">The collection of glyphs to shape, which each pass clears first.</param>
    /// <param name="positionings">The glyphs of the text runs.</param>
    public static void ShapeFallbacks(
        ReadOnlySpan<char> text,
        IReadOnlyList<TextRun> textRuns,
        IReadOnlyList<Font> fallbackFonts,
        BidiRun[] bidiRuns,
        GlyphSubstitutionCollection substitutions,
        GlyphPositioningCollection positionings)
    {
        foreach (FallbackUnit unit in (ReadOnlySpan<FallbackUnit>)[FallbackUnit.GraphemeCluster, FallbackUnit.Character])
        {
            if (unit == FallbackUnit.Character && !positionings.NeedsCharacterFallback)
            {
                return;
            }

            foreach (Font font in fallbackFonts)
            {
                int textRunIndex = 0;
                int codePointIndex = 0;
                int bidiRunIndex = 0;
                if (Shape(text, [], [], 0, textRuns, ref textRunIndex, ref codePointIndex, ref bidiRunIndex, unit, font, bidiRuns, substitutions, positionings))
                {
                    return;
                }
            }
        }
    }

    private static void SubstituteBidiMirrors(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        for (int i = 0; i < collection.Count; i++)
        {
            GlyphShapingData data = collection[i];

            if (data.Direction != TextDirection.RightToLeft)
            {
                continue;
            }

            if (!CodePoint.TryGetBidiMirror(data.CodePoint, out CodePoint mirror))
            {
                continue;
            }

            if (fontMetrics.TryGetGlyphId(mirror, out ushort glyphId))
            {
                collection.Replace(i, glyphId);
            }
        }
    }

    /// <summary>
    /// Substitutes cmap vertical presentation forms for fonts that do not provide a <c>vert</c> feature.
    /// The substitution only applies to vertical layouts and glyphs that are laid out upright; when the
    /// font has a <c>vert</c> feature that feature is authoritative.
    /// </summary>
    private static void SubstituteVerticalForms(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        LayoutMode layoutMode = collection.TextOptions.LayoutMode;
        if (!(layoutMode.IsVertical() || layoutMode.IsVerticalMixed()) || HasVertFeature(fontMetrics))
        {
            return;
        }

        for (int i = 0; i < collection.Count; i++)
        {
            GlyphShapingData data = collection[i];
            bool isTransformRotate = CodePoint.GetVerticalOrientationType(data.CodePoint) is VerticalOrientationType.TransformRotate;
            if (!isTransformRotate && !AdvancedTypographicUtils.IsVerticalGlyph(data.CodePoint, layoutMode, false))
            {
                continue;
            }

            if (!CodePoint.TryGetVerticalMirror(data.CodePoint, out CodePoint mirror))
            {
                continue;
            }

            if (fontMetrics.TryGetGlyphId(mirror, out ushort glyphId))
            {
                collection.Replace(i, glyphId);

                // A Tr glyph with a cmap vertical presentation form is laid out upright.
                data.HasVerticalForm |= isTransformRotate;
            }
        }
    }

    private static bool HasVertFeature(FontMetrics fontMetrics)
    {
        Tag vert = Tag.Parse("vert");
        foreach (FeatureTable feature in fontMetrics.GetGSubTable().FeatureList.FeatureTables)
        {
            if (feature.FeatureTag == vert)
            {
                return true;
            }
        }

        return false;
    }
}
