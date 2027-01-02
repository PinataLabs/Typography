// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using BenchmarkDotNet.Attributes;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Benchmarks;

/// <summary>
/// The cost of shaping a run without layout. The cost of each character should not grow from a line to a paragraph, and a
/// word shows the fixed cost of a call.
/// </summary>
[MediumRunJob]
[MemoryDiagnoser]
public class ShapeTextBenchmark
{
    private const string LatinLine = "The office sent an invoice for 1,234.50 and it wraps across the page because";
    private const string ArabicLine = "أرسل المكتب فاتورة بمبلغ كبير لأن الصفحة تحتوي على نص طويل جدا في السطر";

    private Font font = null!;
    private string text = string.Empty;

    public enum TextLength
    {
        Word,
        Line,
        Paragraph,
    }

    [Params(ScriptClass.Latin, ScriptClass.Arabic)]
    public ScriptClass Script { get; set; }

    [Params(TextLength.Word, TextLength.Line, TextLength.Paragraph)]
    public TextLength Length { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        this.font = SystemFonts.Get("Arial").CreateFont(16, FontStyle.Regular);
        string line = this.Script == ScriptClass.Arabic ? ArabicLine : LatinLine;
        this.text = this.Length switch
        {
            TextLength.Word => line.Split(' ')[1],
            TextLength.Line => line,
            _ => string.Join(" ", Enumerable.Repeat(line, 10)),
        };
    }

    [Benchmark]
    public ShapedGlyph[] Shape() => TextShaper.Shape(this.font, this.text.AsSpan());
}
