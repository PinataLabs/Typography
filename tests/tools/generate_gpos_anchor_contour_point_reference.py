#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds GposAnchorContourPoint.ttf and writes GposAnchorContourPoint.harfbuzz.json, the HarfBuzz reference for GPOS
anchors of format 2 (issue #353).

Usage (from the repository root, uharfbuzz 0.57.0 and fontTools 4.68 or later):

    python tests/tools/generate_gpos_anchor_contour_point_reference.py

An anchor of format 2 has a design x and y and the index of a contour point of its glyph. Every anchor of the font is of
format 2, and each contour point is at another place than the design x and y, so that a position shows which of the two
the anchor gave:

* `B` (U+0042) is a base, and `M` (U+0301) a mark that attaches to it.
* `N` (U+0302) is a mark that ccmp replaces with `Malt`, whose contour point is at another place than that of `N`.
* `C` (U+E000) has an entry and an exit anchor for cursive attachment.

HarfBuzz uses the contour point only when the font has a ppem and its font functions give contour points. The hb-ot
font functions give none, so HarfBuzz uses the design x and y at every ppem. The script shapes each text with no ppem and
at several, checks that the positions are the same, and writes them once.
"""

import json
import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import harfbuzz_reference as ref
import uharfbuzz as hb
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib.tables._g_l_y_f import Glyph

FONT = os.path.join(ref.FONTS, "GposAnchorContourPoint.ttf")
REFERENCE = os.path.join(ref.FONTS, "GposAnchorContourPoint.harfbuzz.json")

GLYPHS = [".notdef", "B", "M", "N", "Malt", "C"]
CMAP = {0x42: "B", 0x301: "M", 0x302: "N", 0xE000: "C"}

# None is a font with no ppem.
PPEMS = [None, 12, 1000, 2048]

TEXTS = ["B́", "B̂", "", ""]

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;

table GDEF {
    GlyphClassDef [B C], , [M N Malt], ;
} GDEF;

feature ccmp {
    sub N by Malt;
} ccmp;

markClass M <anchor 0 0 contourpoint 0> @TOP;
markClass Malt <anchor 50 -20 contourpoint 2> @TOP;

feature mark {
    pos base B <anchor 300 600 contourpoint 2> mark @TOP;
} mark;

feature curs {
    pos cursive C <anchor 0 100 contourpoint 0> <anchor 600 200 contourpoint 2>;
} curs;
"""


def box(x_min, y_min, x_max, y_max):
    """Gives a glyph of one contour, whose points 0 to 3 are (x_min, y_min), (x_min, y_max), (x_max, y_max), (x_max, y_min)."""
    pen = TTGlyphPen(None)
    pen.moveTo((x_min, y_min))
    pen.lineTo((x_min, y_max))
    pen.lineTo((x_max, y_max))
    pen.lineTo((x_max, y_min))
    pen.closePath()
    return pen.glyph()


def build():
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(GLYPHS)
    builder.setupCharacterMap(CMAP)
    builder.setupGlyf(
        {
            ".notdef": Glyph(),
            "B": box(100, 0, 500, 700),
            "M": box(-200, 750, -50, 900),
            "N": box(-250, 720, -100, 880),
            "Malt": box(-400, 650, -300, 950),
            "C": box(100, 0, 500, 700),
        }
    )
    builder.setupHorizontalMetrics({".notdef": (600, 0), "B": (600, 0), "M": (0, 0), "N": (0, 0), "Malt": (0, 0), "C": (600, 0)})
    builder.setupHorizontalHeader(ascent=800, descent=-200)
    builder.setupNameTable({"familyName": "GposAnchorContourPoint", "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=800, sTypoDescender=-200, usWinAscent=800, usWinDescent=200)
    builder.setupPost(keepGlyphNames=False)
    addOpenTypeFeaturesFromString(builder.font, FEATURES)
    check_formats(builder.font)
    builder.font.save(FONT)


def check_formats(font):
    """Checks that feaLib wrote every anchor in format 2."""
    formats = set()
    for lookup in font["GPOS"].table.LookupList.Lookup:
        for subtable in lookup.SubTable:
            if lookup.LookupType == 3:
                for record in subtable.EntryExitRecord:
                    formats.update((record.EntryAnchor.Format, record.ExitAnchor.Format))
            else:
                formats.update(record.MarkAnchor.Format for record in subtable.MarkArray.MarkRecord)
                formats.update(anchor.Format for record in subtable.BaseArray.BaseRecord for anchor in record.BaseAnchor)
    assert formats == {2}, formats


def shape(blob, ppem, text):
    """Gives the glyphs of the text as [glyph ID, x from the start of the line, y offset, advance]."""
    font = hb.Font(hb.Face(blob))
    if ppem is not None:
        font.ppem = (ppem, ppem)
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(font, buffer)
    glyphs = []
    pen = 0
    for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
        glyphs.append([info.codepoint, pen + position.x_offset, position.y_offset, position.x_advance])
        pen += position.x_advance
    return glyphs


def main():
    build()
    with open(FONT, "rb") as file:
        blob = hb.Blob(file.read())
    rows = []
    for text in TEXTS:
        by_ppem = [shape(blob, ppem, text) for ppem in PPEMS]
        assert all(glyphs == by_ppem[0] for glyphs in by_ppem), (text, by_ppem)
        rows.append({"text": text, "glyphs": by_ppem[0]})
    with open(REFERENCE, "w", encoding="utf-8", newline="\n") as file:
        file.write("{\n")
        file.write('  "harfbuzz": %s,\n' % json.dumps(hb.version_string()))
        file.write('  "ppems": %s,\n' % json.dumps(PPEMS))
        file.write('  "rows": [\n')
        file.write(",\n".join("    " + json.dumps(row, separators=(",", ":")) for row in rows))
        file.write("\n  ]\n}\n")
    print(os.path.relpath(FONT, ref.ROOT))
    print(os.path.relpath(REFERENCE, ref.ROOT))


if __name__ == "__main__":
    main()
