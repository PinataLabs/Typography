// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography;

/// <summary>
/// Encapsulated logic for laying out and then rendering text to a <see cref="IGlyphRenderer"/> surface.
/// </summary>
public class TextRenderer
{
    private readonly IGlyphRenderer renderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextRenderer"/> class.
    /// </summary>
    /// <param name="renderer">The renderer.</param>
    public TextRenderer(IGlyphRenderer renderer) => this.renderer = renderer;

    /// <summary>
    /// Renders the text to the <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The target renderer.</param>
    /// <param name="text">The text to render.</param>
    /// <param name="options">The text options.</param>
    public static void RenderTextTo(IGlyphRenderer renderer, ReadOnlySpan<char> text, TextOptions options)
        => new TextRenderer(renderer).RenderText(text, options);

    /// <summary>
    /// Renders the text to the <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The target renderer.</param>
    /// <param name="text">The text to render.</param>
    /// <param name="options">The text option.</param>
    public static void RenderTextTo(IGlyphRenderer renderer, string text, TextOptions options)
        => new TextRenderer(renderer).RenderText(text, options);

    /// <summary>
    /// Renders the text to the default renderer.
    /// </summary>
    /// <param name="text">The text to render.</param>
    /// <param name="options">The text options.</param>
    public void RenderText(string text, TextOptions options)
        => this.RenderText(text.AsSpan(), options);

    /// <summary>
    /// Renders the text to the default renderer.
    /// </summary>
    /// <param name="text">The text to render.</param>
    /// <param name="options">The style.</param>
    public void RenderText(ReadOnlySpan<char> text, TextOptions options)
        => this.RenderText(LaidOutText.LayOutTransient(text, options));

    /// <summary>
    /// Renders the laid-out text to the <paramref name="renderer"/>, without laying it out again. The text is drawn with
    /// the options that it was laid out with: its origin, DPI, hinting mode and color font support.
    /// </summary>
    /// <param name="renderer">The target renderer.</param>
    /// <param name="text">The laid-out text to render.</param>
    public static void RenderTextTo(IGlyphRenderer renderer, LaidOutText text)
        => new TextRenderer(renderer).RenderText(text);

    /// <summary>
    /// Renders the laid-out text to the default renderer, without laying it out again. The text is drawn with the
    /// options that it was laid out with: its origin, DPI, hinting mode and color font support. To draw it elsewhere,
    /// set <see cref="TextOptions.Origin"/> before the layout, or transform in the renderer.
    /// </summary>
    /// <param name="text">The laid-out text to render.</param>
    public void RenderText(LaidOutText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        IReadOnlyList<GlyphLayout> glyphsToRender = text.GetGlyphsAtOrigin();
        TextOptions options = text.Options;
        FontRectangle rect = TextMeasurer.GetBounds(glyphsToRender, options.Dpi);

        this.renderer.BeginText(in rect);

        foreach (GlyphLayout g in glyphsToRender)
        {
            g.Glyph.RenderTo(this.renderer, g.PenLocation, g.Offset, g.LayoutMode, options);
        }

        this.renderer.EndText();
    }
}
