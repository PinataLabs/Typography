// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography;

/// <summary>
/// How a group composites onto what lies below it. The values are the COLR <c>CompositeMode</c> values.
/// </summary>
public enum ColorCompositeMode
{
    /// <summary>
    /// Porter-Duff clear: neither the source nor the backdrop shows.
    /// </summary>
    Clear = 0,

    /// <summary>
    /// Porter-Duff source: only the source shows.
    /// </summary>
    Source = 1,

    /// <summary>
    /// Porter-Duff destination: only the backdrop shows.
    /// </summary>
    Destination = 2,

    /// <summary>
    /// Porter-Duff source over: the source covers the backdrop.
    /// </summary>
    SourceOver = 3,

    /// <summary>
    /// Porter-Duff destination over: the backdrop covers the source.
    /// </summary>
    DestinationOver = 4,

    /// <summary>
    /// Porter-Duff source in: the source shows where the backdrop is.
    /// </summary>
    SourceIn = 5,

    /// <summary>
    /// Porter-Duff destination in: the backdrop shows where the source is.
    /// </summary>
    DestinationIn = 6,

    /// <summary>
    /// Porter-Duff source out: the source shows where the backdrop is not.
    /// </summary>
    SourceOut = 7,

    /// <summary>
    /// Porter-Duff destination out: the backdrop shows where the source is not.
    /// </summary>
    DestinationOut = 8,

    /// <summary>
    /// Porter-Duff source atop: the source shows where the backdrop is, over the backdrop.
    /// </summary>
    SourceAtop = 9,

    /// <summary>
    /// Porter-Duff destination atop: the backdrop shows where the source is, over the source.
    /// </summary>
    DestinationAtop = 10,

    /// <summary>
    /// Porter-Duff xor: each shows where the other is not.
    /// </summary>
    Xor = 11,

    /// <summary>
    /// The sum of the source and the backdrop.
    /// </summary>
    Plus = 12,

    /// <summary>
    /// The separable blend mode screen.
    /// </summary>
    Screen = 13,

    /// <summary>
    /// The separable blend mode overlay.
    /// </summary>
    Overlay = 14,

    /// <summary>
    /// The separable blend mode darken.
    /// </summary>
    Darken = 15,

    /// <summary>
    /// The separable blend mode lighten.
    /// </summary>
    Lighten = 16,

    /// <summary>
    /// The separable blend mode color dodge.
    /// </summary>
    ColorDodge = 17,

    /// <summary>
    /// The separable blend mode color burn.
    /// </summary>
    ColorBurn = 18,

    /// <summary>
    /// The separable blend mode hard light.
    /// </summary>
    HardLight = 19,

    /// <summary>
    /// The separable blend mode soft light.
    /// </summary>
    SoftLight = 20,

    /// <summary>
    /// The separable blend mode difference.
    /// </summary>
    Difference = 21,

    /// <summary>
    /// The separable blend mode exclusion.
    /// </summary>
    Exclusion = 22,

    /// <summary>
    /// The separable blend mode multiply.
    /// </summary>
    Multiply = 23,

    /// <summary>
    /// The non-separable blend mode hue.
    /// </summary>
    Hue = 24,

    /// <summary>
    /// The non-separable blend mode saturation.
    /// </summary>
    Saturation = 25,

    /// <summary>
    /// The non-separable blend mode color.
    /// </summary>
    Color = 26,

    /// <summary>
    /// The non-separable blend mode luminosity.
    /// </summary>
    Luminosity = 27,
}
