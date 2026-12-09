// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

/// <summary>
/// The glyphs that the searches of a subtable for the base of a mark have looked at: those before <see cref="Until"/>,
/// of which <see cref="Base"/> is the last that a mark attaches to, or -1 when none is.
/// </summary>
internal sealed class MarkBaseSearch
{
    public SkippableIgnorables Ignorables { get; set; }

    public int Until { get; set; }

    public int Base { get; set; }
}
