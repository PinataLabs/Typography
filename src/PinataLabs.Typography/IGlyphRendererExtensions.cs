// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// A surface that can have a glyph rendered to it as a series of actions.
/// </summary>
public static class IGlyphRendererExtensions
{
    /// <summary>
    /// Renders the text.
    /// </summary>
    /// <param name="renderer">The target renderer surface.</param>
    /// <param name="text">The text.</param>
    /// <param name="options">The options.</param>
    /// <returns>Returns the original <paramref name="renderer"/></returns>
    public static IGlyphRenderer Render(this IGlyphRenderer renderer, ReadOnlySpan<char> text, TextOptions options)
    {
        new TextRenderer(renderer).RenderText(text, options);
        return renderer;
    }

    /// <summary>
    /// Renders the laid-out text, without laying it out again.
    /// </summary>
    /// <param name="renderer">The target renderer surface.</param>
    /// <param name="text">The laid-out text.</param>
    /// <returns>Returns the original <paramref name="renderer"/></returns>
    public static IGlyphRenderer Render(this IGlyphRenderer renderer, LaidOutText text)
    {
        new TextRenderer(renderer).RenderText(text);
        return renderer;
    }
}
