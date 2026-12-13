#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds VariationSequences.ttf and writes VariationSequences.harfbuzz.json, the glyphs that HarfBuzz gives for a
character and the variation selector after it, which the format 14 subtable of the cmap table maps (issue #337).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_variation_sequence_reference.py

HarfBuzz 15.0.0 looks a pair up in the record of its selector: first in the default ranges, which give the glyph of the
character, then in the non-default mappings, which give a glyph of their own. A range holds its start and the
additionalCount code points after it, so a range with an additionalCount of 0 holds one code point. When the selector
has no record, or its record lists neither, the pair is not found. The selector then stays as a glyph of its own, which
HarfBuzz hides as a default ignorable: it gives it the glyph of the space and no advance.

The font has a glyph for the space, x, A to E, G, the Hangul syllable U+B098, U+FE00, and the glyphs altA, altB, altD
and altG. F, the Hangul syllable U+AC00, its jamo, U+FE01, U+FE02 and U+E0100 have no glyph. The format 14 subtable has
these records:

* U+FE00: the default ranges A to C and E, and the non-default mappings D to altD and U+B098 to altA. The Hangul
  shaper shapes the syllables before HarfBuzz looks the sequences up.
* U+FE01: the default ranges B and F, and the non-default mappings A to altA and B to altB. B is in both, so it is
  default. F is in a default range but has no glyph, so the pair is not found and the selector stays.
* U+E0100: the non-default mappings F to altD, G to altG and U+AC00 to altB. F and U+AC00 have no glyph of their own,
  which a non-default mapping does not need (issue #340).

The reference holds each text and the glyph ID, cluster (an index of UTF-16 code units) and advance of each glyph, as
HarfBuzz gives them. VariationSequenceTests reads it. The output is deterministic for one HarfBuzz version. The
reference records the version that wrote it.

It also writes VariationSequenceDamage.harfbuzz.json, how HarfBuzz shapes DAMAGE_TEXT when one field of the format 14
subtable is damaged (issue #341). Each row names the case, the patches to the cmap table as [position, size in bytes,
value] that write big-endian values at positions from the start of the table, and the glyphs as above. HarfBuzz
15.0.0 neuters no offset: when the record array, or a default or non-default UVS table, does not fit within cmap, the
whole cmap table fails to sanitize and HarfBuzz drops it, so no character has a glyph. HarfBuzz binary-searches the records by selector and the ranges and mappings by code point, in the order of the file, so the
search decides which of two equal entries wins, and an entry out of order can be missed.
"""

import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables import _c_m_a_p

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

FONT = "VariationSequences.ttf"
REFERENCE = os.path.join(FONTS, "VariationSequences.harfbuzz.json")
DAMAGE_REFERENCE = os.path.join(FONTS, "VariationSequenceDamage.harfbuzz.json")

A, B, C, D, E, F, G = (ord(c) for c in "ABCDEFG")
GA, NA = 0xAC00, 0xB098
VS1, VS2, VS17 = 0xFE00, 0xFE01, 0xE0100

TEXTS = [
    "A\uFE00",
    "C\uFE00",
    "E\uFE00",
    "D\uFE00",
    "F\uFE00",
    "A\uFE01",
    "B\uFE01",
    "C\uFE01",
    "F\uFE01",
    "A\uFE02",
    "G\U000E0100",
    "F\U000E0100",
    "\uB098\uFE00",
    "\uAC00\U000E0100",
    "xA\uFE00B\uFE00C\uFE00D\uFE00F\uFE00x",
    "xC\uFE01G\U000E0100x",
]

DAMAGE_TEXT = "xA\uFE00D\uFE00E\uFE00G\uFE00A\uFE01B\uFE01G\U000E0100x"

RECORD_SIZE = 11


def build():
    path = build_font(FONT, [0x20, ord("x"), A, B, C, D, E, G, NA, VS1], extra_glyphs=["altA", "altB", "altD", "altG"])
    font = TTFont(path)
    alt_a, alt_b, alt_d, alt_g = font.getGlyphOrder()[-4:]
    uvs = _c_m_a_p.CmapSubtable.newSubtable(14)
    uvs.platformID, uvs.platEncID, uvs.language = 0, 5, 0xFF
    uvs.cmap = {}
    uvs.uvsDict = {
        VS1: [(A, None), (B, None), (C, None), (E, None), (D, alt_d), (NA, alt_a)],
        VS2: [(B, None), (F, None), (A, alt_a), (B, alt_b)],
        VS17: [(F, alt_d), (G, alt_g), (GA, alt_b)],
    }
    font["cmap"].tables.append(uvs)
    font.save(path)
    return load_font(path)


def cmap_table(data):
    """Gives the start and length of the cmap table in the font file."""
    for i in range(struct.unpack_from(">H", data, 4)[0]):
        tag, _, start, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        if tag == b"cmap":
            return start, length
    raise ValueError("no cmap table")


def damage_cases(cmap):
    """Gives the name and the patches of each case, from the layout of the format 14 subtable in the cmap table."""
    length = len(cmap)
    subtable = next(offset for platform, encoding, offset in
                    (struct.unpack_from(">HHI", cmap, 4 + 8 * i) for i in range(struct.unpack_from(">H", cmap, 2)[0]))
                    if (platform, encoding) == (0, 5))

    def record(index):
        return subtable + 10 + RECORD_SIZE * index

    def uvs(index, field):
        return subtable + struct.unpack_from(">I", cmap, record(index) + 3 + 4 * field)[0]

    # The records are those of U+FE00, U+FE01 and U+E0100, in this order. The non-default UVS table of U+FE01 maps A
    # and then B.
    return [
        ("intact", []),
        ("record count past the table", [[subtable + 6, 4, 0xFFFFFF]]),
        ("default UVS past the table", [[record(0) + 3, 4, length - subtable]]),
        ("non-default UVS past the table", [[record(0) + 7, 4, length - subtable]]),
        ("default UVS count past the table", [[uvs(0, 0), 4, 0xFFFFFF]]),
        ("non-default UVS count past the table", [[uvs(1, 1), 4, 0xFFFFFF]]),
        ("duplicated selector record", [[record(1), 3, VS1]]),
        ("duplicated mapping", [[uvs(1, 1) + 4 + 5, 3, A]]),
        ("unsorted records", [[record(0), 3, VS17], [record(2), 3, VS1]]),
    ]


def apply(data, start, patches):
    patched = bytearray(data)
    for position, size, value in patches:
        patched[start + position:start + position + size] = value.to_bytes(size, "big")
    return bytes(patched)


def shape(font, text):
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(font, buffer)
    utf16 = [0]
    for character in text:
        utf16.append(utf16[-1] + (2 if ord(character) > 0xFFFF else 1))
    return [[info.codepoint, utf16[info.cluster], position.x_advance]
            for info, position in zip(buffer.glyph_infos, buffer.glyph_positions)]


def main():
    font = build()
    write_reference(REFERENCE, [[text, shape(font, text)] for text in TEXTS])

    with open(os.path.join(FONTS, FONT), "rb") as file:
        data = file.read()
    start, length = cmap_table(data)
    rows = []
    for name, patches in damage_cases(data[start:start + length]):
        damaged = hb.Font(hb.Face(apply(data, start, patches)))
        rows.append({"case": name, "patches": patches, "glyphs": shape(damaged, DAMAGE_TEXT)})
    write_reference(DAMAGE_REFERENCE, rows, text=DAMAGE_TEXT)


if __name__ == "__main__":
    main()
