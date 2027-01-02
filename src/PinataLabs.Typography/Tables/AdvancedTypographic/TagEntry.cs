// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Diagnostics;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

[DebuggerDisplay("Tag: {Tag}, Enabled: {Enabled}")]
internal struct TagEntry : IEquatable<TagEntry>
{
    public TagEntry(Tag tag, bool enabled)
    {
        this.Tag = tag;
        this.Enabled = enabled;
    }

    public bool Enabled { get; set; }

    public Tag Tag { get; }

    public readonly bool Equals(TagEntry other) => this.Tag == other.Tag && this.Enabled == other.Enabled;

    public override readonly bool Equals(object? obj) => obj is TagEntry other && this.Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(this.Tag, this.Enabled);
}
