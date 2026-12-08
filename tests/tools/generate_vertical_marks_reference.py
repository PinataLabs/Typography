#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds VerticalMarks.ttf and VerticalMarksWithoutGpos.ttf and writes VerticalMarks.harfbuzz.json, the glyphs that
HarfBuzz gives for marks that GPOS attaches in horizontal and in vertical text (issue #217), and for marks that it places
itself in a font without GPOS (issue #225).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_vertical_marks_reference.py

The font has 2000 units to the em and a box for each glyph. A vertical origin is half the advance width across the
line and the top side bearing above the box, so the vmtx table gives each glyph its own: the boxes of the ideographs and
the ligature are centred in their advance widths, and those of the zero-width marks on their origins. The advance
heights of the ideographs are not the em, so that a mark that is placed one advance off is not one em off. Its features:

* `ccmp` ligates U+4E00 U+4E8C. HarfBuzz turns `liga` on only in horizontal text, and `ccmp` in both.
* `mark` attaches the circumflex U+0302 and the dot below U+0323 to U+4E8C (mark-to-base), and to the second
  component of the ligature (mark-to-ligature).
* `mkmk` attaches a circumflex to a circumflex before it (mark-to-mark).

VerticalMarksWithoutGpos.ttf has the same glyphs and the `ccmp` ligature, and no GPOS or GDEF table. HarfBuzz then
places each mark around its base from the boxes of the glyphs (hb-ot-shape-fallback), in vertical text too.

Each text is shaped with each font in horizontal text ("ltr") and in vertical text ("ttb"). Each row holds the case,
the text, the direction, the glyph ID, x and y of each glyph, and the font. A horizontal row gives x in font units from the start of the line.
A vertical row gives the offset of each glyph from its vertical origin, as the layout does. VerticalMarksTests reads it.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

from harfbuzz_reference import FONTS, load_font, write_reference

FONT = "VerticalMarks.ttf"
FALLBACK_POSITIONING_FONT = "VerticalMarksWithoutGpos.ttf"
REFERENCE = os.path.join(FONTS, "VerticalMarks.harfbuzz.json")
UNITS_PER_EM = 2000

CODE_POINTS = [0x4E00, 0x4E8C, 0x0302, 0x0323]
LIGATURE = "u4E00_u4E8C"
# The advance width, the box as x min, y min, x max, y max, and the advance height and top side bearing of each glyph.
GLYPHS = {
    "u4E00": (1800, (100, 0, 1700, 1400), 1500, 200),
    "u4E8C": (1900, (150, -200, 1750, 1500), 1700, 100),
    "u0302": (0, (-200, 1700, 200, 1900), 0, -1700),
    "u0323": (0, (-150, -400, 150, -250), 0, 100),
    LIGATURE: (3700, (200, -300, 3500, 1500), 1700, 50),
}

FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;

feature ccmp {
    sub u4E00 u4E8C by u4E00_u4E8C;
} ccmp;

markClass u0302 <anchor 100 300> @TOP;
markClass u0323 <anchor 150 -50> @BOTTOM;

feature mark {
    lookup MARK_TO_BASE {
        pos base u4E8C <anchor 400 1500> mark @TOP <anchor 500 -200> mark @BOTTOM;
    } MARK_TO_BASE;
    lookup MARK_TO_LIGATURE {
        pos ligature u4E00_u4E8C <anchor 200 1600> mark @TOP <anchor 250 -100> mark @BOTTOM
            ligComponent <anchor 2700 1400> mark @TOP <anchor 2600 -300> mark @BOTTOM;
    } MARK_TO_LIGATURE;
} mark;

feature mkmk {
    pos mark u0302 <anchor 100 900> mark @TOP;
} mkmk;
"""

# The ligature alone, so HarfBuzz places the marks itself, from the boxes of the glyphs.
FALLBACK_POSITIONING_FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;

feature ccmp {
    sub u4E00 u4E8C by u4E00_u4E8C;
} ccmp;
"""

# The case and the code points of each text.
CASES = [
    ("MarkToBase", [0x4E8C, 0x0302]),
    ("MarkToBaseAfterBase", [0x4E8C, 0x4E8C, 0x0323]),
    ("MarkToBaseAfterMark", [0x4E8C, 0x0323, 0x0302]),
    ("MarkToLigature", [0x4E00, 0x4E8C, 0x0302]),
    ("MarkToLigatureAfterMark", [0x4E00, 0x4E8C, 0x0323, 0x0302]),
    ("MarkToMark", [0x4E8C, 0x0302, 0x0302]),
]


def build_font(file_name, features):
    names = [".notdef"] + ["u%04X" % c for c in CODE_POINTS] + [LIGATURE]
    builder = FontBuilder(UNITS_PER_EM, isTTF=True)
    builder.setupGlyphOrder(names)
    builder.setupCharacterMap({c: "u%04X" % c for c in CODE_POINTS})
    glyphs = {".notdef": TTGlyphPen(None).glyph()}
    for glyph_name, (_, (x_min, y_min, x_max, y_max), _, _) in GLYPHS.items():
        pen = TTGlyphPen(None)
        pen.moveTo((x_min, y_min))
        pen.lineTo((x_min, y_max))
        pen.lineTo((x_max, y_max))
        pen.lineTo((x_max, y_min))
        pen.closePath()
        glyphs[glyph_name] = pen.glyph()
    builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics({".notdef": (1000, 0), **{n: (g[0], g[1][0]) for n, g in GLYPHS.items()}})
    builder.setupHorizontalHeader(ascent=1600, descent=-400)
    builder.setupVerticalMetrics({".notdef": (UNITS_PER_EM, 0), **{n: (g[2], g[3]) for n, g in GLYPHS.items()}})
    builder.setupVerticalHeader(ascent=1000, descent=-1000)
    builder.setupNameTable({"familyName": os.path.splitext(file_name)[0], "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=1600, sTypoDescender=-400, usWinAscent=1600, usWinDescent=400)
    builder.setupPost(keepGlyphNames=False)
    addOpenTypeFeaturesFromString(builder.font, features)
    path = os.path.join(FONTS, file_name)
    builder.font.save(path)
    return path


def shape(font, code_points, direction):
    buffer = hb.Buffer()
    buffer.add_codepoints(code_points)
    buffer.guess_segment_properties()
    buffer.direction = direction
    hb.shape(font, buffer)
    glyphs = []
    x = 0
    for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
        if direction == "ttb":
            # HarfBuzz gives the offset from the horizontal origin; the offset that GPOS gave is from the vertical one.
            origin_x, origin_y = font.get_glyph_v_origin(info.codepoint)
            glyphs.append([info.codepoint, position.x_offset + origin_x, position.y_offset + origin_y])
            continue
        glyphs.append([info.codepoint, x + position.x_offset, position.y_offset])
        x += position.x_advance
    return glyphs


def main():
    rows = []
    for file_name, features in ((FONT, FEATURES), (FALLBACK_POSITIONING_FONT, FALLBACK_POSITIONING_FEATURES)):
        font = load_font(build_font(file_name, features))
        for case, code_points in CASES:
            text = "".join(map(chr, code_points))
            for direction in ("ltr", "ttb"):
                rows.append([case, text, direction, shape(font, code_points, direction), file_name])
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
