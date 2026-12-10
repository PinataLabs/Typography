// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Docs;

/// <summary>
/// The code samples of the hit testing page of the docs website. Each part between <c>// &lt;docs&gt;</c> and <c>// &lt;/docs&gt;</c> is one code block of the page, in the order of
/// the page, and <see cref="EditorLoopTests"/> checks that the page shows them as they are here and runs them.
/// </summary>
public static class EditorLoop
{
    public static LaidOutText LayOutOnce(TextOptions options)
    {
        // <docs>
        LaidOutText laidOut = TextMeasurer.Layout("abc abc", options);

        // </docs>
        return laidOut;
    }

    public static (TextHit Hit, CaretPosition Caret) PlaceTheCaret(LaidOutText laidOut, Vector2 pointer)
    {
        // <docs>
        TextHit hit = laidOut.HitTest(pointer);
        CaretPosition caret = laidOut.GetCaretPosition(hit.StringIndex, hit.IsTrailing);

        // Draw the caret as a line from caret.Start to caret.End.

        // </docs>
        return (hit, caret);
    }

    public static (TextHit Hit, CaretPosition Caret) PastTheEnd(TextOptions options)
    {
        // <docs>
        LaidOutText laidOut = TextMeasurer.Layout("abc", options);
        LineMetrics line = laidOut.Lines[0];

        // A point far to the right of the line, at the middle of its height.
        Vector2 pointer = new(line.Start.X + line.Extent + 1000, line.Start.Y + (line.LineHeight / 2));

        TextHit hit = laidOut.HitTest(pointer);  // StringIndex 2, IsTrailing true, IsInside false
        CaretPosition caret = laidOut.GetCaretPosition(hit.StringIndex, hit.IsTrailing); // After "c"

        // </docs>
        return (hit, caret);
    }

    public static (CaretPosition AfterLatin, CaretPosition BeforeHebrew) TwoCaretsAtABidiBoundary(TextOptions options)
    {
        // <docs>
        // "abc" and then the Hebrew letters alef, bet and gimel, in a left-to-right paragraph.
        LaidOutText laidOut = TextMeasurer.Layout("abc\u05D0\u05D1\u05D2", options);

        // The trailing edge of "c", at the right end of "abc".
        CaretPosition afterLatin = laidOut.GetCaretPosition(2, trailing: true);

        // The leading edge of alef, at the right end of the Hebrew run.
        CaretPosition beforeHebrew = laidOut.GetCaretPosition(3, trailing: false);

        // </docs>
        return (afterLatin, beforeHebrew);
    }

    public static (LaidOutText LaidOut, CaretPosition Caret, bool OnTheEmptyLine, TextHit Hit) TheEmptyLastLine(TextOptions options)
    {
        // <docs>
        LaidOutText laidOut = TextMeasurer.Layout("abc\n", options);

        // laidOut.Lines.Length is 1. The line after the break holds no text.
        CaretPosition caret = laidOut.GetCaretPosition(laidOut.TextLength, trailing: false);
        bool onTheEmptyLine = caret.LineIndex == laidOut.Lines.Length; // true

        // A point below the text hits the same place.
        LineMetrics last = laidOut.Lines[^1];
        TextHit hit = laidOut.HitTest(new Vector2(last.Start.X, last.Start.Y + (last.LineHeight * 1.5F)));

        // hit.StringIndex is laidOut.TextLength, and hit.LineIndex is laidOut.Lines.Length.

        // </docs>
        return (laidOut, caret, onTheEmptyLine, hit);
    }

    public static TextHit TheSpaceAtASoftBreak(TextOptions options)
    {
        // <docs>
        // The text wraps after "abc ", and the space stays at the end of the first line.
        LaidOutText laidOut = TextMeasurer.Layout("abc abc", new TextOptions(options) { WrappingLength = 200 });
        LineMetrics first = laidOut.Lines[0];

        // Extent ends after "c". The space is past it.
        Vector2 pointer = new(first.Start.X + first.Extent + 1, first.Start.Y + (first.LineHeight / 2));
        TextHit hit = laidOut.HitTest(pointer); // StringIndex 3, the space, and IsInside true

        // </docs>
        return hit;
    }

    public static (FontRectangle[] Rectangles, FontRectangle[] Snapped) Select(TextOptions options)
    {
        // <docs>
        // "a" with a combining acute accent is one grapheme of two characters.
        LaidOutText laidOut = TextMeasurer.Layout("a\u0301bc", options);

        FontRectangle[] rectangles = laidOut.GetSelectionRectangles(0, 3); // "a\u0301b": one rectangle

        // A range of the accent alone grows to the whole grapheme, so it gives the rectangle of "a\u0301".
        FontRectangle[] snapped = laidOut.GetSelectionRectangles(1, 1);

        // </docs>
        return (rectangles, snapped);
    }

    public static (FontRectangle[] AcrossTheBreak, FontRectangle[] TheBreakAlone) SelectALineBreak(TextOptions options)
    {
        // <docs>
        LaidOutText laidOut = TextMeasurer.Layout("abc\nabc", options);

        FontRectangle[] acrossTheBreak = laidOut.GetSelectionRectangles(1, 4); // "bc\na": two rectangles, one on each line
        FontRectangle[] theBreakAlone = laidOut.GetSelectionRectangles(3, 1);  // "\n": no rectangle

        // </docs>
        return (acrossTheBreak, theBreakAlone);
    }
}

// <docs>
// A text box that lays its text out once for each edit, and answers every pointer event and every redraw from that layout.
public sealed class TextBox
{
    private readonly TextOptions options;
    private string text = string.Empty;
    private LaidOutText laidOut;

    // The caret is a grapheme and a side of it, as HitTest gives them.
    private int caretIndex;
    private bool caretTrailing;

    // The selection runs from the anchor to the caret. Both are offsets between graphemes.
    private int anchor;

    public TextBox(TextOptions options)
    {
        this.options = options;
        this.laidOut = TextMeasurer.Layout(this.text, options);
    }

    public string Text
    {
        get => this.text;
        set
        {
            this.text = value;
            this.laidOut = TextMeasurer.Layout(value, this.options);
            this.caretIndex = value.Length;
            this.caretTrailing = false;
            this.anchor = value.Length;
        }
    }

    public CaretPosition Caret => this.laidOut.GetCaretPosition(this.caretIndex, this.caretTrailing);

    public FontRectangle[] Selection
    {
        get
        {
            int start = Math.Min(this.anchor, this.CaretOffset);
            int end = Math.Max(this.anchor, this.CaretOffset);
            return this.laidOut.GetSelectionRectangles(start, end - start);
        }
    }

    // The offset of the caret in the text: before its grapheme, or after it on the trailing side.
    private int CaretOffset
    {
        get
        {
            if (!this.caretTrailing)
            {
                return this.caretIndex;
            }

            SpanGraphemeEnumerator graphemes = this.text.AsSpan(this.caretIndex).EnumerateGraphemes();
            graphemes.MoveNext();
            return this.caretIndex + graphemes.Current.Length;
        }
    }

    // A press moves the caret to the pointer. With Shift held, it keeps the anchor and extends the selection.
    public void PointerDown(Vector2 pointer, bool shift)
    {
        this.MoveCaret(pointer);
        if (!shift)
        {
            this.anchor = this.CaretOffset;
        }
    }

    // A drag moves the caret and keeps the anchor.
    public void PointerMove(Vector2 pointer) => this.MoveCaret(pointer);

    // Draws the glyphs of the same layout. Fill the Selection rectangles before it, and draw the Caret after it.
    public void Draw(IGlyphRenderer renderer) => TextRenderer.RenderTextTo(renderer, this.laidOut);

    private void MoveCaret(Vector2 pointer)
    {
        TextHit hit = this.laidOut.HitTest(pointer);
        this.caretIndex = hit.StringIndex;
        this.caretTrailing = hit.IsTrailing;
    }
}

// </docs>
