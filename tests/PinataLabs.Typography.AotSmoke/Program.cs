// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using PinataLabs.Typography;
using PinataLabs.Typography.AotSmoke;
using PinataLabs.Typography.Unicode;

int failures = 0;

foreach ((string resource, FontProgramFormat format) in new[]
{
    ("OpenSans-Regular.ttf", FontProgramFormat.TrueType),
    ("SourceSansPro-Regular.otf", FontProgramFormat.Cff),
    ("bchr8a.pfb", FontProgramFormat.Type1),
})
{
    FontProgram font = FontProgram.Load(ReadResource(resource));
    (ushort glyphId, int commands) = FirstOutline(font);
    bool ok = font.Format == format && commands > 0;
    Console.WriteLine($"{resource}: {font.Format}, {font.GlyphCount} glyphs, glyph {glyphId} has {commands} outline commands: {(ok ? "ok" : "FAIL")}");
    failures += ok ? 0 : 1;
}

// A subset keeps the outline of a kept glyph at its glyph ID, and drops the others.
foreach (string resource in new[] { "OpenSans-Regular.ttf", "SourceSansPro-Regular.otf" })
{
    FontProgram font = FontProgram.Load(ReadResource(resource));
    (ushort glyphId, int commands) = FirstOutline(font);
    FontProgram subset = FontProgram.Load(FontSubsetter.Subset(ReadResource(resource), new[] { glyphId }));
    CountingSink kept = default;
    CountingSink dropped = default;
    bool ok = subset.GlyphCount == font.GlyphCount
        && subset.TryWriteOutline(glyphId, ref kept) && kept.Commands == commands
        && subset.TryWriteOutline((ushort)(glyphId + 1), ref dropped) && dropped.Commands == 0;
    Console.WriteLine($"FontSubsetter {resource}: glyph {glyphId} keeps {kept.Commands} of {commands} outline commands, the next glyph keeps {dropped.Commands}: {(ok ? "ok" : "FAIL")}");
    failures += ok ? 0 : 1;
}

using (MemoryStream stream = new(ReadResource("OpenSans-Regular.ttf")))
{
    FontCollection collection = new();
    Font font = collection.Add(stream).CreateFont(12);
    FontRectangle size = TextMeasurer.MeasureSize("Hello, AOT", new TextOptions(font));
    bool ok = size.Width > 0 && size.Height > 0;
    Console.WriteLine($"TextMeasurer.MeasureSize: {size.Width} x {size.Height}: {(ok ? "ok" : "FAIL")}");
    failures += ok ? 0 : 1;

    // An e and its acute accent are one glyph or two that share the cluster of the e, at the index 11.
    ShapedGlyph[] glyphs = TextShaper.Shape(font, "Hello, AOT e" + (char)0x0301);
    ok = glyphs.Length >= 12 && glyphs[^1].Cluster == 11 && glyphs[0].XAdvance > 0;
    Console.WriteLine($"TextShaper.Shape: {glyphs.Length} glyphs, the last at the cluster {glyphs[^1].Cluster}: {(ok ? "ok" : "FAIL")}");
    failures += ok ? 0 : 1;
}

// The word and sentence tries are read the first time a segment is asked for.
{
    const string text = "Hello, world 42. Bye!";
    int words = 0;
    foreach (WordSegment segment in new WordBreakEnumerator(text.AsSpan()))
    {
        words += segment.Kind != WordBreakKind.None ? 1 : 0;
    }

    int sentences = 0;
    foreach (SentenceSegment sentence in new SentenceBreakEnumerator(text.AsSpan()))
    {
        sentences += sentence.Length > 0 ? 1 : 0;
    }

    bool ok = words == 4 && sentences == 2;
    Console.WriteLine($"WordBreakEnumerator and SentenceBreakEnumerator: {words} words, {sentences} sentences: {(ok ? "ok" : "FAIL")}");
    failures += ok ? 0 : 1;
}

return failures;

static byte[] ReadResource(string name)
{
    using Stream stream = typeof(CountingSink).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"Missing embedded resource {name}.");
    using MemoryStream copy = new();
    stream.CopyTo(copy);
    return copy.ToArray();
}

// Glyph 0 is .notdef, which can be empty, and a Type 1 font's glyph 0 can be a space.
static (ushort GlyphId, int Commands) FirstOutline(FontProgram font)
{
    for (int i = 0; i < font.GlyphCount; i++)
    {
        CountingSink sink = default;
        if (font.TryWriteOutline((ushort)i, ref sink) && sink.Commands > 0)
        {
            return ((ushort)i, sink.Commands);
        }
    }

    return (0, 0);
}
