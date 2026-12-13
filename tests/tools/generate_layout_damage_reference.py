#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes LayoutDamage.harfbuzz.json, whether HarfBuzz keeps the GSUB or GPOS table of a font when one field of it is
damaged.

Usage (from the repository root, fontTools and uharfbuzz):

    python tests/tools/generate_layout_damage_reference.py

HarfBuzz 15.0.0 sanitizes GSUB and GPOS each as a whole (issue #273). When the header, a list, a lookup or a subtable
does not fit within the table, HarfBuzz drops the whole table, as it does GDEF (issue #326). It neuters no offset and
drops no single lookup or subtable. A lookup of a type, or a subtable of a format, that HarfBuzz does not know passes.
The cases of the shaping suite of HarfBuzz that #273 names are of this kind: context-matching.tests lines 9 to 12 have
a Sequence of a MultipleSubst, and harfbust.tests a Ligature, whose count runs past the end of GSUB.

Each row patches the GSUB or GPOS table of a test font: it writes big-endian values at positions from the start of the
table. The row names the font, the table, the case, the patches as [position, size in bytes, value], and whether
HarfBuzz keeps the table. LayoutDamageTests applies each patch to the font and checks that the library keeps or drops
the table in the same way.

GsubTestFont1.ttf has a GSUB table whose second lookup is a MultipleSubst and fifth a LigatureSubst, and a GPOS table
whose lookup is a PairPos with two subtables. GposLookupType3Format1.ttf has a GPOS table whose lookup is a CursivePos.
HarfBuzz checks the anchors of a CursivePos only when it applies the lookup, so an anchor that does not fit keeps the
table, and HarfBuzz attaches no glyph by that anchor.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os
import struct

from harfbuzz_reference import FONTS, write_reference

import uharfbuzz as hb
from fontTools.ttLib import TTFont

REFERENCE = os.path.join(FONTS, "LayoutDamage.harfbuzz.json")

FONT = "GsubTestFont1.ttf"
CURSIVE_FONT = "GposLookupType3Format1.ttf"


def u16(table, position):
    return struct.unpack_from(">H", table, position)[0]


def apply(data, start, patches):
    patched = bytearray(data)
    for position, size, value in patches:
        patched[start + position:start + position + size] = value.to_bytes(size, "big")
    return bytes(patched)


def kept(data, tag):
    face = hb.Face(data)
    return face.has_layout_substitution if tag == "GSUB" else face.has_layout_positioning


def lookup(table, index):
    lookups = u16(table, 8)
    return lookups + u16(table, lookups + 2 + 2 * index)


def subtable(table, lookup_position, index=0):
    return lookup_position + u16(table, lookup_position + 6 + 2 * index)


def common_cases(table, length):
    lookups = u16(table, 8)
    first = lookup(table, 0)
    first_subtable = subtable(table, first)
    coverage = first_subtable + u16(table, first_subtable + 2)
    return [
        ("intact", []),
        ("ScriptList past the table", [[4, 2, length]]),
        ("FeatureList past the table", [[6, 2, length]]),
        ("LookupList past the table", [[8, 2, length]]),
        ("lookup count past the table", [[lookups, 2, 0xFFFF]]),
        ("lookup past the table", [[lookups + 2, 2, length - lookups]]),
        ("lookup of an unknown type", [[first, 2, 99]]),
        ("subtable count past the table", [[first + 4, 2, 0xFFFF]]),
        ("subtable past the table", [[first + 6, 2, length - first]]),
        ("subtable of an unknown format", [[first_subtable, 2, 99]]),
        ("coverage past the table", [[first_subtable + 2, 2, length - first_subtable]]),
        ("coverage count past the table", [[coverage + 2, 2, 0xFFFF]]),
    ]


def gsub_cases(table, length):
    multiple = subtable(table, lookup(table, 1))
    sequence = multiple + u16(table, multiple + 6)
    ligatures = subtable(table, lookup(table, 4))
    ligature_set = ligatures + u16(table, ligatures + 6)
    ligature = ligature_set + u16(table, ligature_set + 2)
    return common_cases(table, length) + [
        ("MultipleSubst sequence count past the table", [[multiple + 4, 2, 0xFFFF]]),
        ("MultipleSubst sequence past the table", [[multiple + 6, 2, length - multiple]]),
        ("MultipleSubst glyph count past the table", [[sequence, 2, 0xFFFF]]),
        ("LigatureSubst ligature count past the table", [[ligature_set, 2, 0xFFFF]]),
        ("LigatureSubst component count past the table", [[ligature + 2, 2, 0xFFFF]]),
    ]


def gpos_cases(table, length):
    pairs = subtable(table, lookup(table, 0))
    second = subtable(table, lookup(table, 0), 1)
    return common_cases(table, length) + [
        ("PairPos pair set count past the table", [[pairs + 8, 2, 0xFFFF]]),
        ("second PairPos subtable past the table", [[lookup(table, 0) + 8, 2, length - lookup(table, 0)]]),
        ("second PairPos class count past the table", [[second + 12, 2, 0xFFFF]]),
    ]


def cursive_cases(table, length):
    cursive = subtable(table, lookup(table, 0))
    record = cursive + 6
    return [
        ("CursivePos entry anchor past the table", [[record, 2, length - cursive]]),
        ("CursivePos exit anchor past the table", [[record + 2, 2, length - cursive]]),
        ("CursivePos entry anchor of an unknown format", [[cursive + u16(table, record), 2, 99]]),
        ("CursivePos record count past the table", [[cursive + 4, 2, 0xFFFF]]),
    ]


def main():
    rows = []
    for font_name, tag, cases in [(FONT, "GSUB", gsub_cases), (FONT, "GPOS", gpos_cases),
                                  (CURSIVE_FONT, "GPOS", cursive_cases)]:
        path = os.path.join(FONTS, font_name)
        with open(path, "rb") as file:
            data = file.read()
        record = TTFont(path, lazy=True).reader.tables[tag]
        table = data[record.offset:record.offset + record.length]
        for case, patches in cases(table, record.length):
            rows.append({"font": font_name, "table": tag, "case": case, "patches": patches,
                         "kept": bool(kept(apply(data, record.offset, patches), tag))})
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
