// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// The features of a glyph, and whether those of a lookup are on.
/// </summary>
public class GlyphFeaturesTests
{
    [Test]
    public async Task EachLookupGetsTheAnswerForItsOwnFeatures()
    {
        Tag liga = Tag.Parse("liga");
        Tag kern = Tag.Parse("kern");
        GlyphFeatures features = GlyphFeatures.None.With([new TagEntry(liga, true), new TagEntry(kern, false)]);
        Tag[] tags = [liga, kern];
        Tag[] otherTags = [kern, liga];

        for (int i = 0; i < 2; i++)
        {
            await Assert.That(features.IsAnyEnabled(tags, 0, 1)).IsTrue();
            await Assert.That(features.IsAnyEnabled(tags, 1, 1)).IsFalse();
            await Assert.That(features.IsAnyEnabled(otherTags, 1, 1)).IsTrue();
            await Assert.That(features.IsAnyEnabled(otherTags, 0, 1)).IsFalse();
            await Assert.That(features.With(liga, false).IsAnyEnabled(otherTags, 0, 2)).IsFalse();
            await Assert.That(GlyphFeatures.None.IsAnyEnabled(tags, 0, 2)).IsFalse();
        }
    }
}
