#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Generates DeletedRun.ttf, whose GSUB table deletes every glyph of a run in an early shaping stage.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz with HarfBuzz 15.0.0):

    python tests/tools/generate_deleted_run_font.py

The font has one letter for each kind of shaper. `locl` deletes the letter, and later stages have lookups for it. The
script checks that HarfBuzz gives no glyphs for the letters. The output is deterministic, so a second run changes no file.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.ttLib.tables._g_l_y_f import Glyph

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "tests", "PinataLabs.Typography.Tests", "Fonts", "DeletedRun.ttf")

LETTERS = {"latn": 0x61, "arab": 0x628, "hang": 0x1100, "dev2": 0x915, "khmr": 0x1780, "mym2": 0x1000, "bali": 0x1B13}
LATER_FEATURES = ["half", "rlig", "abvs", "calt", "liga"]


def features():
    lines = [f"languagesystem {script} dflt;" for script in ["DFLT", *LETTERS]]
    lines += ["feature locl {", *(f"    sub {script} by NULL;" for script in LETTERS), "} locl;"]
    for feature in LATER_FEATURES:
        lines += [f"feature {feature} {{", *(f"    sub {script} by space;" for script in LETTERS), f"}} {feature};"]
    return "\n".join(lines)


def main():
    glyphs = [".notdef", "space", *LETTERS]
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(glyphs)
    builder.setupCharacterMap({0x20: "space", **{code: name for name, code in LETTERS.items()}})
    builder.setupGlyf({name: Glyph() for name in glyphs})
    builder.setupHorizontalMetrics({name: (500, 0) for name in glyphs})
    builder.setupHorizontalHeader(ascent=800, descent=-200)
    builder.setupNameTable({"familyName": "DeletedRun", "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=800, sTypoDescender=-200, usWinAscent=800, usWinDescent=200)
    builder.setupPost()
    addOpenTypeFeaturesFromString(builder.font, features())
    builder.font.save(OUT)

    font = hb.Font(hb.Face(hb.Blob.from_file_path(OUT)))
    for code in LETTERS.values():
        buffer = hb.Buffer()
        buffer.add_str(chr(code) * 2)
        buffer.guess_segment_properties()
        hb.shape(font, buffer)
        assert not buffer.glyph_infos, hex(code)

    print(os.path.relpath(OUT, ROOT))


if __name__ == "__main__":
    main()
