#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds ColrPositioning.ttf and writes ColrPositioning.harfbuzz.json, where HarfBuzz puts the glyphs of a font whose
COLR version 0 table gives some glyphs color layers, when GPOS kerns them and attaches marks to them.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz 0.57.0):

    python tests/tools/generate_colr_positioning_reference.py

A, V and the acute have two color layers each, and b has none. Kerning moves V closer to A, and A closer to b. The acute
attaches to A and to b. HarfBuzz shapes the glyphs of the font, not their layers, and a renderer draws each layer of a
glyph where HarfBuzz puts the glyph.

* AV: the kerning of a color glyph changes its advance, so the layers of V move.
* bA: the kerning of a glyph with no layers moves the layers of A.
* A, acute: the layers of the acute move to the anchor of a color glyph.
* b, acute: the layers of the acute move to the anchor of a glyph with no layers.
* VA: no kerning.
* VbA: a glyph with no layers and a kerned color glyph follow a color glyph.
* U+4E00 twice: the glyph has no outline, as in many emoji fonts, and its layers have boxes. The font has vmtx and no
  VORG. HarfBuzz gives the color glyph the box of its layers as its extents, but takes the vertical origin from the
  outline of the glyph itself, so the origin is its top side bearing above 0, not above the top of a layer.

Each layer is wider and taller than its glyph and has another top side bearing (issue #247). HarfBuzz advances a color
glyph by the hmtx or vmtx advance of the glyph, not of a layer, and puts it at the vertical origin of the glyph. Each
text is shaped in horizontal text ("ltr") and in vertical text ("ttb").

The reference holds the layer glyph IDs of each color glyph, and for each text and direction the glyph ID and place of
each glyph, in font units from the start of the line, as HarfBuzz gives them. ColrPositioningTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.colorLib.builder import buildCOLR, buildCPAL
import uharfbuzz as hb
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont, newTable

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

FONT = "ColrPositioning.ttf"
REFERENCE = os.path.join(FONTS, "ColrPositioning.harfbuzz.json")
CODE_POINTS = [0x41, 0x56, 0x62, 0x0301, 0x4E00]
COLORED = [0x41, 0x56, 0x0301, 0x4E00]
LAYERS = ["layer%d" % i for i in range(2 * len(COLORED))]
FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
feature kern { pos u0041 u0056 -100; pos u0062 u0041 -50; } kern;
markClass [u0301] <anchor 0 0> @Accent;
feature mark { pos base [u0041 u0062] <anchor 300 500> mark @Accent; } mark;
table GDEF { GlyphClassDef [u0041 u0056 u0062], , [u0301], ; } GDEF;
"""
TEXTS = ["AV", "bA", "Á", "b́", "VA", "VbA", "\u4E00\u4E00"]

# The boxes of the two layers of U+4E00, as (xMin, yMin, xMax, yMax).
IDEOGRAPH_LAYER_BOXES = [(100, 0, 500, 700), (50, -100, 550, 600)]

# Each layer is wider and taller than its glyph, and has another top side bearing, so a layer that took its own metrics
# would advance and stand apart from its glyph.
ADVANCE_HEIGHT, TOP_SIDE_BEARING = 1000, 800
LAYER_ADVANCE_WIDTH, LAYER_ADVANCE_HEIGHT, LAYER_TOP_SIDE_BEARING = 900, 1400, 1200


def main():
    path = build_font(FONT, CODE_POINTS, FEATURES, extra_glyphs=LAYERS)
    font = TTFont(path)
    order = font.getGlyphOrder()
    cmap = font.getBestCmap()

    # The font keeps no glyph names, so the layers are the last glyphs.
    layers = order[-len(LAYERS):]
    color_glyphs = {cmap[c]: [(layers[2 * i], 0), (layers[2 * i + 1], 1)] for i, c in enumerate(COLORED)}
    font["COLR"] = buildCOLR(color_glyphs, version=0)
    add_vertical_metrics(font, set(layers))
    for layer in layers:
        font["hmtx"][layer] = (LAYER_ADVANCE_WIDTH, 0)
    for (layer, _), bounds in zip(color_glyphs[cmap[0x4E00]], IDEOGRAPH_LAYER_BOXES):
        font["glyf"][layer] = draw_box(bounds)
        font["hmtx"][layer] = (LAYER_ADVANCE_WIDTH, bounds[0])
    font["CPAL"] = buildCPAL([[(1.0, 0.0, 0.0, 1.0), (0.0, 0.0, 1.0, 1.0)]])
    font.save(path)

    layer_ids = {str(font.getGlyphID(name)): [font.getGlyphID(layer) for layer, _ in records]
                 for name, records in color_glyphs.items()}
    hb_font = load_font(path)
    rows = [[text, direction, shape(hb_font, text, direction)] for text in TEXTS for direction in ("ltr", "ttb")]
    write_reference(REFERENCE, rows, layers=layer_ids)


def add_vertical_metrics(font, layers):
    vhea = font["vhea"] = newTable("vhea")
    vhea.tableVersion = 0x00011000
    vhea.ascent, vhea.descent, vhea.lineGap = ADVANCE_HEIGHT // 2, -(ADVANCE_HEIGHT // 2), 0
    vhea.advanceHeightMax = LAYER_ADVANCE_HEIGHT
    vhea.minTopSideBearing = vhea.minBottomSideBearing = vhea.yMaxExtent = 0
    vhea.caretSlopeRise, vhea.caretSlopeRun, vhea.caretOffset = 0, 1, 0
    vhea.reserved1 = vhea.reserved2 = vhea.reserved3 = vhea.reserved4 = vhea.metricDataFormat = 0
    vmtx = font["vmtx"] = newTable("vmtx")
    vmtx.metrics = {name: (LAYER_ADVANCE_HEIGHT, LAYER_TOP_SIDE_BEARING) if name in layers
                    else (ADVANCE_HEIGHT, TOP_SIDE_BEARING) for name in font.getGlyphOrder()}
    vhea.numberOfVMetrics = len(vmtx.metrics)


def draw_box(bounds):
    x_min, y_min, x_max, y_max = bounds
    pen = TTGlyphPen(None)
    pen.moveTo((x_min, y_min))
    pen.lineTo((x_min, y_max))
    pen.lineTo((x_max, y_max))
    pen.lineTo((x_max, y_min))
    pen.closePath()
    return pen.glyph()


def shape(font, text, direction):
    """Gives the glyph ID, x and y of each glyph, in font units from the start of the line. In vertical text a glyph is
    at its horizontal origin from the middle of the column at its top, with y up."""
    buffer = hb.Buffer()
    buffer.add_str(text)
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


if __name__ == "__main__":
    main()
