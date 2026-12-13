#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds CMapDamage.ttf and writes CMapDamage.harfbuzz.json, the glyphs that HarfBuzz gives for TEXT when one field of
the cmap table is damaged (issue #343).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_cmap_damage_reference.py

HarfBuzz 15.0.0 sanitizes the cmap table as a whole and neuters no offset. So when the header, the encoding records, or
any subtable that a record points to does not fit within the table, HarfBuzz drops the whole table and no character
has a glyph. This holds for a subtable of any rank, also for one that HarfBuzz never reads for mapping. The sanitize of
each format checks:

* the header: a version of 0, and the encoding records within the table;
* every subtable: its format field within the table. A record with an offset of 0 is null: HarfBuzz skips it, as if
  the font did not have it;
* format 0: the header and all 256 glyph IDs, whatever the length field says;
* format 4: the header and the four arrays of segCountX2 / 2 entries, and 2 bytes for each odd segCountX2. The length
  field is not checked: the glyph ID array runs to the end of the cmap table;
* formats 6 and 10: the header and the glyph ID array; formats 12 and 13: the header and the groups;
* format 14: the header, the selector records and each default and non-default UVS table (issue #341);
* other formats, such as 2 and 8, which HarfBuzz does not read: only the format field.

The cmap table of the font is written byte by byte. It maps A to glyph 1 and B to glyph 2 in a (3,1) subtable of format
4, which HarfBuzz reads. Each other subtable maps A to 2 and B to 1, at a record that ranks below (3,1) or that HarfBuzz
does not read: (0,0) format 6, (0,1) format 10, (0,2) format 12, (0,3) format 13 (which maps A and B to 2), (0,5)
format 14, (1,0) format 0, (3,2) format 2 and (3,3) format 8. The format 8 subtable is only its header.

Each row names the case, the patches to the cmap table as [position, size in bytes, value] that write big-endian
values at positions from the start of the table, and the glyph IDs that HarfBuzz gives for TEXT.
CMapDamageTests reads it. The output is deterministic for one HarfBuzz version. The reference records the version that
wrote it.
"""

import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables.DefaultTable import DefaultTable

from harfbuzz_reference import FONTS, build_font, write_reference

FONT = "CMapDamage.ttf"
REFERENCE = os.path.join(FONTS, "CMapDamage.harfbuzz.json")
TEXT = "AB"

A, B = 0x41, 0x42


def format0():
    glyphs = bytearray(256)
    glyphs[A], glyphs[B] = 2, 1
    return struct.pack(">HHH", 0, 262, 0) + bytes(glyphs)


def format2():
    # One subheader for the high byte 0, which maps the low bytes A and B.
    keys = bytes(512)
    sub_header = struct.pack(">HHhH", A, 2, 0, 2)
    return struct.pack(">HHH", 2, 6 + 512 + 8 + 4, 0) + keys + sub_header + struct.pack(">HH", 2, 1)


def format4():
    # Segment A to B through the glyph ID array, then the 0xFFFF segment.
    seg_count = 2
    return (struct.pack(">HHHHHHH", 4, 16 + 8 * seg_count + 4, 0, 2 * seg_count, 4, 1, 0)
            + struct.pack(">HH", B, 0xFFFF) + bytes(2) + struct.pack(">HH", A, 0xFFFF)
            + struct.pack(">hh", 0, 1) + struct.pack(">HH", 4, 0) + struct.pack(">HH", 1, 2))


def format6():
    return struct.pack(">HHHHH", 6, 14, 0, A, 2) + struct.pack(">HH", 2, 1)


def format8():
    return struct.pack(">HHII", 8, 0, 8208 + 4, 0)


def format10():
    return struct.pack(">HHIIII", 10, 0, 24, 0, A, 2) + struct.pack(">HH", 2, 1)


def format12():
    return struct.pack(">HHIII", 12, 0, 40, 0, 2) + struct.pack(">III", A, A, 2) + struct.pack(">III", B, B, 1)


def format13():
    return struct.pack(">HHIII", 13, 0, 28, 0, 1) + struct.pack(">III", A, B, 2)


def format14():
    return struct.pack(">HII", 14, 21, 1) + struct.pack(">I", 0xFE00)[1:] + struct.pack(">II", 0, 0)


# (platform, encoding, subtable), sorted as HarfBuzz requires. Format 0 is last, so the table ends in its zero glyphs.
SUBTABLES = [
    (0, 0, format6()),
    (0, 1, format10()),
    (0, 2, format12()),
    (0, 3, format13()),
    (0, 5, format14()),
    (3, 1, format4()),
    (3, 2, format2()),
    (3, 3, format8()),
    (1, 0, format0()),
]
SUBTABLES.sort(key=lambda s: (s[0], s[1]))


def cmap():
    """Gives the cmap table and the offset of the subtable of each (platform, encoding)."""
    header = struct.pack(">HH", 0, len(SUBTABLES))
    offset = 4 + 8 * len(SUBTABLES)
    records, data, offsets = b"", b"", {}
    for platform, encoding, subtable in sorted(SUBTABLES, key=lambda s: s[2][:2] == b"\0\0"):
        offsets[(platform, encoding)] = offset + len(data)
        data += subtable
    for platform, encoding, _ in SUBTABLES:
        records += struct.pack(">HHI", platform, encoding, offsets[(platform, encoding)])
    return header + records + data, offsets


def record(platform, encoding):
    """Gives the position of the offset of the encoding record of (platform, encoding)."""
    index = [(p, e) for p, e, _ in SUBTABLES].index((platform, encoding))
    return 4 + 8 * index + 4


def damage_cases(length, offsets):
    def at(platform, encoding, position):
        return offsets[(platform, encoding)] + position

    return [
        ("intact", []),
        ("version 1", [[0, 2, 1]]),
        ("encoding records past the table", [[2, 2, 0xFFFF]]),
        ("subtable past the table", [[record(3, 3), 4, length]]),
        ("null subtable offset", [[record(3, 1), 4, 0]]),
        ("format 0 past the table", [[record(1, 0), 4, length - 2]]),
        ("format 0 length short", [[record(3, 1), 4, offsets[(1, 0)]], [at(1, 0, 2), 2, 6]]),
        ("format 4 segments past the table", [[at(3, 1, 6), 2, 0xFFFE]]),
        ("format 4 length short", [[at(3, 1, 2), 2, 32]]),
        ("format 4 length past the table", [[at(3, 1, 2), 2, 0xFFFF]]),
        ("format 6 glyphs past the table", [[at(0, 0, 8), 2, 0xFFFF]]),
        ("format 10 glyphs past the table", [[at(0, 1, 16), 4, 0xFFFFFF]]),
        ("format 12 groups past the table", [[at(0, 2, 12), 4, 0xFFFFFF]]),
        ("format 13 groups past the table", [[at(0, 3, 12), 4, 0xFFFFFF]]),
        ("format 14 records past the table", [[at(0, 5, 6), 4, 0xFFFFFF]]),
        ("format 2 and 8 lengths past the table", [[at(3, 2, 2), 2, 0xFFFF], [at(3, 3, 4), 4, 0xFFFFFFFF]]),
    ]


def build():
    data, offsets = cmap()
    path = build_font(FONT, [A, B])
    font = TTFont(path)
    table = DefaultTable("cmap")
    table.data = data
    font["cmap"] = table
    font.save(path)
    return path, offsets


def cmap_table(data):
    """Gives the start and length of the cmap table in the font file."""
    for i in range(struct.unpack_from(">H", data, 4)[0]):
        tag, _, start, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        if tag == b"cmap":
            return start, length
    raise ValueError("no cmap table")


def apply(data, start, patches):
    patched = bytearray(data)
    for position, size, value in patches:
        patched[start + position:start + position + size] = value.to_bytes(size, "big")
    return bytes(patched)


def shape(data):
    buffer = hb.Buffer()
    buffer.add_str(TEXT)
    buffer.guess_segment_properties()
    hb.shape(hb.Font(hb.Face(data)), buffer)
    return [info.codepoint for info in buffer.glyph_infos]


def main():
    path, offsets = build()
    with open(path, "rb") as file:
        data = file.read()
    start, length = cmap_table(data)
    rows = [{"case": name, "patches": patches, "glyphs": shape(apply(data, start, patches))}
            for name, patches in damage_cases(length, offsets)]
    write_reference(REFERENCE, rows, text=TEXT)


if __name__ == "__main__":
    main()
