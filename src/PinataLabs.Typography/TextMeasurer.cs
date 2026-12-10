// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace PinataLabs.Typography;

/// <summary>
/// Encapsulated logic for laying out and then measuring text properties.
/// </summary>
public static class TextMeasurer
{
    private const float FloatErrorTolerance = 1E-6F;

    private const float MaxFloatError = 1F / 64;

    /// <summary>
    /// Lays out the text once. The <see cref="LaidOutText"/> gives every measurement of the text, and a
    /// <see cref="TextRenderer"/> draws it, without laying the text out again.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options. The result keeps a copy, so changing them afterward does not change it.</param>
    /// <returns>The laid-out text.</returns>
    public static LaidOutText Layout(ReadOnlySpan<char> text, TextOptions options)
        => throw new NotImplementedException();

    /// <summary>
    /// Lays out the text once. The <see cref="LaidOutText"/> gives every measurement of the text, and a
    /// <see cref="TextRenderer"/> draws it, without laying the text out again.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options. The result keeps a copy, so changing them afterward does not change it.</param>
    /// <returns>The laid-out text.</returns>
    public static LaidOutText Layout(string text, TextOptions options)
        => throw new NotImplementedException();

    /// <summary>
    /// Measures the advance (line-height and horizontal/vertical advance) of the text in pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The advance of the text if it was to be rendered, rounded up to whole pixels.</returns>
    public static FontRectangle MeasureAdvance(string text, TextOptions options)
        => MeasureAdvance(text.AsSpan(), options);

    /// <summary>
    /// Measures the advance (line-height and horizontal/vertical advance) of the text in pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The advance of the text if it was to be rendered, rounded up to whole pixels.</returns>
    public static FontRectangle MeasureAdvance(ReadOnlySpan<char> text, TextOptions options)
        => GetAdvance(LayoutAtZeroOrigin(text, options), options.Dpi);

    /// <summary>
    /// Measures the minimum size required, in pixel units, to render the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The size of the text if it was to be rendered, rounded up to whole pixels.</returns>
    public static FontRectangle MeasureSize(string text, TextOptions options)
        => MeasureSize(text.AsSpan(), options);

    /// <summary>
    /// Measures the minimum size required, in pixel units, to render the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The size of the text if it was to be rendered, rounded up to whole pixels.</returns>
    public static FontRectangle MeasureSize(ReadOnlySpan<char> text, TextOptions options)
        => GetSize(LayoutAtZeroOrigin(text, options), options.Dpi);

    /// <summary>
    /// Measures the text bounds in sub-pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The bounds of the text if it was to be rendered.</returns>
    public static FontRectangle MeasureBounds(string text, TextOptions options)
        => MeasureBounds(text.AsSpan(), options);

    /// <summary>
    /// Measures the text bounds in sub-pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The bounds of the text if it was to be rendered.</returns>
    public static FontRectangle MeasureBounds(ReadOnlySpan<char> text, TextOptions options)
    {
        IReadOnlyList<GlyphLayout> glyphLayouts = LayoutAtZeroOrigin(text, options);
        return glyphLayouts.Count == 0 ? FontRectangle.Empty : GetBounds(glyphLayouts, options.Dpi).Offset(options.Origin);
    }

    /// <summary>
    /// Measures the advance (line-height and horizontal/vertical advance) of each character of the text in pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="advances">The list of character advances of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty advances.</returns>
    public static bool TryMeasureCharacterAdvances(string text, TextOptions options, out ReadOnlySpan<GlyphBounds> advances)
        => TryMeasureCharacterAdvances(text.AsSpan(), options, out advances);

    /// <summary>
    /// Measures the advance (line-height and horizontal/vertical advance) of each character of the text in pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="advances">The list of character advances of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty advances.</returns>
    public static bool TryMeasureCharacterAdvances(ReadOnlySpan<char> text, TextOptions options, out ReadOnlySpan<GlyphBounds> advances)
        => TryGetCharacterAdvances(LayoutAtZeroOrigin(text, options), options.Dpi, out advances);

    /// <summary>
    /// Measures the minimum size required, in pixel units, to render each character in the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="sizes">The list of character dimensions of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty dimensions.</returns>
    public static bool TryMeasureCharacterSizes(string text, TextOptions options, out ReadOnlySpan<GlyphBounds> sizes)
        => TryMeasureCharacterSizes(text.AsSpan(), options, out sizes);

    /// <summary>
    /// Measures the minimum size required, in pixel units, to render each character in the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="sizes">The list of character dimensions of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty dimensions.</returns>
    public static bool TryMeasureCharacterSizes(ReadOnlySpan<char> text, TextOptions options, out ReadOnlySpan<GlyphBounds> sizes)
        => TryGetCharacterSizes(LayoutAtZeroOrigin(text, options), options.Dpi, out sizes);

    /// <summary>
    /// Measures the character bounds of the text in sub-pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="bounds">The list of character bounds of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty bounds.</returns>
    public static bool TryMeasureCharacterBounds(string text, TextOptions options, out ReadOnlySpan<GlyphBounds> bounds)
        => TryMeasureCharacterBounds(text.AsSpan(), options, out bounds);

    /// <summary>
    /// Measures the character bounds of the text in sub-pixel units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <param name="bounds">The list of character bounds of the text if it was to be rendered.</param>
    /// <returns>Whether any of the characters had non-empty bounds.</returns>
    public static bool TryMeasureCharacterBounds(ReadOnlySpan<char> text, TextOptions options, out ReadOnlySpan<GlyphBounds> bounds)
        => TryGetCharacterBounds(LayoutAtZeroOrigin(text, options), options.Dpi, options.Origin, out bounds);

    /// <summary>
    /// Gets the number of lines contained within the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The line count.</returns>
    public static int CountLines(string text, TextOptions options)
        => CountLines(text.AsSpan(), options);

    /// <summary>
    /// Gets the number of lines contained within the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>The line count.</returns>
    public static int CountLines(ReadOnlySpan<char> text, TextOptions options)
        => TextLayout.GenerateLayout(text, options).Count(x => x.IsStartOfLine);

    /// <summary>
    /// Gets the place in the text and the position in the layout of each line of the laid-out text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>
    /// One entry for each line, in the order of the text. Text that no line lays out, such as a lone variation selector,
    /// gives one line of its whole range, at <see cref="TextOptions.Origin"/> and with no size. An empty text gives no line.
    /// </returns>
    public static LineMetrics[] GetLineMetrics(string text, TextOptions options)
        => GetLineMetrics(text.AsSpan(), options);

    /// <summary>
    /// Gets the place in the text and the position in the layout of each line of the laid-out text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The text shaping options.</param>
    /// <returns>
    /// One entry for each line, in the order of the text. Text that no line lays out, such as a lone variation selector,
    /// gives one line of its whole range, at <see cref="TextOptions.Origin"/> and with no size. An empty text gives no line.
    /// </returns>
    public static LineMetrics[] GetLineMetrics(ReadOnlySpan<char> text, TextOptions options)
        => TextLayout.GenerateLineMetrics(text, options);

    // Layout holds positions in inches, whose float precision falls as the origin grows, so a measure taken at the
    // caller's origin would depend on where the text is drawn. Absolute bounds are moved to the origin afterward.
    private static IReadOnlyList<GlyphLayout> LayoutAtZeroOrigin(ReadOnlySpan<char> text, TextOptions options)
        => TextLayout.GenerateLayout(text, options, Vector2.Zero);

    internal static FontRectangle GetAdvance(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi)
    {
        if (glyphLayouts.Count == 0)
        {
            return FontRectangle.Empty;
        }

        float left = float.MaxValue;
        float top = float.MaxValue;
        float bottom = float.MinValue;
        float right = float.MinValue;

        for (int i = 0; i < glyphLayouts.Count; i++)
        {
            GlyphLayout glyph = glyphLayouts[i];
            Vector2 location = glyph.AdvanceLocation;
            float x = location.X;
            float y = location.Y;

            if (glyph.IsStartOfLine)
            {
                // When the text contains a mix of glyphs of different sizes there can be line position overlap.
                // To accurately measure we offset to ensure that we always start where the last line ended.
                // Glyphs are always laid out from top-left to bottom-right so we can simply use the max.
                if (glyph.LayoutMode == GlyphLayoutMode.Horizontal)
                {
                    y = MathF.Max(y, bottom);
                }
                else
                {
                    x = MathF.Max(x, right);
                }
            }

            float advanceX = x + glyph.AdvanceX;
            float advanceY = y + glyph.AdvanceY;

            if (left > x)
            {
                left = x;
            }

            if (top > y)
            {
                top = y;
            }

            if (right < advanceX)
            {
                right = advanceX;
            }

            if (bottom < advanceY)
            {
                bottom = advanceY;
            }
        }

        Vector2 topLeft = new(left, top);
        Vector2 bottomRight = new(right, bottom);
        Vector2 size = (bottomRight - topLeft) * dpi;
        return new FontRectangle(0, 0, CeilingToPixel(size.X), CeilingToPixel(size.Y));
    }

    internal static FontRectangle GetSize(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi)
    {
        if (glyphLayouts.Count == 0)
        {
            return FontRectangle.Empty;
        }

        Vector2 topLeft = glyphLayouts[0].BoxLocation * dpi;
        FontRectangle bounds = GetBounds(glyphLayouts, dpi);
        return new FontRectangle(0, 0, CeilingToPixel(bounds.Right - topLeft.X), CeilingToPixel(bounds.Bottom - topLeft.Y));
    }

    // Layout works in inches, where a whole pixel such as 100 / 72 is inexact, so a whole-pixel extent comes
    // back a few float steps over or under, about 3e-7 of the extent at most. That error scales with the extent,
    // so the tolerance does too; a real ink overhang, such as 399.0037px, still rounds up.
    // The tolerance stops at 1/64px, the finest step of 26.6 fixed-point rasterizers, so a fraction larger than
    // that rounds up at any size. The float error reaches 1/64px only past about 50,000px, where a whole-pixel
    // extent can then measure one pixel over, which is safe.
    private static float CeilingToPixel(float extent)
    {
        float nearest = MathF.Round(extent);
        float tolerance = MathF.Min(nearest * FloatErrorTolerance, MaxFloatError);
        return MathF.Abs(extent - nearest) <= tolerance ? nearest : MathF.Ceiling(extent);
    }

    internal static FontRectangle GetBounds(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi)
    {
        if (glyphLayouts.Count == 0)
        {
            return FontRectangle.Empty;
        }

        float left = float.MaxValue;
        float top = float.MaxValue;
        float bottom = float.MinValue;
        float right = float.MinValue;
        for (int i = 0; i < glyphLayouts.Count; i++)
        {
            FontRectangle box = glyphLayouts[i].BoundingBox(dpi);
            if (left > box.Left)
            {
                left = box.Left;
            }

            if (top > box.Top)
            {
                top = box.Top;
            }

            if (bottom < box.Bottom)
            {
                bottom = box.Bottom;
            }

            if (right < box.Right)
            {
                right = box.Right;
            }
        }

        return FontRectangle.FromLTRB(left, top, right, bottom);
    }

    internal static bool TryGetCharacterAdvances(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi, out ReadOnlySpan<GlyphBounds> characterBounds)
    {
        bool hasSize = false;
        if (glyphLayouts.Count == 0)
        {
            characterBounds = [];
            return hasSize;
        }

        var characterBoundsList = new GlyphBounds[glyphLayouts.Count];
        for (int i = 0; i < glyphLayouts.Count; i++)
        {
            GlyphLayout glyph = glyphLayouts[i];
            FontRectangle bounds = new(0, 0, glyph.AdvanceX * dpi, glyph.AdvanceY * dpi);
            hasSize |= bounds.Width > 0 || bounds.Height > 0;
            characterBoundsList[i] = new GlyphBounds(glyph.Glyph.GlyphMetrics.CodePoint, in bounds, glyph.GraphemeIndex, glyph.StringIndex);
        }

        characterBounds = characterBoundsList;
        return hasSize;
    }

    internal static bool TryGetCharacterSizes(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi, out ReadOnlySpan<GlyphBounds> characterBounds)
    {
        bool hasSize = false;
        if (glyphLayouts.Count == 0)
        {
            characterBounds = [];
            return hasSize;
        }

        var characterBoundsList = new GlyphBounds[glyphLayouts.Count];

        for (int i = 0; i < glyphLayouts.Count; i++)
        {
            GlyphLayout g = glyphLayouts[i];
            FontRectangle bounds = g.BoundingBox(dpi);
            Vector2 location = g.BoxLocation * dpi;
            bounds = new(0, 0, bounds.Right - location.X, bounds.Bottom - location.Y);

            hasSize |= bounds.Width > 0 || bounds.Height > 0;
            characterBoundsList[i] = new GlyphBounds(g.Glyph.GlyphMetrics.CodePoint, in bounds, g.GraphemeIndex, g.StringIndex);
        }

        characterBounds = characterBoundsList;
        return hasSize;
    }

    internal static bool TryGetCharacterBounds(IReadOnlyList<GlyphLayout> glyphLayouts, float dpi, Vector2 origin, out ReadOnlySpan<GlyphBounds> characterBounds)
    {
        bool hasSize = false;
        if (glyphLayouts.Count == 0)
        {
            characterBounds = [];
            return hasSize;
        }

        var characterBoundsList = new GlyphBounds[glyphLayouts.Count];
        for (int i = 0; i < glyphLayouts.Count; i++)
        {
            GlyphLayout g = glyphLayouts[i];
            FontRectangle bounds = g.BoundingBox(dpi).Offset(origin);
            hasSize |= bounds.Width > 0 || bounds.Height > 0;
            characterBoundsList[i] = new GlyphBounds(g.Glyph.GlyphMetrics.CodePoint, in bounds, g.GraphemeIndex, g.StringIndex);
        }

        characterBounds = characterBoundsList;
        return hasSize;
    }
}
