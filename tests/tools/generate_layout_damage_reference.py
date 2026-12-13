#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes LayoutDamage.harfbuzz.json, whether HarfBuzz keeps the GSUB or GPOS table of a font when one field of it is
damaged, and how HarfBuzz positions a text with the damaged font.

Usage (from the repository root, fontTools and uharfbuzz):

    python tests/tools/generate_layout_damage_reference.py

HarfBuzz 15.0.0 sanitizes GSUB and GPOS each as a whole (issue #273). When the header, a list, a lookup or a subtable
does not fit within the table, HarfBuzz drops the whole table, as it does GDEF (issue #326). It neuters no offset and
drops no single lookup or subtable. A lookup of a type, or a subtable, Coverage or ClassDef of a format, that HarfBuzz
does not know passes, and an unknown Coverage or ClassDef, like a null offset to one, covers no glyph. HarfBuzz knows
Coverage and ClassDef formats 3 and 4, the forms of formats 1 and 2 with 3-byte glyph IDs and counts (issue #336).
The cases of the shaping suite of HarfBuzz that #273 names are of this kind: context-matching.tests lines 9 to 12 have
a Sequence of a MultipleSubst, and harfbust.tests a Ligature, whose count runs past the end of GSUB.

Each row patches the GSUB or GPOS table of a test font: it writes big-endian values at positions from the start of the
table. The row names the font, the table, the case, the patches as [position, size in bytes, value], whether HarfBuzz
keeps the table, and the glyphs HarfBuzz shapes the text of the row to, as [glyph ID, x advance, x offset, y offset] in
font units. LayoutDamageTests applies each patch to the font and checks that the library keeps or drops the table, and
positions the text, in the same way.

GsubTestFont1.ttf has a GSUB table whose second lookup is a MultipleSubst, fifth a LigatureSubst and eleventh a
ChainContextSubst of format 3, and a GPOS table whose lookup is a PairPos with two subtables. GposLookupType3Format1.ttf to GposLookupType6Format1.ttf have a GPOS
table whose lookup is a CursivePos, MarkBasePos, MarkLigPos and MarkMarkPos. HarfBuzz checks the Device tables of a
ValueRecord, the anchors of a CursivePos, and the base, ligature and mark2 anchors of the other three only when it
applies the lookup. So such a Device table or anchor that does not fit keeps the table, and HarfBuzz attaches no glyph
by that anchor. A mark anchor that does not fit drops the table.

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
MARK_FONT = "GposLookupType4Format1.ttf"
LIGATURE_MARK_FONT = "GposLookupType5Format1.ttf"
MARK_MARK_FONT = "GposLookupType6Format1.ttf"
TEXTS = {FONT: " Tffi Aa", CURSIVE_FONT: "\u0012\u0012", MARK_FONT: "\u0012\u0013", LIGATURE_MARK_FONT: "\u0012\u0013",
         MARK_MARK_FONT: "\u0012\u0013"}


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


def shape(data, text):
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(hb.Font(hb.Face(data)), buffer)
    return [[info.codepoint, position.x_advance, position.x_offset, position.y_offset]
            for info, position in zip(buffer.glyph_infos, buffer.glyph_positions)]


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
        ("null coverage", [[first_subtable + 2, 2, 0]]),
        ("coverage of an unknown format", [[coverage, 2, 99]]),
        ("coverage of format 3 with a count past the table", [[coverage, 2, 3], [coverage + 2, 2, 0xFFFF]]),
        ("coverage of format 4 with a count past the table", [[coverage, 2, 4], [coverage + 2, 2, 0xFFFF]]),
    ]


def gsub_cases(table, length):
    multiple = subtable(table, lookup(table, 1))
    sequence = multiple + u16(table, multiple + 6)
    ligatures = subtable(table, lookup(table, 4))
    ligature_set = ligatures + u16(table, ligatures + 6)
    ligature = ligature_set + u16(table, ligature_set + 2)
    chain = subtable(table, lookup(table, 10))
    chain_input = chain + 4 + 2 * u16(table, chain + 2)
    return common_cases(table, length) + [
        ("MultipleSubst sequence count past the table", [[multiple + 4, 2, 0xFFFF]]),
        ("MultipleSubst sequence past the table", [[multiple + 6, 2, length - multiple]]),
        ("MultipleSubst glyph count past the table", [[sequence, 2, 0xFFFF]]),
        ("LigatureSubst ligature count past the table", [[ligature_set, 2, 0xFFFF]]),
        ("LigatureSubst component count past the table", [[ligature + 2, 2, 0xFFFF]]),
        ("ChainContextSubst format 3 null input coverage", [[chain_input + 2, 2, 0]]),
    ]


def u24(position, value):
    """Patches that write a 3-byte value, as two overlapping 2-byte writes."""
    return [[position, 2, value >> 16], [position + 1, 2, value & 0xFFFF]]


def gpos_cases(table, length):
    pairs = subtable(table, lookup(table, 0))
    pair_set = pairs + u16(table, pairs + 10)
    second = subtable(table, lookup(table, 0), 1)
    class_def = second + u16(table, second + 8)
    coverage = pairs + u16(table, pairs + 2)
    glyph = u16(table, coverage + 4)
    return common_cases(table, length) + [
        ("PairPos pair set count past the table", [[pairs + 8, 2, 0xFFFF]]),
        ("second PairPos subtable past the table", [[lookup(table, 0) + 8, 2, length - lookup(table, 0)]]),
        ("second PairPos class count past the table", [[second + 12, 2, 0xFFFF]]),
        ("ClassDef of an unknown format", [[class_def, 2, 99]]),
        ("ClassDef of format 3 with a count past the table",
         [[class_def, 2, 3], [class_def + 2, 2, 0xFFFF], [class_def + 4, 2, 0xFFFF], [class_def + 6, 2, 0xFFFF]]),
        ("ClassDef of format 4 with a count past the table", [[class_def, 2, 4], [class_def + 2, 2, 0xFFFF]]),
        ("coverage of format 3", [[coverage, 2, 3]] + u24(coverage + 2, 1) + u24(coverage + 5, glyph)),
        ("coverage of format 4",
         [[coverage, 2, 4]] + u24(coverage + 2, 1) + u24(coverage + 5, glyph) + u24(coverage + 8, glyph)
         + u24(coverage + 11, 0)),
        ("ClassDef of format 3",
         [[class_def, 2, 3]] + u24(class_def + 2, glyph) + u24(class_def + 5, 1) + u24(class_def + 8, 1)),
        ("ClassDef of format 4",
         [[class_def, 2, 4]] + u24(class_def + 2, 1) + u24(class_def + 5, glyph) + u24(class_def + 8, glyph)
         + [[class_def + 11, 2, 1]]),
        ("PairPos device past the table",
         [[pairs + 4, 2, 0x0040], [pairs + 8, 2, 1], [pair_set, 2, 1], [pair_set + 4, 2, length - pair_set]]),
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


def mark_cases(table, length):
    marks = subtable(table, lookup(table, 0))
    mark_array = marks + u16(table, marks + 8)
    base_array = marks + u16(table, marks + 10)
    mark_anchor = mark_array + u16(table, mark_array + 4)
    return [
        ("MarkBasePos mark anchor past the table", [[mark_array + 4, 2, length - mark_array]]),
        ("MarkBasePos base anchor past the table", [[base_array + 2, 2, length - base_array]]),
        ("MarkBasePos mark anchor of format 3 past the table", [[mark_anchor, 2, 3]]),
    ]


def ligature_mark_cases(table, length):
    marks = subtable(table, lookup(table, 0))
    ligature_array = marks + u16(table, marks + 10)
    attach = ligature_array + u16(table, ligature_array + 2)
    return [("MarkLigPos ligature anchor past the table", [[attach + 2, 2, length - attach]])]


def mark_mark_cases(table, length):
    marks = subtable(table, lookup(table, 0))
    mark2_array = marks + u16(table, marks + 10)
    return [("MarkMarkPos mark2 anchor past the table", [[mark2_array + 2, 2, length - mark2_array]])]


def main():
    rows = []
    for font_name, tag, cases in [(FONT, "GSUB", gsub_cases), (FONT, "GPOS", gpos_cases),
                                  (CURSIVE_FONT, "GPOS", cursive_cases), (MARK_FONT, "GPOS", mark_cases),
                                  (LIGATURE_MARK_FONT, "GPOS", ligature_mark_cases),
                                  (MARK_MARK_FONT, "GPOS", mark_mark_cases)]:
        path = os.path.join(FONTS, font_name)
        with open(path, "rb") as file:
            data = file.read()
        record = TTFont(path, lazy=True).reader.tables[tag]
        table = data[record.offset:record.offset + record.length]
        for case, patches in cases(table, record.length):
            patched = apply(data, record.offset, patches)
            rows.append({"font": font_name, "table": tag, "case": case, "patches": patches,
                         "kept": bool(kept(patched, tag)), "text": TEXTS[font_name],
                         "glyphs": shape(patched, TEXTS[font_name])})
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
