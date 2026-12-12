// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Text;
using BenchmarkDotNet.Attributes;

namespace PinataLabs.Typography.Benchmarks;

/// <summary>
/// The cost of laying out one long line with no wrapping, which should grow linearly with the length of the line.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class LongLineLayoutBenchmark
{
    private const string Words = "The quick brown fox jumps over the lazy dog. ";

    private TextOptions textOptions = null!;
    private string text = string.Empty;

    [Params(4096, 16384, 65536)]
    public int Length { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        this.textOptions = new TextOptions(SystemFonts.Get("Arial").CreateFont(16, FontStyle.Regular));

        StringBuilder builder = new(this.Length + Words.Length);
        while (builder.Length < this.Length)
        {
            builder.Append(Words);
        }

        this.text = builder.ToString(0, this.Length);
    }

    [Benchmark]
    public FontRectangle MeasureSize() => TextMeasurer.MeasureSize(this.text, this.textOptions);
}
