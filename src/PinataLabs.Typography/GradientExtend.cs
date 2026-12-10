// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography;

/// <summary>
/// How a gradient continues outside its color line. The values are the COLR <c>Extend</c> values.
/// </summary>
public enum GradientExtend
{
    /// <summary>
    /// The first color continues before the first stop, and the last color after the last stop.
    /// </summary>
    Pad = 0,

    /// <summary>
    /// The gradient repeats from the first stop after it reaches the last stop.
    /// </summary>
    Repeat = 1,

    /// <summary>
    /// The gradient repeats in reverse after it reaches the last stop, and again forwards after that.
    /// </summary>
    Reflect = 2,
}
