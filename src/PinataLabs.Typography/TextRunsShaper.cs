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
/// Shapes the text runs of a text: it maps the characters to glyphs, applies GSUB, takes the glyphs that a font lacks from
/// the fallback fonts, and positions the glyphs. Text layout, <see cref="TextShaper"/> and <see cref="SoftHyphens"/> all
/// shape with it.
/// </summary>
internal static class TextRunsShaper
{
    /// <summary>
    /// Shapes a text of one font, one direction and, when the context names it, one script. The text is not split into
    /// lines or into bidi runs, and no fallback font draws the glyphs that the font lacks.
    /// </summary>
    /// <param name="font">The font of the text.</param>
    /// <param name="text">The text.</param>
    /// <param name="context">The shaping context of the text.</param>
    /// <param name="direction">The direction of every character, which is not <see cref="TextDirection.Auto"/>.</param>
    /// <param name="style">The run whose text attributes and decorations the glyphs take, or <see langword="null"/> for none.</param>
    /// <returns>The glyphs of the text in logical order, with their advances and offsets in font units.</returns>
    public static GlyphPositioningCollection Shape(Font font, ReadOnlySpan<char> text, ShapingContext context, TextDirection direction, TextRun? style = null)
    {
        TextRun textRun = new()
        {
            Start = 0,
            End = text.GetGraphemeCount(),
            Font = font,
            TextAttributes = style?.TextAttributes ?? default,
            TextDecorations = style?.TextDecorations ?? default,
            ShapingContext = context,
        };
        BidiRun bidiRun = new((BidiCharacterType)direction, (int)direction, 0, CodePoint.GetCodePointCount(text));
        return Shape(text, [textRun], [], [bidiRun], context);
    }

    /// <summary>
    /// Shapes a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="textRuns">The text runs, which cover the text in its order. Each has a font and a shaping context.</param>
    /// <param name="fallbackFonts">The fonts that draw the glyphs that the fonts of the runs lack, in the order of their use.</param>
    /// <param name="bidiRuns">The bidi runs of the text.</param>
    /// <param name="context">The shaping context of the text as a whole.</param>
    /// <returns>The glyphs of the text in logical order, with their advances and offsets in font units.</returns>
    public static GlyphPositioningCollection Shape(
        ReadOnlySpan<char> text,
        IReadOnlyList<TextRun> textRuns,
        IReadOnlyList<Font> fallbackFonts,
        BidiRun[] bidiRuns,
        ShapingContext context)
    {
        GlyphSubstitutionCollection substitutions = new(context);
        GlyphPositioningCollection positionings = new(context);

        bool complete = true;
        Cursor cursor = default;
        for (int i = 0; i < textRuns.Count; i++)
        {
            TextRun textRun = textRuns[i];

            // Only a slice needs the graphemes of the text, and a run on its own is the whole text.
            int length = textRuns.Count == 1 ? text.Length : textRun.Slice(text).Length;
            complete &= ShapeWithFont(text, length, textRuns, ref cursor, null, textRun.Font!, bidiRuns, substitutions, positionings);
        }

        if (!complete)
        {
            ShapeFallbacks(text, textRuns, fallbackFonts, bidiRuns, substitutions, positionings);
        }

        // Each font positions only its own glyphs, all of them in one pass, so the text runs and the fallbacks that share a
        // font take one turn.
        List<FontMetrics> positioned = new(1);
        for (int i = 0; i < textRuns.Count; i++)
        {
            Position(textRuns[i].Font!.FontMetrics);
        }

        // The glyphs come from more than one font only when text runs of two fonts or a fallback font drew them.
        bool hasManyFonts = positioned.Count > 1 || (!complete && fallbackFonts.Count > 0);
        foreach (Font font in fallbackFonts)
        {
            Position(font.FontMetrics);
        }

        positionings.HideDefaultIgnorables();

        // A cluster whose base and marks come from two fonts takes the places of its marks once both fonts have
        // positioned their own glyphs.
        if (hasManyFonts)
        {
            FallbackMarkPositioner.PlaceMarksAcrossFonts(positionings);
        }

        ArabicShaper.ApplyStretch(positionings);
        for (int i = 0; i < textRuns.Count; i++)
        {
            textRuns[i].ShapingContext!.ReleasePlans();
        }

        return positionings;

        void Position(FontMetrics fontMetrics)
        {
            if (!positioned.Contains(fontMetrics))
            {
                positioned.Add(fontMetrics);
                fontMetrics.UpdatePositions(positionings);
            }
        }
    }

    /// <summary>
    /// Maps the characters of a part of the text to the glyphs of a font, applies GSUB to them, and adds the glyphs to the
    /// positioning collection, or updates its fallback glyphs when the font is a fallback font. GPOS comes after, with
    /// <see cref="FontMetrics.UpdatePositions"/>, once every run has its glyphs.
    /// </summary>
    /// <param name="text">The whole text. What is around the part gives the letters at its ends their joining form.</param>
    /// <param name="length">The number of UTF-16 code units to shape, from the cursor on.</param>
    /// <param name="textRuns">The text runs of the text.</param>
    /// <param name="cursor">The place where the part starts, which moves to the end of it.</param>
    /// <param name="fallbackUnit">
    /// What the font replaces of the glyphs that an earlier font lacks, or <see langword="null"/> for the font of the run.
    /// </param>
    /// <param name="font">The font.</param>
    /// <param name="bidiRuns">The bidi runs of the text.</param>
    /// <param name="substitutions">The collection of glyphs to shape, which this method clears first.</param>
    /// <param name="positionings">The collection that receives the shaped glyphs.</param>
    /// <returns><see langword="true"/> if no glyph of the text needs a fallback font any more.</returns>
    public static bool ShapeWithFont(
        ReadOnlySpan<char> text,
        int length,
        IReadOnlyList<TextRun> textRuns,
        ref Cursor cursor,
        FallbackUnit? fallbackUnit,
        Font font,
        BidiRun[] bidiRuns,
        GlyphSubstitutionCollection substitutions,
        GlyphPositioningCollection positionings)
    {
        // For each run we start with a fresh substitution collection to avoid
        // overwriting the glyph ids.
        substitutions.Clear();
        substitutions.Reserve(length);
        substitutions.SetContext(text[..cursor.Char], text[(cursor.Char + length)..]);
        HashSet<int>? unresolvedGraphemes = fallbackUnit == FallbackUnit.GraphemeCluster ? positionings.GetUnresolvedGraphemes() : null;
        substitutions.UnresolvedOffsets = fallbackUnit switch
        {
            FallbackUnit.GraphemeCluster => [],
            FallbackUnit.Character => positionings.GetUnresolvedOffsets(),
            _ => null,
        };
        substitutions.GraphemeOffsets = fallbackUnit == FallbackUnit.GraphemeCluster ? [] : null;

        // Enumerate through each grapheme in the text.
        var graphemeEnumerator = new SpanGraphemeEnumerator(text.Slice(cursor.Char, length));
        while (graphemeEnumerator.MoveNext())
        {
            substitutions.GraphemeOffsets?.Add(cursor.CodePoint);

            if (cursor.Grapheme == textRuns[cursor.TextRun].End)
            {
                cursor.TextRun++;
            }

            // Now enumerate through each codepoint in the grapheme.
            var codePointEnumerator = new SpanCodePointEnumerator(graphemeEnumerator.Current);
            while (codePointEnumerator.MoveNext())
            {
                if (unresolvedGraphemes?.Contains(cursor.Grapheme) == true)
                {
                    substitutions.UnresolvedOffsets!.Add(cursor.CodePoint);
                }

                CodePoint current = codePointEnumerator.Current;
                if (cursor.CodePoint == bidiRuns[cursor.BidiRun].End)
                {
                    cursor.BidiRun++;
                }

                // A variation selector gets a glyph of its own too. Its sequence is looked up after the shaper has
                // preprocessed the text, as HarfBuzz does.
                font.FontMetrics.TryGetGlyphId(current, out ushort glyphId);
                substitutions.AddGlyph(glyphId, current, (TextDirection)bidiRuns[cursor.BidiRun].Direction, textRuns[cursor.TextRun], cursor.CodePoint, cursor.Char, cursor.Grapheme);

                cursor.Char += current.Utf16SequenceLength;
                cursor.CodePoint++;
            }

            cursor.Grapheme++;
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
                Cursor cursor = default;
                if (ShapeWithFont(text, text.Length, textRuns, ref cursor, unit, font, bidiRuns, substitutions, positionings))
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
        LayoutMode layoutMode = collection.Context.LayoutMode;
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

    /// <summary>
    /// A place in the text, at the start of a grapheme. The default is the start of the text.
    /// </summary>
    internal struct Cursor
    {
        /// <summary>The index of the next UTF-16 code unit.</summary>
        public int Char;

        /// <summary>The index of the next code point.</summary>
        public int CodePoint;

        /// <summary>The index of the next grapheme.</summary>
        public int Grapheme;

        /// <summary>The index of the text run of the code point before, or of the first run.</summary>
        public int TextRun;

        /// <summary>The index of the bidi run of the code point before, or of the first run.</summary>
        public int BidiRun;
    }
}
