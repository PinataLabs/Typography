#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds ColrPositioning.ttf and writes ColrPositioning.harfbuzz.json, where HarfBuzz puts the glyphs of a font whose
COLR version 0 table gives some glyphs color layers, when GPOS kerns them and attaches marks to them.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_colr_positioning_reference.py

A, V and the acute have two color layers each, and b has none. Kerning moves V closer to A, and A closer to b. The acute
attaches to A and to b. HarfBuzz shapes the glyphs of the font, not their layers, and a renderer draws each layer of a
glyph where HarfBuzz puts the glyph.

* AV: the kerning of a color glyph changes its advance, so the layers of V move.
* bA: the kerning of a glyph with no layers moves the layers of A.
* A, acute: the layers of the acute move to the anchor of a color glyph.
* b, acute: the layers of the acute move to the anchor of a glyph with no layers.
* VA: no kerning.

The reference holds the layer glyph IDs of each color glyph, and the glyph ID and place of each glyph, in font units from
the start of the line, as HarfBuzz gives them. ColrPositioningTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.colorLib.builder import buildCOLR, buildCPAL
from fontTools.ttLib import TTFont

from harfbuzz_reference import FONTS, build_font, load_font, shape_line, write_reference

FONT = "ColrPositioning.ttf"
REFERENCE = os.path.join(FONTS, "ColrPositioning.harfbuzz.json")
CODE_POINTS = [0x41, 0x56, 0x62, 0x0301]
COLORED = [0x41, 0x56, 0x0301]
LAYERS = ["layer%d" % i for i in range(2 * len(COLORED))]
FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
feature kern { pos u0041 u0056 -100; pos u0062 u0041 -50; } kern;
markClass [u0301] <anchor 0 0> @Accent;
feature mark { pos base [u0041 u0062] <anchor 300 500> mark @Accent; } mark;
table GDEF { GlyphClassDef [u0041 u0056 u0062], , [u0301], ; } GDEF;
"""
TEXTS = ["AV", "bA", "Á", "b́", "VA"]


def main():
    path = build_font(FONT, CODE_POINTS, FEATURES, extra_glyphs=LAYERS)
    font = TTFont(path)
    order = font.getGlyphOrder()
    cmap = font.getBestCmap()

    # The font keeps no glyph names, so the layers are the last glyphs.
    layers = order[-len(LAYERS):]
    color_glyphs = {cmap[c]: [(layers[2 * i], 0), (layers[2 * i + 1], 1)] for i, c in enumerate(COLORED)}
    font["COLR"] = buildCOLR(color_glyphs, version=0)
    font["CPAL"] = buildCPAL([[(1.0, 0.0, 0.0, 1.0), (0.0, 0.0, 1.0, 1.0)]])
    font.save(path)

    layer_ids = {str(font.getGlyphID(name)): [font.getGlyphID(layer) for layer, _ in records]
                 for name, records in color_glyphs.items()}
    hb_font = load_font(path)
    write_reference(REFERENCE, [[text, shape_line(hb_font, text)[0]] for text in TEXTS], layers=layer_ids)


if __name__ == "__main__":
    main()
