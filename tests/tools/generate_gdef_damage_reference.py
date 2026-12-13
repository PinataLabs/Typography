#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes GdefDamage.harfbuzz.json, whether HarfBuzz keeps the GDEF table of a font when one field of it is damaged.

Usage (from the repository root, fontTools and uharfbuzz):

    python tests/tools/generate_gdef_damage_reference.py

HarfBuzz sanitizes GDEF as a whole (issue #326). When the header or any subtable that it points to does not fit within
the table, HarfBuzz drops the whole table and shapes as if the font had no GDEF. It does not empty the subtable alone.
A subtable of a format that HarfBuzz does not know passes, and so does a null offset.

Each row patches the GDEF table of a test font: it writes big-endian values at positions from the start of GDEF. The
row names the case, the font, the patches as [position, size in bytes, value], and the outcome. The outcome is
"kept" or "dropped", and for a kept table the glyph classes that HarfBuzz gives, as [first glyph, last glyph, class]
runs of the glyphs of a class other than 0. GlyphDefinitionDamageTests applies each patch to the font and checks that
the library keeps or drops GDEF, and gives the same glyph classes.

A case that gives a subtable format 3 or 4, the forms of formats 1 and 2 with 24-bit glyph IDs and counts, writes the
new subtable over the bytes of the old one, two bytes at a time.

The fonts:

* LookupFlags.ttf: GDEF 1.2 with a GlyphClassDef and MarkGlyphSets.
* CaretPositions.ttf: GDEF 1.0 with a GlyphClassDef and a LigCaretList.
* NotoSansMyanmar-Regular.ttf: GDEF 1.2 with a GlyphClassDef, a MarkAttachClassDef and MarkGlyphSets.
* SourceSans3VF-Upright.otf: GDEF 1.3 with a GlyphClassDef, a MarkAttachClassDef and an ItemVariationStore.

A minor version of 4 or more adds five 32-bit offsets after the ItemVariationStore offset, for fonts of more than 65535
glyphs. HarfBuzz sanitizes the subtable of each that is not null, and uses it in place of the subtable of the 16-bit
offset.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os
import struct

from harfbuzz_reference import FONTS, write_reference

import uharfbuzz as hb
from fontTools.ttLib import TTFont

REFERENCE = os.path.join(FONTS, "GdefDamage.harfbuzz.json")

LOOKUP_FLAGS = "LookupFlags.ttf"
CARET_POSITIONS = "CaretPositions.ttf"
MYANMAR = "NotoSansMyanmar/NotoSansMyanmar-Regular.ttf"
SOURCE_SANS = "SourceSans3/SourceSans3VF-Upright.otf"

GLYPH_CLASS_DEF = 4
ATTACH_LIST = 6
LIG_CARET_LIST = 8
MARK_ATTACH_CLASS_DEF = 10
MARK_GLYPH_SETS_DEF = 12
ITEM_VAR_STORE = 14
GLYPH_CLASS_DEF_2 = 18
ATTACH_LIST_2 = 22
LIG_CARET_LIST_2 = 26
MARK_ATTACH_CLASS_DEF_2 = 30
MARK_GLYPH_SETS_DEF_2 = 34


def read_font(name):
    path = os.path.join(FONTS, name)
    with open(path, "rb") as file:
        data = file.read()
    font = TTFont(path, lazy=True)
    record = font.reader.tables["GDEF"]
    return data, record.offset, record.length, font["maxp"].numGlyphs


def u16(gdef, position):
    return struct.unpack_from(">H", gdef, position)[0]


def u32(gdef, position):
    return struct.unpack_from(">I", gdef, position)[0]


def apply(data, start, patches):
    patched = bytearray(data)
    for position, size, value in patches:
        patched[start + position:start + position + size] = value.to_bytes(size, "big")
    return bytes(patched)


def outcome(data, num_glyphs):
    face = hb.Face(data)
    if not face.has_layout_glyph_classes:
        return "dropped", []
    runs = []
    for glyph in range(num_glyphs):
        glyph_class = face.get_layout_glyph_class(glyph).value
        if glyph_class == 0:
            continue
        if runs and runs[-1][1] == glyph - 1 and runs[-1][2] == glyph_class:
            runs[-1][1] = glyph
        else:
            runs.append([glyph, glyph, glyph_class])
    return "kept", runs


def u24(value):
    return value.to_bytes(3, "big")


def table_patches(position, table):
    """The patches that write the bytes of a table at a position, two bytes at a time."""
    return [[position + i, len(table[i:i + 2]), int.from_bytes(table[i:i + 2], "big")] for i in range(0, len(table), 2)]


def class_def_3(start_glyph, classes):
    return struct.pack(">H", 3) + u24(start_glyph) + u24(len(classes)) + b"".join(u24(c) for c in classes)


def class_def_4(ranges):
    return struct.pack(">H", 4) + u24(len(ranges)) + b"".join(u24(first) + u24(last) + struct.pack(">H", c)
                                                             for first, last, c in ranges)


def coverage_3(glyphs):
    return struct.pack(">H", 3) + u24(len(glyphs)) + b"".join(u24(g) for g in glyphs)


def coverage_4(ranges):
    return struct.pack(">H", 4) + u24(len(ranges)) + b"".join(u24(first) + u24(last) + u24(index)
                                                             for first, last, index in ranges)


def wide_cases(subtable, position, table, count_position):
    """A subtable of format 3 or 4 written at a position, and the same with a 24-bit count that runs past the table."""
    patches = table_patches(position, table)
    return [
        (f"{subtable} of format {table[1]}", patches),
        (f"{subtable} of format {table[1]} with a count past the table", patches + [[position + count_position, 3, 0xFFFFFF]]),
    ]


def class_count_position(gdef, class_def):
    """The position of the count of a ClassDef table, which follows startGlyphID in format 1."""
    return class_def + 4 if u16(gdef, class_def) == 1 else class_def + 2


def coverage_count_position(coverage):
    return coverage + 2


def cases_lookup_flags(gdef, length):
    class_def = u16(gdef, GLYPH_CLASS_DEF)
    sets = u16(gdef, MARK_GLYPH_SETS_DEF)
    coverage = sets + u32(gdef, sets + 4)
    zero_1_4 = [[position, 2, 0] for position in range(14, 38, 2)]
    return [
        ("intact", []),
        ("major version 2", [[0, 2, 2]]),
        ("minor version 1", [[2, 2, 1]]),
        ("minor version 3 reads the GlyphClassDef as the ItemVariationStore offset", [[2, 2, 3]]),
        ("minor version 4 reads the GlyphClassDef as the 1.4 offsets", [[2, 2, 4]]),
        ("minor version 4 with null 1.4 offsets", [[2, 2, 4]] + zero_1_4),
        ("minor version 4 with a GlyphClassDef2 past the table", [[2, 2, 4]] + zero_1_4 + [[GLYPH_CLASS_DEF_2, 4, length]]),
        ("minor version 4 with an AttachList2 past the table", [[2, 2, 4]] + zero_1_4 + [[ATTACH_LIST_2, 4, length]]),
        ("minor version 4 with a LigCaretList2 past the table", [[2, 2, 4]] + zero_1_4 + [[LIG_CARET_LIST_2, 4, length]]),
        ("minor version 4 with a MarkAttachClassDef2 past the table", [[2, 2, 4]] + zero_1_4 + [[MARK_ATTACH_CLASS_DEF_2, 4, length]]),
        ("minor version 4 with a MarkGlyphSetsDef2 past the table", [[2, 2, 4]] + zero_1_4 + [[MARK_GLYPH_SETS_DEF_2, 4, length]]),
        ("minor version 4 with a MarkGlyphSetsDef2 of the MarkGlyphSets", [[2, 2, 4]] + zero_1_4 + [[MARK_GLYPH_SETS_DEF_2, 4, sets]]),
        ("GlyphClassDef past the table", [[GLYPH_CLASS_DEF, 2, length]]),
        ("GlyphClassDef count past the table", [[class_count_position(gdef, class_def), 2, 0xFFFF]]),
        ("GlyphClassDef of an unknown format", [[class_def, 2, 9]]),
        ("AttachList past the table", [[ATTACH_LIST, 2, length]]),
        ("AttachList at the last 2 bytes", [[ATTACH_LIST, 2, length - 2]]),
        ("LigCaretList past the table", [[LIG_CARET_LIST, 2, length]]),
        ("LigCaretList at the last 2 bytes", [[LIG_CARET_LIST, 2, length - 2]]),
        ("MarkAttachClassDef past the table", [[MARK_ATTACH_CLASS_DEF, 2, length]]),
        ("MarkGlyphSetsDef past the table", [[MARK_GLYPH_SETS_DEF, 2, length]]),
        ("MarkGlyphSets of an unknown format", [[sets, 2, 2]]),
        ("MarkGlyphSets count past the table", [[sets + 2, 2, 0xFFFF]]),
        ("mark glyph set coverage past the table", [[sets + 4, 4, length]]),
        ("mark glyph set coverage null", [[sets + 4, 4, 0]]),
        ("mark glyph set coverage count past the table", [[coverage_count_position(coverage), 2, 0xFFFF]]),
        ("mark glyph set coverage of an unknown format", [[coverage, 2, 9]]),
        *wide_cases("GlyphClassDef", class_def, class_def_3(5, [1, 2, 3, 3, 1, 0, 2]), 5),
        *wide_cases("GlyphClassDef", class_def, class_def_4([(1, 4, 1), (9, 12, 3), (20, 22, 2)]), 2),
        ("GlyphClassDef of format 4 with ranges past glyph 65535",
         table_patches(class_def, class_def_4([(1, 4, 1), (25, 70000, 3), (70001, 70010, 2)]))),
        *wide_cases("mark glyph set coverage", coverage, coverage_3([20]), 2),
    ]


def cases_caret_positions(gdef, length):
    carets = u16(gdef, LIG_CARET_LIST)
    coverage = carets + u16(gdef, carets)
    lig_glyph = carets + u16(gdef, carets + 4)
    caret = lig_glyph + u16(gdef, lig_glyph + 2)
    return [
        ("intact", []),
        ("LigCaretList coverage past the table", [[carets, 2, length - carets]]),
        ("LigCaretList coverage count past the table", [[coverage_count_position(coverage), 2, 0xFFFF]]),
        ("LigCaretList coverage null", [[carets, 2, 0]]),
        ("LigGlyph count past the table", [[carets + 2, 2, 0xFFFF]]),
        ("LigGlyph past the table", [[carets + 4, 2, length - carets]]),
        ("LigGlyph null", [[carets + 4, 2, 0]]),
        ("caret count past the table", [[lig_glyph, 2, 0xFFFF]]),
        ("CaretValue past the table", [[lig_glyph + 2, 2, length - lig_glyph]]),
        ("CaretValue at the last 2 bytes", [[lig_glyph + 2, 2, length - lig_glyph - 2]]),
        ("CaretValue null", [[lig_glyph + 2, 2, 0]]),
        ("CaretValue of an unknown format", [[caret, 2, 9]]),
        ("CaretValue format 3 with a null device", [[caret, 2, 3], [caret + 4, 2, 0]]),
        ("CaretValue format 3 with a device past the table", [[caret, 2, 3], [caret + 4, 2, length - caret]]),
        ("CaretValue format 3 with a device at the last 2 bytes", [[caret, 2, 3], [caret + 4, 2, length - caret - 2]]),
        *wide_cases("LigCaretList coverage", coverage, coverage_3([9]), 2),
    ]


def cases_myanmar(gdef, length):
    mark_attach = u16(gdef, MARK_ATTACH_CLASS_DEF)
    sets = u16(gdef, MARK_GLYPH_SETS_DEF)
    coverage = sets + u32(gdef, sets + 4)
    return [
        ("intact", []),
        ("MarkAttachClassDef count past the table", [[class_count_position(gdef, mark_attach), 2, 0xFFFF]]),
        ("MarkAttachClassDef of an unknown format", [[mark_attach, 2, 9]]),
        ("second mark glyph set coverage past the table", [[sets + 8, 4, length]]),
        *wide_cases("MarkAttachClassDef", mark_attach, class_def_3(48, [1, 1, 2, 0, 3]), 5),
        *wide_cases("MarkAttachClassDef", mark_attach, class_def_4([(48, 50, 1), (74, 82, 2)]), 2),
        *wide_cases("mark glyph set coverage", coverage, coverage_3([48, 74, 75]), 2),
        *wide_cases("mark glyph set coverage", coverage, coverage_4([(48, 48, 0), (74, 82, 1)]), 2),
    ]


def cases_source_sans(gdef, length):
    store = u32(gdef, ITEM_VAR_STORE)
    regions = store + u32(gdef, store + 2)
    first_data = store + u32(gdef, store + 8)
    mark_attach = u16(gdef, MARK_ATTACH_CLASS_DEF)
    return [
        ("intact", []),
        ("ItemVariationStore past the table", [[ITEM_VAR_STORE, 4, length]]),
        ("ItemVariationStore null", [[ITEM_VAR_STORE, 4, 0]]),
        ("ItemVariationStore of format 2", [[store, 2, 2]]),
        ("ItemVariationStore data count past the table", [[store + 6, 2, 0xFFFF]]),
        ("VariationRegionList past the table", [[store + 2, 4, length - store]]),
        ("VariationRegionList null", [[store + 2, 4, 0]]),
        ("VariationRegionList region count past the table", [[regions + 2, 2, 0xFFFF]]),
        ("ItemVariationData past the table", [[store + 8, 4, length - store]]),
        ("ItemVariationData null", [[store + 8, 4, 0]]),
        ("ItemVariationData item count past the table", [[first_data, 2, 0xFFFF]]),
        ("ItemVariationData word count above the region count", [[first_data + 2, 2, u16(gdef, first_data + 4) + 1]]),
        ("minor version 4 reads the GlyphClassDef as the 1.4 offsets", [[2, 2, 4]]),
        ("minor version 4 with a GlyphClassDef2 of the MarkAttachClassDef",
         [[2, 2, 4]] + [[position, 2, 0] for position in range(18, 38, 2)] + [[GLYPH_CLASS_DEF_2, 4, mark_attach]]),
    ]


def main():
    rows = []
    for name, cases in [(LOOKUP_FLAGS, cases_lookup_flags), (CARET_POSITIONS, cases_caret_positions),
                        (MYANMAR, cases_myanmar), (SOURCE_SANS, cases_source_sans)]:
        data, start, length, num_glyphs = read_font(name)
        gdef = data[start:start + length]
        for case, patches in cases(gdef, length):
            kept, classes = outcome(apply(data, start, patches), num_glyphs)
            rows.append({"font": name, "case": case, "patches": patches, "gdef": kept, "classes": classes})
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
