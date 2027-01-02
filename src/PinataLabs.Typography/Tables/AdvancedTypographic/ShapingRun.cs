// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// A run of glyphs that <see cref="ShapingRunEnumerator"/> found.
/// </summary>
/// <param name="Start">The zero-based index of the first glyph of the run.</param>
/// <param name="End">The zero-based index after the last glyph of the run.</param>
/// <param name="Script">The script of the run.</param>
/// <param name="Context">The shaping context of the run.</param>
internal readonly record struct ShapingRun(int Start, int End, ScriptClass Script, ShapingContext Context);
