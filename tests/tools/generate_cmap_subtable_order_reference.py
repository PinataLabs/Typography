#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds the CMapSubTableOrder*.ttf fonts and writes CMapSubTableOrder.harfbuzz.json, which cmap subtable HarfBuzz
reads when a font has more than one.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_cmap_subtable_order_reference.py

HarfBuzz 15.0.0 reads one subtable of the cmap table, the first of these that the font has, and none of the others:
(3,0), (3,10), (0,6), (0,4), (3,1), (0,3), (0,2), (0,1), (0,0), then Macintosh (1,0). The order of the records in the
font does not matter, and a subtable of format 13 ranks as one of format 12 does. A character that the subtable it
reads does not map gives .notdef, even when another subtable maps it. For a (3,0) symbol subtable, HarfBuzz looks a
code point of U+0000 to U+00FF that the subtable does not map up again at U+F000 plus the code point. Each font has the
glyphs of A and B, a glyph for a last resort and one or two subtables.

Each font name has the prefix CMapSubTableOrder. The subtables of each font:

* Format13Over4: (3,1) of format 4 with A and B, and (3,10) of format 13 that maps U+0020 to U+007E to the last resort
  glyph. The records of a font are sorted, so (3,10) comes after (3,1), and a reader that takes the subtables in the
  order of the font reads the real glyphs.
* Format13Over4Unicode: the same with the format 13 subtable at (0,6).
* Format13Over12: (0,4) of format 12 with A and B, and (3,10) of format 13.
* Format12Over13Unicode: (3,10) of format 12 with A and B, and (0,6) of format 13.
* Unicode4Over31: (0,4) of format 12 that maps A to A, and (3,1) that maps A to B.
* Windows10OverUnicode6: (0,6) of format 12 that maps A to B, and (3,10) that maps A to A.
* Windows31OverUnicode3: (0,3) of format 4 that maps A to B, and (3,1) that maps A to A.
* PreferredLacksCharacter: (3,10) of format 13 that maps only A to the last resort glyph, and (3,1) of format 4 with A
  and B. B is .notdef.
* SymbolOverMac: (3,0) of format 4 that maps U+F041 to A, U+F042 to B and U+0042 to the last resort glyph, and (1,0) of
  format 0 that maps A to B, B to A and C to the last resort glyph. A is found at U+F041, B directly, and C is .notdef.
* MacRomanOnly: (1,0) of format 0 that maps the Mac Roman bytes 0x41 to A, 0x8E to B and 0xDB to the last resort glyph.
  A Mac Roman subtable is indexed by Mac Roman, so é (U+00E9) is looked up at 0x8E and € (U+20AC) at 0xDB.
* SymbolOnly: (3,0) of format 4 that maps U+F041 to A, U+F042 to B and U+F141 to the last resort glyph. U+0141 is
  above U+00FF, so it is not looked up again and is .notdef.
* Format2Only and Format8Only: (3,1) of format 2 and (3,10) of format 8 with A and B. HarfBuzz reads neither format
  (issue #334), so every character is .notdef.
* Format2OverMac: (0,3) of format 2 and (1,0) of format 0, both with A and B. HarfBuzz reads the (0,3) subtable, whose
  format it does not know, and not the Macintosh one, so A and B are .notdef.
* Format8Over4: (3,10) of format 8 and (3,1) of format 4, both with A and B. A and B are .notdef.

The reference holds the font, each text and the glyph ID and place of each glyph, as HarfBuzz gives them.
CMapSubTableOrderTests reads it. The output is deterministic for one HarfBuzz version. The reference records the
version that wrote it.
"""

import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.ttLib import TTFont, newTable
from fontTools.ttLib.tables import _c_m_a_p

from harfbuzz_reference import FONTS, build_font, load_font, shape_line, write_reference

REFERENCE = os.path.join(FONTS, "CMapSubTableOrder.harfbuzz.json")

# The glyph IDs of build_font: .notdef, A, B, then the extra glyph.
A, B, LAST = 1, 2, 3

REAL = {0x41: A, 0x42: B}
LAST_RESORT = {c: LAST for c in range(0x20, 0x7F)}

# Font, then the subtables as (platform, encoding, format, mapping), then the texts.
FONT_SPECS = [
    ("CMapSubTableOrderFormat13Over4.ttf", [(3, 1, 4, REAL), (3, 10, 13, LAST_RESORT)], ["A", "B", "C", "AB"]),
    ("CMapSubTableOrderFormat13Over4Unicode.ttf", [(0, 6, 13, LAST_RESORT), (3, 1, 4, REAL)], ["A", "B", "C", "AB"]),
    ("CMapSubTableOrderFormat13Over12.ttf", [(0, 4, 12, REAL), (3, 10, 13, LAST_RESORT)], ["A", "B", "C", "AB"]),
    ("CMapSubTableOrderUnicode4Over31.ttf", [(0, 4, 12, {0x41: A}), (3, 1, 4, {0x41: B})], ["A"]),
    ("CMapSubTableOrderWindows10OverUnicode6.ttf", [(0, 6, 12, {0x41: B}), (3, 10, 12, {0x41: A})], ["A"]),
    ("CMapSubTableOrderWindows31OverUnicode3.ttf", [(0, 3, 4, {0x41: B}), (3, 1, 4, {0x41: A})], ["A"]),
    ("CMapSubTableOrderFormat12Over13Unicode.ttf", [(3, 10, 12, REAL), (0, 6, 13, LAST_RESORT)], ["A", "B", "AB"]),
    ("CMapSubTableOrderPreferredLacksCharacter.ttf", [(3, 10, 13, {0x41: LAST}), (3, 1, 4, REAL)], ["A", "B", "AB"]),
    ("CMapSubTableOrderSymbolOverMac.ttf",
     [(3, 0, 4, {0xF041: A, 0xF042: B, 0x42: LAST}), (1, 0, 0, {0x41: B, 0x42: A, 0x43: LAST})],
     ["A", "B", "C", "ABC", ""]),
    ("CMapSubTableOrderMacRomanOnly.ttf", [(1, 0, 0, {0x41: A, 0x8E: B, 0xDB: LAST})], ["A", "é", "€", "A é€"]),
    ("CMapSubTableOrderSymbolOnly.ttf", [(3, 0, 4, {0xF041: A, 0xF042: B, 0xF141: LAST})], ["AB", "", "Ł"]),
    ("CMapSubTableOrderFormat2Only.ttf", [(3, 1, 2, REAL)], ["AB"]),
    ("CMapSubTableOrderFormat8Only.ttf", [(3, 10, 8, REAL)], ["AB"]),
    ("CMapSubTableOrderFormat2OverMac.ttf", [(0, 3, 2, REAL), (1, 0, 0, REAL)], ["AB"]),
    ("CMapSubTableOrderFormat8Over4.ttf", [(3, 10, 8, REAL), (3, 1, 4, REAL)], ["AB"]),
]


def format8(mapping):
    """A format 8 subtable, which fontTools does not write: no 32-bit halves and one group for each code point."""
    groups = b"".join(struct.pack(">III", c, c, g) for c, g in sorted(mapping.items()))
    body = bytes(8192) + struct.pack(">I", len(mapping)) + groups
    return struct.pack(">HHII", 8, 0, 12 + len(body), 0) + body


def build(file_name, subtables):
    path = build_font(file_name, [0x41, 0x42], extra_glyphs=["last"])
    font = TTFont(path)
    cmap = newTable("cmap")
    cmap.tableVersion = 0
    cmap.tables = []
    names = font.getGlyphOrder()
    for platform, encoding, table_format, mapping in subtables:
        if table_format == 8:
            table = _c_m_a_p.cmap_format_unknown(8)
            table.data = format8(mapping)
        else:
            table = _c_m_a_p.CmapSubtable.newSubtable(table_format)
            table.language = 0
            table.cmap = {code_point: names[glyph] for code_point, glyph in mapping.items()}
        table.platformID, table.platEncID = platform, encoding
        cmap.tables.append(table)
    font["cmap"] = cmap
    font.save(path)
    return load_font(path)


def main():
    rows = []
    for file_name, subtables, texts in FONT_SPECS:
        hb_font = build(file_name, subtables)
        rows.extend([file_name, text, shape_line(hb_font, text)[0]] for text in texts)
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
