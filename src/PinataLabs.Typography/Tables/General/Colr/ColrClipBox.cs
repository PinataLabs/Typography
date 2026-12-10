// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// A clip box in font units, with y up.
/// </summary>
/// <param name="XMin">The left edge.</param>
/// <param name="YMin">The bottom edge.</param>
/// <param name="XMax">The right edge.</param>
/// <param name="YMax">The top edge.</param>
internal readonly record struct ColrClipBox(float XMin, float YMin, float XMax, float YMax);
