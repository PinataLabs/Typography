#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds CMapFormat4.ttf and writes CMapFormat4.harfbuzz.json, the glyphs that HarfBuzz maps code points to through
format 4 cmap subtables built by hand (issue #344).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_cmap_format4_reference.py

HarfBuzz 15.0.0 finds the segment of a code point with a binary search over endCount that compares the code point with
the endCount and the startCount of the middle segment. It does not sort or check the segments, so unsorted or
overlapping segments can hide a code point or map it through another segment than the first that holds it. A
code point past endCount goes right before HarfBuzz checks startCount, which matters for a segment that starts after
its end. When
idRangeOffset is 0, the glyph is the code point plus idDelta. Otherwise the index into the glyph ID array is
idRangeOffset / 2 + (code point - startCount) + i - segCount, in unsigned arithmetic, and an index past the end of the
array, which runs to the end of the cmap table, gives no glyph. So does an entry of 0. HarfBuzz adds idDelta to any
other entry. In both cases it keeps the low 16 bits, and a glyph of 0 is no glyph.

hb_face_collect_unicodes lists the code points of a format 4 subtable without looking any of them up, and does not
check the glyphs against the number of glyphs in the font. It skips the last segment when that segment starts at
0xFFFF. It adds the range of each other segment in order, so a segment that starts after its end adds nothing. Then it
removes each code point of the segment that the segment maps to glyph 0: for idRangeOffset 0, through idDelta; else
an entry of 0 of the glyph ID array, without idDelta. At the first index past the array it removes the rest of the
segment. A removal can take out a code point that an earlier segment added. So it can list a code point that has no
glyph, and leave out one that has.

Each case is a cmap table with one (3,1) subtable of format 4, padded with zeros to the length of the longest case, so
that every case fits the cmap table of the font. The trailing zeros are entries of the glyph ID array. Each row names
the case, gives the cmap table in hex, the glyphs that HarfBuzz gives for the code points, 0 for none, and the code
points that HarfBuzz lists for the face.
CMapFormat4Tests writes each table over the cmap table of the font and reads it. The output is deterministic for one
HarfBuzz version. The reference records the version that wrote it.
"""

import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables.DefaultTable import DefaultTable

from harfbuzz_reference import FONTS, build_font, write_reference

FONT = "CMapFormat4.ttf"
REFERENCE = os.path.join(FONTS, "CMapFormat4.harfbuzz.json")

LAST = (0xFFFF, 0xFFFF, 1, 0)


def array(i, seg_count, k):
    """Gives the idRangeOffset of segment i that points at entry k of the glyph ID array."""
    return 2 * (seg_count - i + k)


def subtable(segments, glyphs):
    """Gives a format 4 subtable of segments (start, end, idDelta, idRangeOffset) in that order."""
    seg_count = len(segments)
    data = struct.pack(">HHHHHHH", 4, 16 + 8 * seg_count + 2 * len(glyphs), 0, 2 * seg_count, 0, 0, 0)
    data += b"".join(struct.pack(">H", s[1]) for s in segments) + bytes(2)
    data += b"".join(struct.pack(">H", s[0]) for s in segments)
    data += b"".join(struct.pack(">h", s[2]) for s in segments)
    data += b"".join(struct.pack(">H", s[3]) for s in segments)
    return data + b"".join(struct.pack(">H", g) for g in glyphs)


def cases():
    return [
        ("idDelta only",
         [(0x41, 0x45, 10, 0), (0x50, 0x52, -0x51, 0), (0x60, 0x61, -0x70, 0), LAST],
         [], [0x40, 0x41, 0x45, 0x46, 0x50, 0x51, 0x52, 0x60, 0x61, 0xFFFF, 0x10041]),
        ("idRangeOffset with idDelta",
         [(0x41, 0x44, 5, array(0, 3, 0)), (0x61, 0x63, 0x7FFF, array(1, 3, 4)), LAST],
         [1, 2, 0, 3, 0x9000, 0x8001, 7],
         [0x40, 0x41, 0x42, 0x43, 0x44, 0x45, 0x61, 0x62, 0x63]),
        ("idRangeOffset with idDelta past 65535",
         [(0x41, 0x42, -3, array(0, 2, 0)), LAST],
         [1, 4],
         [0x41, 0x42]),
        ("index past the glyph array",
         [(0x41, 0x43, 0, 0xFFFE), (0x61, 0x63, 7, 2), LAST],
         [9, 8, 7],
         [0x41, 0x42, 0x43, 0x61, 0x62, 0x63]),
        ("unsorted segments",
         [(0x61, 0x70, 1, 0), (0x30, 0x40, 2, 0), (0x48, 0x50, 3, 0), (0x20, 0x28, 4, 0), LAST],
         [],
         [0x21, 0x30, 0x41, 0x48, 0x50, 0x61, 0x70]),
        ("overlapping segments",
         [(0x40, 0x60, 1, 0), (0x50, 0x70, 100, array(1, 3, 0)), LAST],
         [11, 12, 0, 13],
         [0x40, 0x4F, 0x50, 0x51, 0x52, 0x53, 0x60, 0x61, 0x70]),
        ("start after end",
         [(0x50, 0x58, 1, 0), (0x60, 0x40, 2, 0), (0x41, 0x48, 3, 0), LAST],
         [],
         [0x41, 0x45, 0x50, 0x55, 0x60]),
        ("later segment removes code points",
         [(0x10, 0x20, 1, 0), (0x30, 0x38, 1, 0), (0x41, 0x50, 1, 0), (0x48, 0x4A, -0x49, 0), (0x4C, 0x4E, 0, 0xFFFE),
          (0xFFFF, 0xFFFF, 2, 0)],
         [],
         [0x10, 0x41, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F, 0xFFFF]),
    ]


def tables():
    """Gives each case as a cmap table with one (3,1) subtable, all padded to the same length."""
    raw = [(name, struct.pack(">HHHHI", 0, 1, 3, 1, 12) + subtable(segments, glyphs), code_points)
           for name, segments, glyphs, code_points in cases()]
    length = max(len(data) for _, data, _ in raw)
    return [(name, data + bytes(length - len(data)), code_points) for name, data, code_points in raw]


def build(data):
    path = build_font(FONT, [0x41])
    font = TTFont(path)
    table = DefaultTable("cmap")
    table.data = data
    font["cmap"] = table
    font.save(path)
    return path


def cmap_table(data):
    """Gives the start and length of the cmap table in the font file."""
    for i in range(struct.unpack_from(">H", data, 4)[0]):
        tag, _, start, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        if tag == b"cmap":
            return start, length
    raise ValueError("no cmap table")


def glyphs(font_data, code_points):
    font = hb.Font(hb.Face(font_data))
    return [font.get_nominal_glyph(c) or 0 for c in code_points]


def unicodes(font_data):
    """Gives the code points that hb_face_collect_unicodes lists for the font, in order."""
    return sorted(hb.Face(font_data).unicodes)


def main():
    rows = tables()
    path = build(rows[0][1])
    with open(path, "rb") as file:
        data = file.read()
    start, length = cmap_table(data)
    reference = []
    for name, cmap, code_points in rows:
        assert len(cmap) == length
        font_data = data[:start] + cmap + data[start + length:]
        reference.append({"case": name, "cmap": cmap.hex(), "codePoints": code_points,
                          "glyphs": glyphs(font_data, code_points),
                          "unicodes": unicodes(font_data)})
    write_reference(REFERENCE, reference)


if __name__ == "__main__":
    main()
