// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// The result of laying out a text once, as <see cref="TextMeasurer.Layout(string, TextOptions)"/> gives it. Its
/// properties give the measurements that the static methods of <see cref="TextMeasurer"/> give, and a
/// <see cref="TextRenderer"/> draws it, all without laying the text out again.
/// <para>
/// The result is immutable. It holds its own copy of the text and of the options, so it does not change when the caller
/// changes the <see cref="TextOptions"/> or the <see cref="TextRun"/> objects afterward. It is safe to share across threads.
/// Each measurement is worked out on first use, so a caller pays only for the properties that it reads.
/// </para>
/// <para>
/// Every position is in pixels at <see cref="TextOptions.Dpi"/>, in the space of <see cref="GlyphBounds.Bounds"/>.
/// </para>
/// </summary>
/// <remarks>
/// The result keeps the fonts that its text uses, as keeping the <see cref="TextOptions"/> would.
/// </remarks>
public sealed class LaidOutText
{
    // The API surface only. The next commit adds the layout.
    private LaidOutText()
    {
    }

    /// <summary>
    /// Gets the length in UTF-16 code units of the text that was laid out.
    /// </summary>
    public int TextLength => throw new NotImplementedException();

    /// <summary>
    /// Gets the advance (line-height and horizontal/vertical advance) of the text in pixel units, as
    /// <see cref="TextMeasurer.MeasureAdvance(string, TextOptions)"/> gives it.
    /// </summary>
    public FontRectangle Advance => throw new NotImplementedException();

    /// <summary>
    /// Gets the minimum size required, in pixel units, to render the text, as
    /// <see cref="TextMeasurer.MeasureSize(string, TextOptions)"/> gives it.
    /// </summary>
    public FontRectangle Size => throw new NotImplementedException();

    /// <summary>
    /// Gets the text bounds in sub-pixel units, as <see cref="TextMeasurer.MeasureBounds(string, TextOptions)"/> gives them.
    /// </summary>
    public FontRectangle Bounds => throw new NotImplementedException();

    /// <summary>
    /// Gets the place in the text and the position in the layout of each line of the text, in the order of the text, as
    /// <see cref="TextMeasurer.GetLineMetrics(string, TextOptions)"/> gives them. Text that no line lays out, such as a lone
    /// variation selector, gives one line of its whole range, at <see cref="TextOptions.Origin"/> and with no size. An empty
    /// text gives no line.
    /// </summary>
    public ReadOnlySpan<LineMetrics> Lines => throw new NotImplementedException();

    /// <summary>
    /// Gets the advance (line-height and horizontal/vertical advance) of each glyph of the text in pixel units, as
    /// <see cref="TextMeasurer.TryMeasureCharacterAdvances(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterAdvances => throw new NotImplementedException();

    /// <summary>
    /// Gets the minimum size required, in pixel units, to render each glyph of the text, as
    /// <see cref="TextMeasurer.TryMeasureCharacterSizes(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterSizes => throw new NotImplementedException();

    /// <summary>
    /// Gets the bounds of each glyph of the text in sub-pixel units, as
    /// <see cref="TextMeasurer.TryMeasureCharacterBounds(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterBounds => throw new NotImplementedException();
}
