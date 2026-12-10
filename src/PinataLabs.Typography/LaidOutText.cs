// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// The result of laying out a text once, as <see cref="TextMeasurer.Layout(string, TextOptions)"/> gives it. Its
/// properties give the measurements that the static methods of <see cref="TextMeasurer"/> give, and a
/// <see cref="TextRenderer"/> draws it, all without laying the text out again.
/// <para>
/// The result is immutable. It holds its own copy of the text and of the options, so it does not change when the caller
/// changes the <see cref="TextOptions"/> or the <see cref="TextRun"/> objects afterward. It is safe to share across threads.
/// Each measurement is worked out on first use, so a caller pays only for the properties that it reads.
/// </para>
/// <para>
/// Every position is in pixels at <see cref="TextOptions.Dpi"/>, in the space of <see cref="GlyphBounds.Bounds"/>.
/// </para>
/// </summary>
/// <remarks>
/// The result keeps the fonts that its text uses, as keeping the <see cref="TextOptions"/> would.
/// </remarks>
public sealed class LaidOutText
{
    // Null for a result that a static wrapper reads once and drops, which has no Lines to give.
    private readonly string? text;

    private readonly int textLength;

    private readonly TextOptions options;

    // Null when the text is empty, which has no line.
    private readonly TextLayout.TextBox? textBox;

    // Each cache below is filled on first use. Two threads that race on the first read both compute the same value and
    // one assignment wins, so no lock is needed.
    private Placement? placement;
    private Cell<FontRectangle>? advance;
    private Cell<FontRectangle>? size;
    private Cell<FontRectangle>? bounds;
    private LineMetrics[]? lines;
    private CharacterMeasure? characterAdvances;
    private CharacterMeasure? characterSizes;
    private CharacterMeasure? characterBounds;
    private IReadOnlyList<GlyphLayout>? glyphsAtOrigin;

    internal LaidOutText(string text, TextOptions options)
        : this(text ?? throw new ArgumentNullException(nameof(text)), text, options)
    {
    }

    private LaidOutText(ReadOnlySpan<char> span, string? text, TextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        this.text = text;
        this.textLength = span.Length;
        this.options = new TextOptions(options);
        this.textBox = span.Length == 0 ? null : TextLayout.ProcessText(span, this.options);

        // The text runs have been copied and used. Nothing reads them again, so the copy drops the caller's objects.
        this.options.TextRuns = [];
    }

    /// <summary>
    /// Gets the length in UTF-16 code units of the text that was laid out.
    /// </summary>
    public int TextLength => this.textLength;

    /// <summary>
    /// Gets the advance (line-height and horizontal/vertical advance) of the text in pixel units, as
    /// <see cref="TextMeasurer.MeasureAdvance(string, TextOptions)"/> gives it.
    /// </summary>
    public FontRectangle Advance
        => this.Cache(ref this.advance, static self => new Cell<FontRectangle>(TextMeasurer.GetAdvance(self.GetPlacement().Glyphs, self.options.Dpi))).Value;

    /// <summary>
    /// Gets the minimum size required, in pixel units, to render the text, as
    /// <see cref="TextMeasurer.MeasureSize(string, TextOptions)"/> gives it.
    /// </summary>
    public FontRectangle Size
        => this.Cache(ref this.size, static self => new Cell<FontRectangle>(TextMeasurer.GetSize(self.GetPlacement().Glyphs, self.options.Dpi))).Value;

    /// <summary>
    /// Gets the text bounds in sub-pixel units, as <see cref="TextMeasurer.MeasureBounds(string, TextOptions)"/> gives them.
    /// </summary>
    public FontRectangle Bounds
        => this.Cache(ref this.bounds, static self => new Cell<FontRectangle>(self.GetBounds())).Value;

    /// <summary>
    /// Gets the place in the text and the position in the layout of each line of the text, in the order of the text, as
    /// <see cref="TextMeasurer.GetLineMetrics(string, TextOptions)"/> gives them. Text that no line lays out, such as a lone
    /// variation selector, gives one line of its whole range, at <see cref="TextOptions.Origin"/> and with no size. An empty
    /// text gives no line.
    /// </summary>
    public ReadOnlySpan<LineMetrics> Lines => this.GetLines();

    /// <summary>
    /// Gets the advance (line-height and horizontal/vertical advance) of each glyph of the text in pixel units, as
    /// <see cref="TextMeasurer.TryMeasureCharacterAdvances(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterAdvances => this.GetCharacterAdvances().Items;

    /// <summary>
    /// Gets the minimum size required, in pixel units, to render each glyph of the text, as
    /// <see cref="TextMeasurer.TryMeasureCharacterSizes(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterSizes => this.GetCharacterSizes().Items;

    /// <summary>
    /// Gets the bounds of each glyph of the text in sub-pixel units, as
    /// <see cref="TextMeasurer.TryMeasureCharacterBounds(string, TextOptions, out ReadOnlySpan{GlyphBounds})"/> gives it.
    /// </summary>
    public ReadOnlySpan<GlyphBounds> CharacterBounds => this.GetCharacterBounds().Items;

    /// <summary>
    /// Gets the number of lines of the layout, which is the length of <see cref="Lines"/>.
    /// </summary>
    internal int LineCount
        => this.textBox is null ? 0 : Math.Max(1, this.textBox.TextLines.Count);

    /// <summary>
    /// Gets the options that the text was laid out with, which a renderer reads.
    /// </summary>
    internal TextOptions Options => this.options;

    /// <summary>
    /// Lays the span out for a caller that reads a measure and drops the result, so the text is not copied. The result
    /// does not escape, so it has no <see cref="Lines"/>.
    /// </summary>
    internal static LaidOutText LayOutTransient(ReadOnlySpan<char> text, TextOptions options)
        => new(text, null, options);

    internal bool TryGetCharacterAdvances(out ReadOnlySpan<GlyphBounds> characterAdvances)
    {
        CharacterMeasure measure = this.GetCharacterAdvances();
        characterAdvances = measure.Items;
        return measure.HasSize;
    }

    internal bool TryGetCharacterSizes(out ReadOnlySpan<GlyphBounds> characterSizes)
    {
        CharacterMeasure measure = this.GetCharacterSizes();
        characterSizes = measure.Items;
        return measure.HasSize;
    }

    internal bool TryGetCharacterBounds(out ReadOnlySpan<GlyphBounds> characterBounds)
    {
        CharacterMeasure measure = this.GetCharacterBounds();
        characterBounds = measure.Items;
        return measure.HasSize;
    }

    /// <summary>
    /// Gets the glyphs where they are drawn, at <see cref="TextOptions.Origin"/>.
    /// </summary>
    /// <returns>The glyphs.</returns>
    internal IReadOnlyList<GlyphLayout> GetGlyphsAtOrigin()
    {
        if (this.options.Origin == Vector2.Zero)
        {
            return this.GetPlacement().Glyphs;
        }

        // The position of a glyph is in inches, whose float precision falls as the origin grows, so the glyphs that are
        // drawn at the origin are placed again from the shaped lines, as the measures are at the zero origin.
        return this.Cache(ref this.glyphsAtOrigin, static self => self.textBox is null ? Array.Empty<GlyphLayout>() : TextLayout.LayoutText(self.textBox, self.options, self.options.Origin, null));
    }

    private T Cache<T>(ref T? field, Func<LaidOutText, T> create)
        where T : class
        => Volatile.Read(ref field) ?? Interlocked.CompareExchange(ref field, create(this), null) ?? field!;

    private FontRectangle GetBounds()
    {
        IReadOnlyList<GlyphLayout> glyphLayouts = this.GetPlacement().Glyphs;
        return glyphLayouts.Count == 0 ? FontRectangle.Empty : TextMeasurer.GetBounds(glyphLayouts, this.options.Dpi).Offset(this.options.Origin);
    }

    // Layout holds positions in inches, whose float precision falls as the origin grows, so a measure taken at the
    // caller's origin would depend on where the text is drawn. The measures lay the shaped lines out at the zero origin, and
    // absolute bounds are moved to the origin afterward.
    private Placement GetPlacement()
        => this.Cache(ref this.placement, static self =>
        {
            if (self.textBox is null || self.textBox.TextLines.Count == 0)
            {
                return new Placement([], []);
            }

            TextLayout.LineBox[] boxes = new TextLayout.LineBox[self.textBox.TextLines.Count];
            IReadOnlyList<GlyphLayout> glyphs = TextLayout.LayoutText(self.textBox, self.options, Vector2.Zero, boxes);
            return new Placement(glyphs, boxes);
        });

    private LineMetrics[] GetLines()
        => this.Cache(ref this.lines, static self => self.CreateLines());

    private LineMetrics[] CreateLines()
    {
        if (this.textBox is null)
        {
            return [];
        }

        string text = this.text ?? throw new InvalidOperationException("A transient layout keeps no text, so it has no lines.");

        // The UTF-16 index of the start of each grapheme, and the length of the text after the last one.
        List<int> graphemeStarts = [];
        var graphemes = new SpanGraphemeEnumerator(text);
        int charIndex = 0;
        while (graphemes.MoveNext())
        {
            graphemeStarts.Add(charIndex);
            charIndex += graphemes.Current.Length;
        }

        graphemeStarts.Add(text.Length);
        int graphemeCount = graphemeStarts.Count - 1;

        IReadOnlyList<TextLayout.TextLine> textLines = this.textBox.TextLines;
        if (textLines.Count == 0)
        {
            // Text that no line lays out, such as a lone variation selector, has no glyph to give a line its size. The
            // lines still cover the text, so one empty line holds all of it, where the text starts.
            return [new LineMetrics(0, text.Length, 0, graphemeCount, 0, 0, 0, this.options.Origin, 0)];
        }

        // A line breaks only between graphemes and the lines are in the order of the text, so each line runs from its
        // first grapheme to the first grapheme of the next line. The first line starts at the start of the text and
        // the last ends at its end, so the characters that no line lays out, such as the whitespace at a wrap or a line
        // feed, are in the line that they end. The boxes are at the zero origin, and the origin is added in pixels, as
        // the glyph bounds are.
        TextLayout.LineBox[] boxes = this.GetPlacement().Boxes;
        float dpi = this.options.Dpi;
        LineMetrics[] metrics = new LineMetrics[textLines.Count];
        for (int i = 0; i < textLines.Count; i++)
        {
            int start = i == 0 ? 0 : textLines[i].FirstGraphemeIndex;
            int end = i == textLines.Count - 1 ? graphemeCount : textLines[i + 1].FirstGraphemeIndex;
            TextLayout.LineBox box = boxes[i];
            metrics[i] = new LineMetrics(
                graphemeStarts[start],
                graphemeStarts[end] - graphemeStarts[start],
                start,
                end - start,
                box.Ascender * dpi,
                (box.LineHeight - box.Ascender) * dpi,
                box.LineHeight * dpi,
                (box.Start * dpi) + this.options.Origin,
                box.Extent * dpi);
        }

        return metrics;
    }

    private CharacterMeasure GetCharacterAdvances()
        => this.Cache(ref this.characterAdvances, static self => CreateMeasure(TextMeasurer.TryGetCharacterAdvances(self.GetPlacement().Glyphs, self.options.Dpi, out GlyphBounds[] items), items));

    private CharacterMeasure GetCharacterSizes()
        => this.Cache(ref this.characterSizes, static self => CreateMeasure(TextMeasurer.TryGetCharacterSizes(self.GetPlacement().Glyphs, self.options.Dpi, out GlyphBounds[] items), items));

    private CharacterMeasure GetCharacterBounds()
        => this.Cache(ref this.characterBounds, static self => CreateMeasure(TextMeasurer.TryGetCharacterBounds(self.GetPlacement().Glyphs, self.options.Dpi, self.options.Origin, out GlyphBounds[] items), items));

    private static CharacterMeasure CreateMeasure(bool hasSize, GlyphBounds[] items)
        => new(items, hasSize);

    /// <summary>
    /// The glyphs of the shaped lines at the zero origin, and the box of each line.
    /// </summary>
    private sealed class Placement(IReadOnlyList<GlyphLayout> glyphs, TextLayout.LineBox[] boxes)
    {
        public IReadOnlyList<GlyphLayout> Glyphs { get; } = glyphs;

        public TextLayout.LineBox[] Boxes { get; } = boxes;
    }

    /// <summary>
    /// A measure of each glyph, and whether any of them has a size.
    /// </summary>
    private sealed class CharacterMeasure(GlyphBounds[] items, bool hasSize)
    {
        public GlyphBounds[] Items { get; } = items;

        public bool HasSize { get; } = hasSize;
    }

    /// <summary>
    /// A cached value type, held by reference so that a thread reads it whole.
    /// </summary>
    private sealed class Cell<T>(T value)
    {
        public T Value { get; } = value;
    }
}
