#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds VerticalMarks.ttf, VerticalMarksCff.otf and VerticalMarksWithoutGpos.ttf and writes a HarfBuzz reference for
each, the glyphs that HarfBuzz gives for marks that GPOS attaches in horizontal and in vertical text (issue #217), and
for marks that it places itself in a font without GPOS (issue #225).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_vertical_marks_reference.py

The font has 2000 units to the em and a box for each glyph. A vertical origin is half the advance width across the
line and the top side bearing above the box, so the vmtx table gives each glyph its own. The boxes of U+4E00, U+4E8C
and the ligature are centred in their advance widths, and those of the zero-width marks on their origins. The boxes of
U+4E09 and of the macron U+0304 are not (issue #222), and the advance width of U+4E09 is odd, so half of it is not a
whole unit. The advance heights of the ideographs are not the em, so that a mark that is placed one advance off is not
one em off. Its features:

* `ccmp` ligates U+4E00 U+4E8C. HarfBuzz turns `liga` on only in horizontal text, and `ccmp` in both.
* `mark` attaches the circumflex U+0302, the macron U+0304 and the dot below U+0323 to U+4E8C and to U+4E09
  (mark-to-base), and to the second component of the ligature (mark-to-ligature).
* `mkmk` attaches a circumflex to a circumflex before it (mark-to-mark).
* `mark` also attaches the Hebrew point hiriq U+05B4 to the letter bet U+05D1 (issue #224).

VerticalMarksCff.otf has the same glyphs as CFF outlines, the same metrics and features, and a VORG table (issue #223).
HarfBuzz takes the vertical origin of a glyph along the line from VORG when the font has it, so each VORG origin is not
where vmtx and the box put it. U+4E8C and the ligature have the default origin of the table.

VerticalMarksWithoutGpos.ttf has the same glyphs and the `ccmp` ligature, and no GPOS or GDEF table, so HarfBuzz places
each mark around its base from the boxes of the glyphs (hb-ot-shape-fallback). In vertical text it mixes two frames
there: it ignores the offset of the base to the middle of the column and drops the vertical origin of the mark. The
circumflex lands off the column edge and about 960 units above the base. The layout keeps each mark at its own vertical
origin and VerticalMarksTests records that difference.

Each text is shaped in horizontal text ("ltr") and in vertical text ("ttb"). The Hebrew texts are shaped from the
bottom of the column to its top ("btt") only, which is where the layout puts a right-to-left run of a vertical line.
HarfBuzz gives the glyphs of such a line from its top, each mark after its base. Each row holds the case, the text, the
direction, and the glyph ID, x and y of each glyph: where HarfBuzz puts the horizontal origin of the glyph, in font
units from the start of the line, with y up. The start of a vertical line is the middle of the column, at its top.
VerticalMarksTests reads it.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.t2CharStringPen import T2CharStringPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import newTable

from harfbuzz_reference import FONTS, load_font, write_reference

FONTS_TO_BUILD = ["VerticalMarks.ttf", "VerticalMarksCff.otf", "VerticalMarksWithoutGpos.ttf"]
UNITS_PER_EM = 2000

LIGATURE = "u4E00_u4E8C"
# A glyph keeps its ID when a glyph is added after it.
GLYPH_ORDER = ["u4E00", "u4E8C", "u0302", "u0323", LIGATURE, "u4E09", "u0304", "u05D1", "u05B4"]
# The advance width, the box as x min, y min, x max, y max, and the advance height and top side bearing of each glyph.
GLYPHS = {
    "u4E00": (1800, (100, 0, 1700, 1400), 1500, 200),
    "u4E8C": (1900, (150, -200, 1750, 1500), 1700, 100),
    "u0302": (0, (-200, 1700, 200, 1900), 0, -1700),
    "u0323": (0, (-150, -400, 150, -250), 0, 100),
    LIGATURE: (3700, (200, -300, 3500, 1500), 1700, 50),
    "u4E09": (2001, (100, 0, 1300, 1400), 1600, 150),
    "u0304": (300, (-500, 1700, -100, 1900), 0, -1700),
    "u05D1": (1200, (100, 0, 1100, 1000), 1300, 200),
    "u05B4": (0, (-700, -300, -500, -100), 0, 400),
}
# The vertical origin along the line that VORG gives a glyph of the CFF font, and the default for the others.
VORG_ORIGINS = {"u4E00": 1660, "u0302": 260, "u0323": -90, "u4E09": 1480, "u0304": 150}
VORG_DEFAULT_ORIGIN = 1760

FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;
languagesystem hebr dflt;

feature ccmp {
    sub u4E00 u4E8C by u4E00_u4E8C;
} ccmp;

markClass u0302 <anchor 100 300> @TOP;
markClass u0304 <anchor -300 1650> @TOP;
markClass u0323 <anchor 150 -50> @BOTTOM;
markClass u05B4 <anchor -600 -100> @BOTTOM;

feature mark {
    lookup MARK_TO_BASE {
        pos base u4E8C <anchor 400 1500> mark @TOP <anchor 500 -200> mark @BOTTOM;
        pos base u4E09 <anchor 700 1400> mark @TOP <anchor 700 0> mark @BOTTOM;
        pos base u05D1 <anchor 600 1000> mark @TOP <anchor 650 -50> mark @BOTTOM;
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
FEATURES_WITHOUT_GPOS = """
languagesystem DFLT dflt;
languagesystem hani dflt;
languagesystem hebr dflt;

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
    ("OffCentreBase", [0x4E8C, 0x4E09]),
    ("OffCentreBaseWithMark", [0x4E09, 0x0302]),
    ("OffCentreMark", [0x4E8C, 0x0304]),
    ("OffCentreBaseAndMark", [0x4E09, 0x0304]),
]

# The texts that are shaped from bottom to top only. generate_hebrew_marks_reference.py has Hebrew in horizontal text.
BOTTOM_TO_TOP_CASES = [
    ("RightToLeftMark", [0x05D1, 0x05B4]),
    ("RightToLeftMarkAfterBase", [0x05D1, 0x05D1, 0x05B4]),
    ("RightToLeftMarkBeforeBase", [0x05D1, 0x05B4, 0x05D1]),
]


def draw_box(pen, box):
    x_min, y_min, x_max, y_max = box
    pen.moveTo((x_min, y_min))
    pen.lineTo((x_min, y_max))
    pen.lineTo((x_max, y_max))
    pen.lineTo((x_max, y_min))
    pen.closePath()


def build_font(file_name):
    is_ttf = file_name.endswith(".ttf")
    family = os.path.splitext(file_name)[0]
    builder = FontBuilder(UNITS_PER_EM, isTTF=is_ttf)
    builder.setupGlyphOrder([".notdef"] + GLYPH_ORDER)
    builder.setupCharacterMap({int(n[1:], 16): n for n in GLYPH_ORDER if n != LIGATURE})
    if is_ttf:
        glyphs = {".notdef": TTGlyphPen(None).glyph()}
        for glyph_name, (_, box, _, _) in GLYPHS.items():
            pen = TTGlyphPen(None)
            draw_box(pen, box)
            glyphs[glyph_name] = pen.glyph()
        builder.setupGlyf(glyphs)
    else:
        strings = {".notdef": T2CharStringPen(1000, None).getCharString()}
        for glyph_name, (width, box, _, _) in GLYPHS.items():
            pen = T2CharStringPen(width, None)
            draw_box(pen, box)
            strings[glyph_name] = pen.getCharString()
        builder.setupCFF(family + "-Regular", {"FullName": family + " Regular"}, strings, {})
        vorg = newTable("VORG")
        vorg.majorVersion, vorg.minorVersion = 1, 0
        vorg.defaultVertOriginY = VORG_DEFAULT_ORIGIN
        vorg.VOriginRecords = dict(VORG_ORIGINS)
        vorg.numVertOriginYMetrics = len(VORG_ORIGINS)
        builder.font["VORG"] = vorg
    builder.setupHorizontalMetrics({".notdef": (1000, 0), **{n: (g[0], g[1][0]) for n, g in GLYPHS.items()}})
    builder.setupHorizontalHeader(ascent=1600, descent=-400)
    builder.setupVerticalMetrics({".notdef": (UNITS_PER_EM, 0), **{n: (g[2], g[3]) for n, g in GLYPHS.items()}})
    builder.setupVerticalHeader(ascent=1000, descent=-1000)
    builder.setupNameTable({"familyName": family, "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=1600, sTypoDescender=-400, usWinAscent=1600, usWinDescent=400)
    builder.setupPost(keepGlyphNames=False)
    addOpenTypeFeaturesFromString(builder.font, FEATURES_WITHOUT_GPOS if "WithoutGpos" in file_name else FEATURES)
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
    x = y = 0
    for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
        glyphs.append([info.codepoint, x + position.x_offset, y + position.y_offset])
        x += position.x_advance
        y += position.y_advance
    return glyphs


def main():
    for file_name in FONTS_TO_BUILD:
        font = load_font(build_font(file_name))
        rows = []
        for cases, directions in ((CASES, ("ltr", "ttb")), (BOTTOM_TO_TOP_CASES, ("btt",))):
            for case, code_points in cases:
                text = "".join(map(chr, code_points))
                for direction in directions:
                    rows.append([case, text, direction, shape(font, code_points, direction)])
        write_reference(os.path.join(FONTS, os.path.splitext(file_name)[0] + ".harfbuzz.json"), rows)


if __name__ == "__main__":
    main()
