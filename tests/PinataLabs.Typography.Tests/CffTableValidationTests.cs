// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

public class CffTableValidationTests
{
    [Test]
    public async Task ACidFontIgnoresTheBadPrivateOffsetOfItsTopDict()
    {
        byte[] data = FontWithBadTopPrivate.Create();

        Font font = new FontCollection().Add(new MemoryStream(data)).CreateFont(8);
        ColorGlyphRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, "A", new TextOptions(font));

        await Assert.That(renderer.GlyphKeys).HasSingleItem();
    }
}
