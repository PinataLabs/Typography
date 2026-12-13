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

The font has a glyph for the space, x, A to E, G, U+FE00, and the glyphs altA, altB, altD and altG. F, U+FE01, U+FE02
and U+E0100 have no glyph. The format 14 subtable has these records:

* U+FE00: the default ranges A to C and E, and the non-default mapping D to altD.
* U+FE01: the default range B, and the non-default mappings A to altA and B to altB. B is in both, so it is default.
* U+E0100: the non-default mapping G to altG.

The reference holds each text and the glyph ID, cluster (an index of UTF-16 code units) and advance of each glyph, as
HarfBuzz gives them. VariationSequenceTests reads it. The output is deterministic for one HarfBuzz version. The
reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables import _c_m_a_p

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

FONT = "VariationSequences.ttf"
REFERENCE = os.path.join(FONTS, "VariationSequences.harfbuzz.json")

A, B, C, D, E, F, G = (ord(c) for c in "ABCDEFG")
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
    "A\uFE02",
    "G\U000E0100",
    "xA\uFE00B\uFE00C\uFE00D\uFE00F\uFE00x",
    "xC\uFE01G\U000E0100x",
]


def build():
    path = build_font(FONT, [0x20, ord("x"), A, B, C, D, E, G, VS1], extra_glyphs=["altA", "altB", "altD", "altG"])
    font = TTFont(path)
    alt_a, alt_b, alt_d, alt_g = font.getGlyphOrder()[-4:]
    uvs = _c_m_a_p.CmapSubtable.newSubtable(14)
    uvs.platformID, uvs.platEncID, uvs.language = 0, 5, 0xFF
    uvs.cmap = {}
    uvs.uvsDict = {
        VS1: [(A, None), (B, None), (C, None), (E, None), (D, alt_d)],
        VS2: [(B, None), (A, alt_a), (B, alt_b)],
        VS17: [(G, alt_g)],
    }
    font["cmap"].tables.append(uvs)
    font.save(path)
    return load_font(path)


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


if __name__ == "__main__":
    main()
