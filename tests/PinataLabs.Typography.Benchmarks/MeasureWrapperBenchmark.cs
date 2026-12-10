// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using BenchmarkDotNet.Attributes;

namespace PinataLabs.Typography.Benchmarks;

/// <summary>
/// The cost of each static <see cref="TextMeasurer"/> measure, which ADR 0003 turns into a wrapper over one layout.
/// Each call lays the text out once and reads one measurement, so the numbers before and after the change compare the
/// wrapper with the code that it replaces.
/// </summary>
[MediumRunJob]
[MemoryDiagnoser]
public class MeasureWrapperBenchmark
{
    private TextOptions textOptions = null!;

    [Params(
        "Hello world",
        "The quick brown fox jumps over the lazy dog",
        "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.\nUt enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat.\n\nDuis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur.")]
    public string Text { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup()
        => this.textOptions = new TextOptions(SystemFonts.Get("Arial").CreateFont(16, FontStyle.Regular))
        {
            WrappingLength = 300
        };

    [Benchmark]
    public FontRectangle MeasureAdvance() => TextMeasurer.MeasureAdvance(this.Text, this.textOptions);

    [Benchmark]
    public FontRectangle MeasureSize() => TextMeasurer.MeasureSize(this.Text, this.textOptions);

    [Benchmark]
    public FontRectangle MeasureBounds() => TextMeasurer.MeasureBounds(this.Text, this.textOptions);

    [Benchmark]
    public int CountLines() => TextMeasurer.CountLines(this.Text, this.textOptions);

    [Benchmark]
    public FontRectangle MeasureSizeSpan() => TextMeasurer.MeasureSize(this.Text.AsSpan(), this.textOptions);

    [Benchmark]
    public int CountLinesSpan() => TextMeasurer.CountLines(this.Text.AsSpan(), this.textOptions);
}
