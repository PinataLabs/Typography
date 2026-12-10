---
title: Hit testing, carets and selection
description: Build the editor loop on LaidOutText. Lay text out once, then hit test a pointer, place the caret and draw the selection from the same layout.
---

A text editor asks three questions about its text many times a second. Which character is under the
pointer? Where does the caret go? Which rectangles show the selection? `LaidOutText` answers all three
from one layout, so the text is shaped and broken into lines once for each edit, not once for each
question.

All positions are in pixels at `TextOptions.Dpi`, in the same space as `GlyphBounds.Bounds`.
`TextOptions.Origin` is already applied, so a pointer position in that space goes in as it is.

## Lay the text out once for each edit

Call `TextMeasurer.Layout` when the text or the options change, and keep the result:

```csharp
LaidOutText laidOut = TextMeasurer.Layout("abc abc", options);
```

Every query on this page reads `laidOut` and does not lay the text out again. A `LaidOutText` is
immutable. After an edit, call `Layout` again and replace the old result. To draw the text, pass the
same result to `TextRenderer.RenderTextTo`. [Measuring text](./measuring-text.md#lay-out-once-read-many-times)
lists the measurements that it also gives.

## Hit test the pointer and place the caret

`HitTest` takes a point and gives a `TextHit`: the grapheme nearest to the point, and the side of it
that the point is on. Pass `StringIndex` and `IsTrailing` straight to `GetCaretPosition`:

```csharp
TextHit hit = laidOut.HitTest(pointer);
CaretPosition caret = laidOut.GetCaretPosition(hit.StringIndex, hit.IsTrailing);

// Draw the caret as a line from caret.Start to caret.End.
```

`StringIndex` is the UTF-16 index of the first character of the grapheme. `IsTrailing` is `true`
when the point is past the middle of the grapheme in its reading direction. The caret is a segment,
not a point. In a horizontal line it runs from the top of the line box to the bottom. In a vertical
line it runs across the column. `LineIndex` gives the index of its line in `laidOut.Lines`.

A caret stops at grapheme boundaries. `GetCaretPosition` moves an index inside a grapheme back to the
start of that grapheme. Inside a ligature, the caret stops where the font's GDEF ligature carets put
it. When the font has none, the ligature's advance is divided evenly among its graphemes.

### A point outside the text still gives a hit

`HitTest` always returns a hit. A point above the first line picks the first line, and a point below
the last line picks the last line. A point before the start of a line picks the first grapheme in
visual order, and a point past the end picks the last. In each of these cases `IsInside` is `false`:

```csharp
LaidOutText laidOut = TextMeasurer.Layout("abc", options);
LineMetrics line = laidOut.Lines[0];

// A point far to the right of the line, at the middle of its height.
Vector2 pointer = new(line.Start.X + line.Extent + 1000, line.Start.Y + (line.LineHeight / 2));

TextHit hit = laidOut.HitTest(pointer);  // StringIndex 2, IsTrailing true, IsInside false
CaretPosition caret = laidOut.GetCaretPosition(hit.StringIndex, hit.IsTrailing); // After "c"
```

Use the hit as it is to place the caret. Use `IsInside` when the answer depends on whether the
pointer is over the text, for example to show a text cursor or to start a drag of selected text.

### Leading and trailing edges, and bidi text

The leading edge of a grapheme is the edge where reading it begins. In left-to-right text that is the
left edge. In right-to-left text it is the right edge. The trailing edge is the other one.
`CaretPosition.IsRightToLeft` tells you which direction the grapheme of the caret reads in.

In text of one direction, the trailing edge of one grapheme and the leading edge of the next are at
the same place. At the boundary of two runs of different directions they are not. One position in the
text has two places on the screen:

```csharp
// "abc" and then the Hebrew letters alef, bet and gimel, in a left-to-right paragraph.
LaidOutText laidOut = TextMeasurer.Layout("abc\u05D0\u05D1\u05D2", options);

// The trailing edge of "c", at the right end of "abc".
CaretPosition afterLatin = laidOut.GetCaretPosition(2, trailing: true);

// The leading edge of alef, at the right end of the Hebrew run.
CaretPosition beforeHebrew = laidOut.GetCaretPosition(3, trailing: false);
```

The library does not choose between them. Keep the index and the side together, as `TextHit` gives
them, and the caret stays where the user put it. To draw a split caret, draw both.

### The empty line after a trailing line break

When the text ends in a hard line break, the user types on the empty line after it. That line holds no
text, so `Lines` does not include it. The caret at `TextLength` is on that line, and its `LineIndex`
equals `Lines.Length`:

```csharp
LaidOutText laidOut = TextMeasurer.Layout("abc\n", options);

// laidOut.Lines.Length is 1. The line after the break holds no text.
CaretPosition caret = laidOut.GetCaretPosition(laidOut.TextLength, trailing: false);
bool onTheEmptyLine = caret.LineIndex == laidOut.Lines.Length; // true

// A point below the text hits the same place.
LineMetrics last = laidOut.Lines[^1];
TextHit hit = laidOut.HitTest(new Vector2(last.Start.X, last.Start.Y + (last.LineHeight * 1.5F)));

// hit.StringIndex is laidOut.TextLength, and hit.LineIndex is laidOut.Lines.Length.
```

Check the line index before you read `laidOut.Lines[caret.LineIndex]`, because that index is past the
end of `Lines`. The caret is one line height past the last line, at the start edge of the paragraph.

A line break inside the text has no width. A point past the end of a line that ends in a hard break
hits the break, on its leading side, so the caret goes before the break and not at the start of the
next line.

### White space at a soft line break keeps its advance

When the text wraps at a space, the space stays at the end of the line and keeps its width.
`LineMetrics.Extent` counts the content of the line alone, so the space is past the extent. A point
over the space hits the space:

```csharp
// The text wraps after "abc ", and the space stays at the end of the first line.
LaidOutText laidOut = TextMeasurer.Layout("abc abc", new TextOptions(options) { WrappingLength = 200 });
LineMetrics first = laidOut.Lines[0];

// Extent ends after "c". The space is past it.
Vector2 pointer = new(first.Start.X + first.Extent + 1, first.Start.Y + (first.LineHeight / 2));
TextHit hit = laidOut.HitTest(pointer); // StringIndex 3, the space, and IsInside true
```

The caret after the space is past `Extent`, and a selection that includes the space highlights it. Do
not use `Extent` to clamp a caret or a selection.

## Draw the selection

`GetSelectionRectangles` takes a range of the text, as a UTF-16 index and a length, and gives the
rectangles to fill behind the selected text. Each rectangle spans the full line box across the line:

```csharp
// "a" with a combining acute accent is one grapheme of two characters.
LaidOutText laidOut = TextMeasurer.Layout("a\u0301bc", options);

FontRectangle[] rectangles = laidOut.GetSelectionRectangles(0, 3); // "a\u0301b": one rectangle

// A range of the accent alone grows to the whole grapheme, so it gives the rectangle of "a\u0301".
FontRectangle[] snapped = laidOut.GetSelectionRectangles(1, 1);
```

Each end of the range moves out to the boundary of its grapheme, so a grapheme that the range touches
is selected whole. A grapheme inside a ligature takes its edges from the caret positions, so a range
that covers half of a ligature covers half of its glyph.

The selection splits into rectangles in two places:

- At line breaks. Each line gives its own rectangles.
- Where the selected text is not side by side on the screen. In mixed-direction text, a range that
  runs from "abc" into a Hebrew word covers the end of "abc" and the right end of the Hebrew word, so
  it gives two rectangles on one line.

A hard line break has no width, so a selected break draws no rectangle. A selection that ends at a
break does not mark the end of its line:

```csharp
LaidOutText laidOut = TextMeasurer.Layout("abc\nabc", options);

FontRectangle[] acrossTheBreak = laidOut.GetSelectionRectangles(1, 4); // "bc\na": two rectangles, one on each line
FontRectangle[] theBreakAlone = laidOut.GetSelectionRectangles(3, 1);  // "\n": no rectangle
```

The rectangles come back in the order of the first character that each covers. A length of 0 gives an
empty array. A range outside the text throws `ArgumentOutOfRangeException`, and so does an index
outside the text in `GetCaretPosition`.

## Put the loop together

This text box keeps one `LaidOutText` and lays the text out again only when the text changes. A press
moves the caret, a drag extends the selection from an anchor, and each redraw reads the caret and the
selection from the same layout. It uses `System.Numerics`, `PinataLabs.Typography` and
`PinataLabs.Typography.Unicode`.

The caret is stored as `HitTest` gives it, an index and a side, so it keeps its place at a bidi
boundary. The selection needs offsets between graphemes. On the trailing side, the offset is the end of
the grapheme, which `EnumerateGraphemes` gives:

```csharp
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
```

A real editor also moves the caret with the keyboard. After an edit at an offset, place the caret
with `GetCaretPosition(offset, trailing: false)`, which is the leading edge of the grapheme at that
offset, or the end of the text when the offset is `TextLength`.

## Vertical text

In the vertical layout modes, each line is a column. `HitTest` picks the column by x and the grapheme by
y. A caret is a horizontal segment across the column, and a selection rectangle spans the column width
and runs along y. The code above works without a change.
