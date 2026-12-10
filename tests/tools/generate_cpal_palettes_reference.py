#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds CpalPalettes.ttf and CpalNoPaletteTypes.ttf, and writes CpalPalettes.harfbuzz.json, where HarfBuzz reads the
palettes of those fonts with the hb_ot_color_palette_* functions (issue #259).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz 0.57.0):

    python tests/tools/generate_cpal_palettes_reference.py

Both fonts have one COLR version 0 glyph, A, with two layers that take the palette entries 0 and 1.

* CpalPalettes.ttf has a CPAL version 1 table with four palettes. Palette 0 has no type and no name, palette 1 is
  for a light background and palette 2 for a dark one, and palette 3 is for both and has no name. The palette
  names and the two entry names have an English and a German record.
* CpalNoPaletteTypes.ttf has a CPAL version 0 table with two palettes and no types, so no palette is for a light
  or a dark background.

The reference gives, for each font and in the order of the palettes, the flags, the name ID and the colors of each
palette as HarfBuzz reads them, and the name ID of each entry. CpalPaletteTests reads it. The layer glyphs are
the last two glyphs of each font.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.colorLib.builder import buildCOLR, buildCPAL
from fontTools.ttLib import TTFont
from fontTools.colorLib.builder import ColorPaletteType

import uharfbuzz as hb

from harfbuzz_reference import FONTS, build_font, write_reference

REFERENCE = os.path.join(FONTS, "CpalPalettes.harfbuzz.json")
LAYERS = ["layer0", "layer1"]
PALETTE_TYPES = [
    ColorPaletteType(0),
    ColorPaletteType.USABLE_WITH_LIGHT_BACKGROUND,
    ColorPaletteType.USABLE_WITH_DARK_BACKGROUND,
    ColorPaletteType.USABLE_WITH_LIGHT_BACKGROUND | ColorPaletteType.USABLE_WITH_DARK_BACKGROUND,
]
PALETTES = [
    [(1.0, 0.0, 0.0, 1.0), (0.0, 0.0, 1.0, 1.0)],
    [(0.0, 1.0, 0.0, 1.0), (1.0, 1.0, 0.0, 0.5)],
    [(1.0, 1.0, 1.0, 1.0), (0.0, 1.0, 1.0, 1.0)],
    [(0.0, 0.0, 0.0, 1.0), (1.0, 0.0, 1.0, 1.0)],
]
PALETTE_LABELS = [None, {"en": "Daylight", "de": "Tageslicht"}, "Night", None]
ENTRY_LABELS = [{"en": "Fill", "de": "Fuellung"}, "Outline"]
PLAIN_PALETTES = [
    [(1.0, 0.0, 0.0, 1.0), (0.0, 0.0, 1.0, 1.0)],
    [(0.0, 1.0, 0.0, 1.0), (1.0, 1.0, 0.0, 1.0)],
]


def build(file_name, palettes, **labels):
    path = build_font(file_name, [0x41], extra_glyphs=LAYERS)
    font = TTFont(path)
    order = font.getGlyphOrder()
    font["COLR"] = buildCOLR({order[1]: [(order[-2], 0), (order[-1], 1)]}, version=0)
    font["CPAL"] = buildCPAL(palettes, nameTable=font["name"], **labels)
    font.save(path)
    return path


def describe(path):
    with open(path, "rb") as file:
        face = hb.Face(file.read())
    palettes = face.color_palettes
    return {
        "count": len(palettes),
        "flags": [int(p.flags) for p in palettes],
        "nameIds": [p.name_id for p in palettes],
        "entryNameIds": [face.color_palette_color_get_name_id(i) for i in range(len(palettes[0].colors))],
        "colors": [[[c.red, c.green, c.blue, c.alpha] for c in p.colors] for p in palettes],
    }


def main():
    labeled = build("CpalPalettes.ttf", PALETTES, paletteTypes=PALETTE_TYPES, paletteLabels=PALETTE_LABELS,
                    paletteEntryLabels=ENTRY_LABELS)
    plain = build("CpalNoPaletteTypes.ttf", PLAIN_PALETTES)
    write_reference(REFERENCE, [["CpalPalettes.ttf", describe(labeled)], ["CpalNoPaletteTypes.ttf", describe(plain)]])


if __name__ == "__main__":
    main()
