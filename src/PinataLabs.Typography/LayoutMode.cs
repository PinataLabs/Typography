// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// Defines modes to determine the layout direction of text.
/// </summary>
[Flags]
public enum LayoutMode
{
    /// <summary>
    /// Text is laid out horizontally from top to bottom.
    /// </summary>
    HorizontalTopBottom = 0,

    /// <summary>
    /// Text is laid out horizontally from bottom to top.
    /// </summary>
    HorizontalBottomTop = 1 << 0,

    /// <summary>
    /// Text is laid out vertically from left to right. Every glyph is upright, and each column reads from top to bottom
    /// in the order of the characters, whatever their direction in horizontal text.
    /// </summary>
    VerticalLeftRight = 1 << 1,

    /// <summary>
    /// Text is laid out vertically from right to left. Every glyph is upright, and each column reads from top to bottom
    /// in the order of the characters, whatever their direction in horizontal text.
    /// </summary>
    VerticalRightLeft = 1 << 2,

    /// <summary>
    /// Text is laid out vertically from left to right. Horizontal glyphs are rotated 90 degrees clockwise.
    /// </summary>
    VerticalMixedLeftRight = 1 << 3,

    /// <summary>
    /// Text is laid out vertically from right to left. Horizontal glyphs are rotated 90 degrees clockwise.
    /// </summary>
    VerticalMixedRightLeft = 1 << 4,
}
