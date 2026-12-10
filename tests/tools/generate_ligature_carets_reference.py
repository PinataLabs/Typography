#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds LigatureCarets.ttf, a variable font whose GDEF ligature caret list uses all three CaretValue formats, and writes
LigatureCarets.harfbuzz.json, what hb_ot_layout_get_ligature_carets gives for each of its glyphs (issue #298, part B of #262).

Usage (from the repository root, fontTools 4.68 or later, Node.js, and harfbuzzjs 1.6.4):

    npm install --prefix <folder> --no-save --no-package-lock harfbuzzjs@1.6.4
    HARFBUZZJS=<folder>/node_modules/harfbuzzjs python tests/tools/generate_ligature_carets_reference.py

uharfbuzz does not bind hb_ot_layout_get_ligature_carets, so harfbuzz_ligature_carets.mjs calls it through harfbuzzjs,
which compiles the same HarfBuzz to WebAssembly. The script records the HarfBuzz version in the reference.

The font has the axis wght (100 to 900, default 400), no HVAR and no avar, and a GDEF Item Variation Store of one region,
wght 0 to 1, so that the scalar of a row is (wght - 400) / 500. At wght 650 it is 0.5, and a delta of 3 is 1.5. The ligatures
are 600 units wide for each component, and each has the carets that its components need:

* `LIG1`: two components, one caret in format 1 (a coordinate, 500).
* `LIG2`: two components, one caret in format 2 (point 2 of the outline, which gvar moves by 40, -20 at the peak).
* `LIG3`: three components, two carets in format 3: a coordinate with a VariationIndex device that holds a delta of 3, and a
  coordinate with no device table.
* `LIG4`: four components, a format 1 caret, a format 2 caret (point 2, moved by 60, 30) and a format 3 caret with a delta of -5.
* `PLAIN`: a glyph that the list does not cover, and so has no carets.

HarfBuzz gives 0 for a format 2 caret, because the OpenType font functions that harfbuzzjs and uharfbuzz use have no contour
points (only its FreeType functions have them). So the reference holds `formats`, the format of each caret of a glyph, and
`points`, the position of the point that a format 2 caret names at each weight, which fontTools computes by applying gvar.
A test compares the format 1 and 3 carets with HarfBuzz and the format 2 carets with `points`.

The GDEF header holds the offsets of its subtables before the ligature caret list, so the list never starts at offset 0,
where an offset from the start of the table would happen to be right.
"""

import json
import os
import subprocess

os.environ["SOURCE_DATE_EPOCH"] = "0"

import harfbuzz_reference as ref
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.recordingPen import RecordingPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont, newTable
from fontTools.ttLib.tables import otTables as ot
from fontTools.ttLib.tables.TupleVariation import TupleVariation
from fontTools.ttLib.tables._g_l_y_f import Glyph
from fontTools.varLib import builder as var_builder
from fontTools.varLib.varStore import OnlineVarStoreBuilder

PATH = os.path.join(ref.FONTS, "Variations", "LigatureCarets.ttf")
REFERENCE = os.path.join(ref.FONTS, "Variations", "LigatureCarets.harfbuzz.json")
SCRIPT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "harfbuzz_ligature_carets.mjs")

AXES = [("wght", 100, 400, 900, "Weight")]
WEIGHTS = [400, 650, 900]

COMPONENT = 600
GLYPHS = [".notdef", "PLAIN", "LIG1", "LIG2", "LIG3", "LIG4"]
ADVANCE = {"LIG1": 2 * COMPONENT, "LIG2": 2 * COMPONENT, "LIG3": 3 * COMPONENT, "LIG4": 4 * COMPONENT}

# The outlines of LIG2 and LIG4: a hexagon of six points that touch the left, the right and the middle of the advance.
# The caret of format 2 takes point 2, and gvar moves that point at the peak of the axis.
POINT = 2


def outline(advance):
    middle = advance // 2
    points = [(0, 0), (0, 700), (middle, 700), (advance, 700), (advance, 0), (middle, 0)]
    pen = TTGlyphPen(None)
    pen.moveTo(points[0])
    for point in points[1:]:
        pen.lineTo(point)
    pen.closePath()
    return pen.glyph()


# The delta of point 2 at the peak of the axis, for the glyphs that gvar varies.
MOVES = {"LIG2": (40, -20), "LIG4": (60, 30)}


def devices(font):
    """Gives the VariationIndex device table of a delta, which the Item Variation Store of the font holds."""
    builder = OnlineVarStoreBuilder([axis[0] for axis in AXES])
    builder.setSupports([{"wght": (0.0, 1.0, 1.0)}])
    index = {value: builder.storeDeltas([value]) for value in (3, -5)}
    return builder, lambda value: var_builder.buildVarDevTable(index[value])


def caret(format, coordinate=0, point=0, device=None):
    value = ot.CaretValue()
    value.Format = format
    if format == 1:
        value.Coordinate = coordinate
    elif format == 2:
        value.CaretValuePoint = point
    else:
        value.Coordinate = coordinate
        value.DeviceTable = device
    return value


def ligature(*carets):
    glyph = ot.LigGlyph()
    glyph.CaretValue = list(carets)
    glyph.CaretCount = len(carets)
    return glyph


def add_gdef(font):
    builder, device = devices(font)
    gdef = ot.GDEF()
    gdef.Version = 0x00010003
    gdef.GlyphClassDef = ot.GlyphClassDef()
    gdef.GlyphClassDef.classDefs = {"PLAIN": 1, "LIG1": 2, "LIG2": 2, "LIG3": 2, "LIG4": 2}
    gdef.AttachList = None
    gdef.MarkAttachClassDef = None
    gdef.MarkGlyphSetsDef = None
    gdef.VarStore = builder.finish()

    order = ["LIG1", "LIG2", "LIG3", "LIG4"]
    carets = {
        "LIG1": ligature(caret(1, coordinate=500)),
        "LIG2": ligature(caret(2, point=POINT)),
        "LIG3": ligature(caret(3, coordinate=600, device=device(3)), caret(3, coordinate=1200)),
        "LIG4": ligature(caret(1, coordinate=600), caret(2, point=POINT), caret(3, coordinate=1800, device=device(-5))),
    }
    coverage = ot.Coverage()
    coverage.glyphs = order
    gdef.LigCaretList = ot.LigCaretList()
    gdef.LigCaretList.Coverage = coverage
    gdef.LigCaretList.LigGlyph = [carets[name] for name in order]
    gdef.LigCaretList.LigGlyphCount = len(order)

    table = newTable("GDEF")
    table.table = gdef
    font["GDEF"] = table


def add_gvar(font):
    gvar = newTable("gvar")
    gvar.version = 1
    gvar.reserved = 0
    gvar.variations = {}
    for name, (dx, dy) in MOVES.items():
        # Six points and the four phantom points, which do not move.
        deltas = [(0, 0)] * POINT + [(dx, dy)] + [(0, 0)] * 3 + [(0, 0)] * 4
        gvar.variations[name] = [TupleVariation({"wght": (0.0, 1.0, 1.0)}, deltas)]
    font["gvar"] = gvar


def build():
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(GLYPHS)
    code_points = {0xE000 + i: name for i, name in enumerate(GLYPHS[1:])}
    builder.setupCharacterMap(code_points)
    glyphs = {name: Glyph() for name in GLYPHS}
    for name in MOVES:
        glyphs[name] = outline(ADVANCE[name])
    builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics({name: (ADVANCE.get(name, COMPONENT), 0) for name in GLYPHS})
    builder.setupHorizontalHeader(ascent=800, descent=-200)
    builder.setupNameTable({"familyName": "LigatureCarets", "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=800, sTypoDescender=-200, usWinAscent=800, usWinDescent=200)
    builder.setupPost(keepGlyphNames=False)
    builder.setupFvar(AXES, [])
    font = builder.font
    add_gdef(font)
    add_gvar(font)
    return font


# The format of each caret of a glyph, by glyph name.
FORMATS = {"LIG1": [1], "LIG2": [2], "LIG3": [3, 3], "LIG4": [1, 2, 3]}


def contour_points(font):
    """Gives [glyph ID, weight, [x, y]] of point POINT of each glyph that has a format 2 caret, at each weight."""
    result = []
    for weight in WEIGHTS:
        glyph_set = font.getGlyphSet(location={"wght": weight})
        for name in MOVES:
            pen = RecordingPen()
            glyph_set[font.getGlyphOrder()[GLYPHS.index(name)]].draw(pen)
            points = [args[0] for _, args in pen.value if args]
            result.append([GLYPHS.index(name), weight, list(points[POINT])])
    return result


def main():
    build().save(PATH)
    font = TTFont(PATH)
    print(os.path.relpath(PATH, ref.ROOT))
    output = subprocess.run(
        ["node", SCRIPT, PATH, json.dumps(WEIGHTS), str(len(GLYPHS))],
        check=True,
        capture_output=True,
        text=True,
    ).stdout
    result = json.loads(output)
    ref.write_reference(REFERENCE, result["rows"], font="LigatureCarets.ttf", weights=WEIGHTS, glyphs=GLYPHS, formats=FORMATS, points=contour_points(font))


if __name__ == "__main__":
    main()
