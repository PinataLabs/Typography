// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// The format of a paint of the COLR version 1 table, which is the first byte of the paint. A format that starts with
/// <c>Var</c> has the deltas of a variation index base after the fields of the format that has no such prefix.
/// </summary>
internal enum ColrPaintFormat : byte
{
    ColrLayers = 1,
    Solid = 2,
    VarSolid = 3,
    LinearGradient = 4,
    VarLinearGradient = 5,
    RadialGradient = 6,
    VarRadialGradient = 7,
    SweepGradient = 8,
    VarSweepGradient = 9,
    Glyph = 10,
    ColrGlyph = 11,
    Transform = 12,
    VarTransform = 13,
    Translate = 14,
    VarTranslate = 15,
    Scale = 16,
    VarScale = 17,
    ScaleAroundCenter = 18,
    VarScaleAroundCenter = 19,
    ScaleUniform = 20,
    VarScaleUniform = 21,
    ScaleUniformAroundCenter = 22,
    VarScaleUniformAroundCenter = 23,
    Rotate = 24,
    VarRotate = 25,
    RotateAroundCenter = 26,
    VarRotateAroundCenter = 27,
    Skew = 28,
    VarSkew = 29,
    SkewAroundCenter = 30,
    VarSkewAroundCenter = 31,
    Composite = 32,
}
