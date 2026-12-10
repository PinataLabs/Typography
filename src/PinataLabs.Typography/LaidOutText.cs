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
    private int[]? graphemeStarts;
    private GraphemeEdges? graphemeEdges;
    private Cell<CaretPosition>? caretOnLineAfterLineBreak;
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
    /// Finds the grapheme nearest to a point and the side of it that the point is on, as DirectWrite's
    /// <c>HitTestPoint</c> does. Pass <see cref="TextHit.StringIndex"/> and <see cref="TextHit.IsTrailing"/> to
    /// <see cref="GetCaretPosition(int, bool)"/> to place a caret at the point. For a point inside the text, that caret is
    /// within half a grapheme of the point along the line. The point is in pixels, in the space of
    /// <see cref="GlyphBounds.Bounds"/>, so <see cref="TextOptions.Origin"/> is applied. It is on a row of text in a
    /// horizontal layout and on a column of it in a vertical one.
    /// <para>
    /// The line is the one whose box holds the point across the line. A point above the first line or below the last picks
    /// that line, and a point between two lines, where line spacing leaves a gap, picks the nearer one. Along the line the
    /// grapheme is the one whose box holds the point. A point before the start of the line picks the first grapheme in
    /// visual order, and a point past the end picks the last. A grapheme inside a ligature has the part of the ligature that
    /// <see cref="GetCaretPosition(int, bool)"/> gives it, so a hit is on the component under the point. The point is
    /// on the trailing half of the grapheme when it is past the middle of its box, in the direction that the grapheme reads.
    /// <see cref="TextHit.IsInside"/> is <see langword="false"/> when the point had to be moved to a line or a grapheme.
    /// </para>
    /// <para>
    /// A hard line break has no box. A point past the end of a line that ends in one hits the break, on its leading side, so
    /// the caret goes before the break. That end is the one that the paragraph of the line reads to, which in a line of mixed
    /// directions is not always where the break is on the screen. A point past the other end hits the grapheme there.
    /// </para>
    /// <para>
    /// White space that a soft line break leaves at the end of a line keeps its advance, after the last grapheme in the
    /// direction that the line reads, so a point over it hits the space. A coordinate that is infinite is as far past the
    /// text as it can be, and one that is not a number picks the first line and the grapheme where the line starts to read.
    /// </para>
    /// <para>
    /// The empty line after a hard line break at the end of the text is a line for this method, as it is for
    /// <see cref="GetCaretPosition(int, bool)"/>. A point nearer to it than to the last line of <see cref="Lines"/>, which
    /// is a point below that line, hits <see cref="TextLength"/> on a line whose index is the length of
    /// <see cref="Lines"/>, with <see cref="TextHit.IsInside"/> <see langword="false"/> and <see cref="TextHit.IsTrailing"/>
    /// <see langword="false"/>, which gives the caret on that line. Text with no characters has the hit at index 0.
    /// </para>
    /// </summary>
    /// <param name="point">The point, in pixels.</param>
    /// <returns>The hit.</returns>
    public TextHit HitTest(Vector2 point)
    {
        if (this.textLength == 0)
        {
            return new TextHit(0, false, false, 0);
        }

        CaretPosition? lineAfterBreak = CodePoint.IsNewLine(new CodePoint(this.text![^1])) ? this.GetCaretOnLineAfterLineBreak() : null;
        return TextHitTester.HitTest(point, this.GetLines(), this.GetGraphemeEdges(), this.GetGraphemeStarts(), this.text!, this.options.LayoutMode.IsHorizontal(), lineAfterBreak);
    }

    /// <summary>
    /// Gets the rectangles that highlight a range of the text, as DirectWrite's <c>HitTestTextRange</c> gives them. A
    /// rectangle spans its line box across the line, from the top of the ascender to the bottom of the descender of
    /// <see cref="LineMetrics"/>, and it covers the selected graphemes along the line. In a vertical line it spans the
    /// column, and covers the graphemes along y.
    /// <para>
    /// The selection splits into rectangles at line breaks, so each line gives its own. It splits again wherever the selected
    /// text is not visually contiguous on its line, which happens in mixed-direction text: a range that runs from "abc"
    /// into a Hebrew word covers the end of "abc" and the right end of the Hebrew word, and not the letters between them,
    /// so it gives two rectangles on the line. Graphemes that sit side by side on the screen share a rectangle, whatever
    /// their directions. A grapheme inside a ligature uses the places of <see cref="GetCaretPosition(int, bool)"/>, so a
    /// range that covers half of an "ffi" ligature covers half of its glyph.
    /// </para>
    /// <para>
    /// Each end of the range moves out to the boundary of its grapheme, so a grapheme that the range touches is selected
    /// whole, as in DirectWrite. A line break has no width and adds no rectangle, so a selection that takes in a line break
    /// does not mark the end of its line. White space that a line keeps at a soft break has its advance and is highlighted.
    /// A hyphen that a break adds, as <see cref="Hyphens.Auto"/> does, ends its line and is highlighted whenever the
    /// grapheme before it is, as the hyphen of a soft hyphen in the text is. It is no part of that grapheme for any other
    /// purpose, so selecting only the text after the grapheme does not highlight it.
    /// </para>
    /// </summary>
    /// <param name="stringIndex">The UTF-16 index in the text of the first character of the range.</param>
    /// <param name="length">The number of UTF-16 code units of the range.</param>
    /// <returns>
    /// The rectangles, in the order of the first character that each covers, in pixels at <see cref="TextOptions.Dpi"/>. A
    /// <paramref name="length"/> of 0 gives no rectangle.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="stringIndex"/> is below 0 or above <see cref="TextLength"/>, <paramref name="length"/> is below 0,
    /// or the range runs past the end of the text.
    /// </exception>
    public FontRectangle[] GetSelectionRectangles(int stringIndex, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stringIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stringIndex, this.textLength);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, this.textLength - stringIndex);

        return length == 0
            ? []
            : SelectionRectangles.Create(this.GetGraphemeEdges(), this.GetLines(), this.GetGraphemeStarts(), stringIndex, length, this.options.LayoutMode.IsHorizontal());
    }

    /// <summary>
    /// Gets the place of the caret at the edge of a character, as DirectWrite's <c>HitTestTextPosition</c> gives it. A caret
    /// stops at the boundaries of grapheme clusters, so an index inside a grapheme moves back to the start of that grapheme.
    /// Inside a ligature, a caret stops between its graphemes where the font's GDEF ligature carets put it, and at an even
    /// share of the ligature's advance where the font has none.
    /// <para>
    /// The leading edge of a grapheme is the edge where reading it begins, which is its left edge in left-to-right text and
    /// its right edge in right-to-left text. The trailing edge is the other. At the boundary of two runs of different
    /// directions one logical position has two places, which are the trailing edge of the grapheme before it and the
    /// leading edge of the grapheme after it. Both are available, and the caller keeps the one it means.
    /// </para>
    /// <para>
    /// A line break has no width, so both of its edges are at the end of its line. The caret at the end of text that ends in
    /// a line break is the exception: an editor types on the empty line after the break, as DirectWrite places the caret
    /// there. That line is not one of <see cref="Lines"/>, which hold the text and so end with the line that holds the break.
    /// The caret is on that line, at the start edge of its paragraph, which is the left edge in left-to-right text and the
    /// right edge in right-to-left text, as <see cref="TextOptions.TextDirection"/> says, and as
    /// <see cref="TextOptions.TextAlignment"/> and the wrapping length put it. It is one line height past the last line in
    /// the direction that lines are stacked, and its <see cref="CaretPosition.LineIndex"/> is the length of
    /// <see cref="Lines"/>. Text with no characters has a caret of no length at <see cref="TextOptions.Origin"/>.
    /// </para>
    /// </summary>
    /// <param name="stringIndex">
    /// The UTF-16 index in the text of a character. An index equal to <see cref="TextLength"/> is the trailing edge of the
    /// last grapheme, whatever <paramref name="trailing"/> is.
    /// </param>
    /// <param name="trailing"><see langword="true"/> for the trailing edge of the grapheme, and <see langword="false"/> for its leading edge.</param>
    /// <returns>The caret.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stringIndex"/> is below 0 or above <see cref="TextLength"/>.</exception>
    public CaretPosition GetCaretPosition(int stringIndex, bool trailing)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stringIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stringIndex, this.textLength);

        if (this.textLength == 0)
        {
            return new CaretPosition(this.options.Origin, this.options.Origin, 0, false);
        }

        int[] starts = this.GetGraphemeStarts();
        int graphemeCount = starts.Length - 1;
        int grapheme;
        if (stringIndex == this.textLength)
        {
            grapheme = graphemeCount - 1;
            trailing = true;
        }
        else
        {
            // The grapheme that holds the index starts at the last start that is not past it.
            int found = Array.BinarySearch(starts, 0, graphemeCount, stringIndex);
            grapheme = found >= 0 ? found : ~found - 1;
        }

        if (stringIndex == this.textLength && CodePoint.IsNewLine(new CodePoint(this.text![^1])))
        {
            return this.GetCaretOnLineAfterLineBreak();
        }

        GraphemeEdges.Edge edge = this.GetGraphemeEdges()[grapheme];
        LineMetrics line = this.GetLines()[edge.LineIndex];
        float along = trailing ? edge.Trailing : edge.Leading;
        return this.options.LayoutMode.IsHorizontal()
            ? new CaretPosition(new Vector2(along, line.Start.Y), new Vector2(along, line.Start.Y + line.LineHeight), edge.LineIndex, edge.IsRightToLeft)
            : new CaretPosition(new Vector2(line.Start.X, along), new Vector2(line.Start.X + line.LineHeight, along), edge.LineIndex, edge.IsRightToLeft);
    }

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

    // The caret on the empty line that follows a line break at the end of the text. The line is one line height after the
    // last one in the direction of the block, and the paragraph that the break starts has no strong character, so it reads
    // left to right unless the options say otherwise. The line starts where the options align a line of that direction,
    // and the box that they align it in is found from the last line.
    private CaretPosition GetCaretOnLineAfterLineBreak()
        => this.Cache(ref this.caretOnLineAfterLineBreak, static self => new Cell<CaretPosition>(self.CreateCaretOnLineAfterLineBreak())).Value;

    private CaretPosition CreateCaretOnLineAfterLineBreak()
    {
        LineMetrics[] lines = this.GetLines();
        LineMetrics last = lines[^1];
        TextLayout.TextBox box = this.textBox!;
        bool isHorizontal = this.options.LayoutMode.IsHorizontal();
        TextDirection direction = this.options.TextDirection == TextDirection.RightToLeft ? TextDirection.RightToLeft : TextDirection.LeftToRight;
        TextDirection lastDirection = box.TextLines.Count > 0 ? box.TextLines[^1].Direction : TextDirection.LeftToRight;

        float maxAdvance = TextLayout.GetMaxScaledAdvance(box, this.options) * this.options.Dpi;
        float lastStart = isHorizontal ? last.Start.X : last.Start.Y;
        float boxStart = lastStart - TextLayout.GetAlignmentOffset(this.options, lastDirection, maxAdvance, last.Extent);
        float along = boxStart + TextLayout.GetAlignmentOffset(this.options, direction, maxAdvance, 0);
        bool isRightToLeft = direction == TextDirection.RightToLeft;
        float lineHeight = last.LineHeight;
        float step = TextLayout.IsReversed(this.options.LayoutMode) ? -lineHeight : lineHeight;

        return isHorizontal
            ? new CaretPosition(new Vector2(along, last.Start.Y + step), new Vector2(along, last.Start.Y + step + lineHeight), lines.Length, isRightToLeft)
            : new CaretPosition(new Vector2(last.Start.X + step, along), new Vector2(last.Start.X + step + lineHeight, along), lines.Length, isRightToLeft);
    }

    // The UTF-16 index of the start of each grapheme, and the length of the text after the last one.
    private int[] GetGraphemeStarts()
        => this.Cache(ref this.graphemeStarts, static self => self.CreateGraphemeStarts());

    private int[] CreateGraphemeStarts()
    {
        string text = this.text ?? throw new InvalidOperationException("A transient layout keeps no text, so it has no graphemes.");
        List<int> starts = [];
        var graphemes = new SpanGraphemeEnumerator(text);
        int charIndex = 0;
        while (graphemes.MoveNext())
        {
            starts.Add(charIndex);
            charIndex += graphemes.Current.Length;
        }

        starts.Add(text.Length);
        return [.. starts];
    }

    private GraphemeEdges GetGraphemeEdges()
        => this.Cache(ref this.graphemeEdges, static self => GraphemeEdges.Create(self.GetPlacement().Glyphs, self.textBox, self.GetLines(), self.GetGraphemeStarts().Length - 1, self.options));

    private LineMetrics[] GetLines()
        => this.Cache(ref this.lines, static self => self.CreateLines());

    private LineMetrics[] CreateLines()
    {
        if (this.textBox is null)
        {
            return [];
        }

        string text = this.text ?? throw new InvalidOperationException("A transient layout keeps no text, so it has no lines.");

        int[] graphemeStarts = this.GetGraphemeStarts();
        int graphemeCount = graphemeStarts.Length - 1;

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
