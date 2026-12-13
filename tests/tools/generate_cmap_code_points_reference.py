#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds CMapCodePoints.ttf and writes CMapCodePoints.harfbuzz.json, the code points that HarfBuzz lists for a face
through cmap subtables built by hand (issue #348).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_cmap_code_points_reference.py

hb_face_collect_unicodes lists the code points of the one subtable that HarfBuzz 15.0.0 reads, as that subtable has
them, and nothing else. A Macintosh (1,0) subtable lists its Mac Roman codes, not the Unicode code points they stand
for. A (3,0) symbol subtable lists its own code points, not the U+0000 to U+00FF that HarfBuzz looks up again at U+F000
plus the code point.

Each case is a cmap table, padded with zeros to the length of the longest case, so that every case fits the cmap table
of the font. The font has 10 glyphs. Each row names the case, gives the cmap table in hex and the code points that
HarfBuzz lists for the face. CMapCodePointsTests writes each table over the cmap table of the font and reads it. The
output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables.DefaultTable import DefaultTable

from harfbuzz_reference import FONTS, build_font, write_reference

FONT = "CMapCodePoints.ttf"
REFERENCE = os.path.join(FONTS, "CMapCodePoints.harfbuzz.json")

# Nine code points and .notdef give the font 10 glyphs.
CODE_POINTS = list(range(0x41, 0x4A))


def cmap(*subtables):
    """Gives a cmap table of subtables (platform, encoding, data), each with a record of its own."""
    offset = 4 + 8 * len(subtables)
    records = struct.pack(">HH", 0, len(subtables))
    data = b""
    for platform, encoding, subtable in subtables:
        records += struct.pack(">HHI", platform, encoding, offset + len(data))
        data += subtable
    return records + data


def format0(mapping):
    """Gives a format 0 subtable that maps each byte of mapping to its glyph."""
    return struct.pack(">HHH", 0, 262, 0) + bytes(mapping.get(b, 0) for b in range(256))


def format4(segments):
    """Gives a format 4 subtable of segments (start, end, idDelta), with idRangeOffset 0 and a last 0xFFFF segment."""
    segments = segments + [(0xFFFF, 0xFFFF, 1)]
    seg_count = len(segments)
    data = struct.pack(">HHHHHHH", 4, 16 + 8 * seg_count, 0, 2 * seg_count, 0, 0, 0)
    data += b"".join(struct.pack(">H", s[1]) for s in segments) + bytes(2)
    data += b"".join(struct.pack(">H", s[0]) for s in segments)
    data += b"".join(struct.pack(">H", s[2] & 0xFFFF) for s in segments)
    return data + bytes(2 * seg_count)


def cases():
    return [
        ("Mac Roman", cmap((1, 0, format0({0x41: 1, 0x8E: 2, 0xDB: 3, 0xF0: 200})))),
        ("symbol", cmap((3, 0, format4([(0x41, 0x41, 3 - 0x41), (0xF041, 0xF042, 1 - 0xF041),
                                         (0xF141, 0xF141, 4 - 0xF141)])))),
    ]


def build(data):
    path = build_font(FONT, CODE_POINTS)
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


def main():
    raw = cases()
    length = max(len(data) for _, data in raw)
    rows = [(name, data + bytes(length - len(data))) for name, data in raw]
    path = build(rows[0][1])
    with open(path, "rb") as file:
        data = file.read()
    start, table_length = cmap_table(data)
    assert hb.Face(data).glyph_count == len(CODE_POINTS) + 1
    reference = []
    for name, table in rows:
        assert len(table) == table_length
        font_data = data[:start] + table + data[start + table_length:]
        reference.append({"case": name, "cmap": table.hex(), "unicodes": sorted(hb.Face(font_data).unicodes)})
    write_reference(REFERENCE, reference)


if __name__ == "__main__":
    main()
