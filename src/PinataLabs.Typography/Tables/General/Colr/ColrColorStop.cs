// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// A stop of a normalised color line.
/// </summary>
/// <param name="Offset">The place of the stop, from 0 for the first stop to 1 for the last.</param>
/// <param name="Color">The color of the stop.</param>
internal readonly record struct ColrColorStop(float Offset, ColrColor Color);
