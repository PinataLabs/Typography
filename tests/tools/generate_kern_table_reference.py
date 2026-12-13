#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds KernTable.ttf and writes KernTable.harfbuzz.json, how HarfBuzz kerns with a kern table that the script
writes byte by byte (issue #334).

Usage (from the repository root, fontTools and uharfbuzz):

    python tests/tools/generate_kern_table_reference.py

KernTable.ttf has no kern table and no GPOS. Its glyphs are .notdef, A, B, C, V, alef, bet and the combining acute,
600 units wide, in that order of glyph IDs. Each row names a case, gives the kern table as hex, a text, and the glyph
ID, x advance, x offset and y offset of each glyph that HarfBuzz gives in font units, in visual order.
KernTableReferenceTests puts the table into the font, shapes the text and checks that the library gives the same glyphs.

The cases cover what HarfBuzz 15.0.0 does with:

* a damaged table. HarfBuzz sanitizes the kern table as a whole: when the header of a subtable, its length or its data
  does not fit, it drops the whole table. The length of the last subtable may be shorter than its data, for the 16-bit
  length of a large subtable of format 0, but not longer than the table. A subtable of a format it does not know passes.
* more than one subtable. HarfBuzz kerns with each subtable in turn and splits the value of each between the two glyphs
  of the pair, so two subtables that kern a pair by an odd value each round twice. It adds the value of a subtable with
  the override bit too, and of one with the minimum bit. It kerns a pair with .notdef.
* formats 1 and 3, the state table and the class index of Apple, in a table of either version. A kern action of
  format 1 moves the advance and the offset of its glyph by the whole value. HarfBuzz applies the actions only when as
  many values as the glyphs on the stack fit in the subtable.
* cross-stream kerning, which sets the y offset of the second glyph of the pair, or adds to the y offset of a glyph of
  format 1. Each glyph then takes the y offset of the glyph before it on the line, so the offsets add up along the line.
  A font with a cross-stream subtable takes the advance of a mark away and does not place the mark on its base.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import io
import os
import struct

from harfbuzz_reference import FONTS, build_font, write_reference

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables.DefaultTable import DefaultTable

REFERENCE = os.path.join(FONTS, "KernTable.harfbuzz.json")

A, B, C, V, ALEF, BET, ACUTE = 1, 2, 3, 4, 5, 6, 7
GLYPH_COUNT = 8

# The coverage of an OpenType subtable: horizontal, minimum, cross-stream, override.
HORIZONTAL, MINIMUM, CROSS_STREAM, OVERRIDE = 0x01, 0x02, 0x04, 0x08

# The coverage of an Apple subtable: vertical, cross-stream, variation.
APPLE_VERTICAL, APPLE_CROSS_STREAM, APPLE_VARIATION = 0x80, 0x40, 0x20


def u16(value):
    return struct.pack(">H", value & 0xFFFF)


def u32(value):
    return struct.pack(">I", value)


def ot_table(*subtables, count=None):
    return u16(0) + u16(len(subtables) if count is None else count) + b"".join(subtables)


def apple_table(*subtables, count=None):
    return u32(0x00010000) + u32(len(subtables) if count is None else count) + b"".join(subtables)


def ot_subtable(table_format, data, coverage=HORIZONTAL, length=None):
    return u16(0) + u16(6 + len(data) if length is None else length) + bytes([table_format, coverage]) + data


def apple_subtable(table_format, data, coverage=0, length=None):
    return u32(8 + len(data) if length is None else length) + bytes([coverage, table_format]) + u16(0) + data


def format0(pairs, count=None):
    data = u16(len(pairs) if count is None else count) + u16(0) + u16(0) + u16(0)
    for left, right, value in sorted(pairs):
        data += u16(left) + u16(right) + u16(value)
    return data


def format2(left_classes, right_classes, values, left_offset=None):
    """Class 0 of each side is a row or a column of zeros, so a glyph that the class table lacks is not kerned."""
    rows, columns = len(values), len(values[0])
    header = 8
    left = u16(min(left_classes)) + u16(len(left_classes))
    right = u16(min(right_classes)) + u16(len(right_classes))
    left_start = 6 + header
    right_start = left_start + 4 + 2 * len(left_classes)
    array = right_start + 4 + 2 * len(right_classes)
    left += b"".join(u16(array + 2 * columns * left_classes[g]) for g in sorted(left_classes))
    right += b"".join(u16(2 * right_classes[g]) for g in sorted(right_classes))
    cells = b"".join(u16(values[r][c]) for r in range(rows) for c in range(columns))
    return (u16(2 * columns) + u16(left_start if left_offset is None else left_offset) + u16(right_start) + u16(array)
            + left + right + cells)


def format3(value):
    """Kerns A V by the value: A is the left class 1, V the right class 1, and kernIndex 3 points to the value."""
    left = bytes(1 if g == A else 0 for g in range(GLYPH_COUNT))
    right = bytes(1 if g == V else 0 for g in range(GLYPH_COUNT))
    return (u16(GLYPH_COUNT) + bytes([2, 2, 2, 0]) + u16(0) + u16(value) + left + right + bytes([0, 0, 0, 1]))


def format1(actions):
    """A state machine that pushes each A, and at a V after an A pushes the V too and pops the actions.

    The classes are those of Apple: 0 end of text, 1 out of bounds, 2 deleted glyph, 3 end of line, then A is 4 and
    V is 5. State 2 follows an A. The kern actions are byte offsets from the start of the state table."""
    classes = 6
    class_table = 10
    class_bytes = u16(A) + u16(V - A + 1) + bytes([4, 1, 1, 5])
    state_array = class_table + len(class_bytes)
    states = bytes([0, 0, 0, 0, 1, 0]) + bytes([0, 0, 0, 0, 1, 0]) + bytes([0, 0, 0, 0, 1, 2])
    entry_table = state_array + len(states)
    kern_action = entry_table + 3 * 4
    push, state0, state2 = 0x8000, state_array, state_array + 2 * classes
    entries = u16(state0) + u16(0) + u16(state2) + u16(push) + u16(state0) + u16(push | kern_action)
    return (u16(classes) + u16(class_table) + u16(state_array) + u16(entry_table) + u16(kern_action)
            + class_bytes + states + entries + b"".join(u16(v) for v in actions))


AV = format0([(A, V, -100)])
BC = format0([(B, C, -40)])

TABLE_CASES = [
    # Damage.
    ("intact", ot_table(ot_subtable(0, AV)), "AVBC"),
    ("version 2", u16(2) + u16(1) + ot_subtable(0, AV), "AVBC"),
    ("subtable count past the table", ot_table(ot_subtable(0, AV), count=2), "AVBC"),
    ("header of the second subtable past the table", ot_table(ot_subtable(0, AV), u16(0) + u16(6)), "AVBC"),
    ("length shorter than the header", ot_table(ot_subtable(0, AV, length=4), ot_subtable(0, BC)), "AVBC"),
    ("length of the first subtable past the table", ot_table(ot_subtable(0, AV, length=200), ot_subtable(0, BC)),
     "AVBC"),
    ("length of the last subtable past the table", ot_table(ot_subtable(0, AV), ot_subtable(0, BC, length=200)),
     "AVBC"),
    ("length of the last subtable shorter than its pairs", ot_table(ot_subtable(0, AV), ot_subtable(0, BC, length=8)),
     "AVBC"),
    ("pairs of the first subtable past its length", ot_table(ot_subtable(0, AV, length=14), ot_subtable(0, BC)),
     "AVBC"),
    ("pair count of the last subtable past the table", ot_table(ot_subtable(0, AV), ot_subtable(0, format0(
        [(B, C, -40)], count=50))), "AVBC"),
    ("unknown format", ot_table(ot_subtable(9, b"\xFF" * 4), ot_subtable(0, BC)), "AVBC"),
    ("format 2 class table past the subtable", ot_table(ot_subtable(2, format2({A: 1}, {V: 1}, [[0, 0], [0, -70]],
                                                                              left_offset=400)), ot_subtable(0, BC)),
     "AVBC"),
    ("Apple length past the table", apple_table(apple_subtable(0, AV, length=200)), "AVBC"),
    ("Apple subtable count past the table", apple_table(apple_subtable(0, AV), count=2), "AVBC"),
    # Two subtables.
    ("odd value", ot_table(ot_subtable(0, format0([(A, V, -101)]))), "AV"),
    ("two subtables of odd values", ot_table(ot_subtable(0, format0([(A, V, -1)])),
                                             ot_subtable(0, format0([(A, V, -1)]))), "AV"),
    ("two subtables of odd positive values", ot_table(ot_subtable(0, format0([(A, V, 101)])),
                                                      ot_subtable(0, format0([(A, V, 101)]))), "AV"),
    ("override", ot_table(ot_subtable(0, AV), ot_subtable(0, format0([(A, V, -30)]), HORIZONTAL | OVERRIDE)), "AV"),
    (".notdef", ot_table(ot_subtable(0, format0([(A, 0, -100), (0, A, -30)]))), "AZA"),
    ("minimum", ot_table(ot_subtable(0, format0([(A, V, -30)]), HORIZONTAL | MINIMUM)), "AV"),
    ("vertical subtable", ot_table(ot_subtable(0, AV, 0)), "AV"),
    ("Apple vertical subtable", apple_table(apple_subtable(0, AV, APPLE_VERTICAL)), "AV"),
    ("Apple variation subtable", apple_table(apple_subtable(0, AV, APPLE_VARIATION)), "AV"),
    ("two subtables in Hebrew", ot_table(ot_subtable(0, format0([(BET, ALEF, -1)])),
                                         ot_subtable(0, format0([(BET, ALEF, -1)]))), "\u05D0\u05D1"),
    # Formats 1 and 3.
    ("format 3", ot_table(ot_subtable(3, format3(-70))), "AVBAV"),
    ("Apple format 3", apple_table(apple_subtable(3, format3(-70))), "AVBAV"),
    ("format 1", ot_table(ot_subtable(1, format1([-40, -61]))), "AVBAAV"),
    ("Apple format 1", apple_table(apple_subtable(1, format1([-40, -61]))), "AVBAAV"),
    # Cross-stream.
    ("cross-stream", ot_table(ot_subtable(0, format0([(A, V, 100)]), HORIZONTAL | CROSS_STREAM)), "AVBAV"),
    ("cross-stream and along the line", ot_table(ot_subtable(0, format0([(A, V, -100)])), ot_subtable(
        0, format0([(A, V, 100), (V, B, 30)]), HORIZONTAL | CROSS_STREAM)), "AVBAV"),
    ("Apple cross-stream", apple_table(apple_subtable(0, format0([(A, V, 100)]), APPLE_CROSS_STREAM)), "AVBAV"),
    ("cross-stream in Hebrew", ot_table(ot_subtable(0, format0([(BET, ALEF, 100)]), HORIZONTAL | CROSS_STREAM)),
     "\u05D0\u05D1\u05D0"),
    ("Apple format 1 cross-stream", apple_table(apple_subtable(1, format1([40, 61]), APPLE_CROSS_STREAM)), "AVBAAV"),
    # Marks.
    ("mark between the pair", ot_table(ot_subtable(0, AV)), "A\u0301V"),
    ("mark and cross-stream", ot_table(ot_subtable(0, format0([(A, V, 100)]), HORIZONTAL | CROSS_STREAM)),
     "A\u0301VA\u0301"),
    ("mark and format 1", ot_table(ot_subtable(1, format1([-40, -61]))), "AV\u0301A\u0301"),
    ("mark and format 0", ot_table(ot_subtable(0, format0([(B, C, -40)]))), "AV\u0301A\u0301"),
]


def shape(data, text):
    font = hb.Font(hb.Face(data))
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(font, buffer)
    return [[i.codepoint, p.x_advance, p.x_offset, p.y_offset] for i, p in zip(buffer.glyph_infos, buffer.glyph_positions)]


def with_kern(path, data):
    font = TTFont(path)
    font["kern"] = DefaultTable("kern")
    font["kern"].data = data
    stream = io.BytesIO()
    font.save(stream)
    return stream.getvalue()


def main():
    path = build_font("KernTable.ttf", [0x41, 0x42, 0x43, 0x56, 0x05D0, 0x05D1, 0x0301])
    rows = [{"case": case, "kern": table.hex(), "text": text, "glyphs": shape(with_kern(path, table), text)}
            for case, table, text in TABLE_CASES]
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
