#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds AutomaticFractions.ttf and writes AutomaticFractions.harfbuzz.json, the glyphs that HarfBuzz gives to digits
around a fraction slash (U+2044) in the scripts of the Hangul, Indic, Khmer and universal shapers (issue #335).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_automatic_fractions_reference.py

HarfBuzz 15.0.0 hb_ot_shape_setup_masks calls hb_ot_shape_setup_masks_fraction before the setup_masks function of the
shaper, so every shaper gives numr and frac to the digits before the slash, frac to the slash, and frac and dnom to the
digits after it, when the font has frac or both numr and dnom.

The font has, for Hangul (hang), Devanagari (dev2), Khmer (khmr), Balinese (bali) and Latin (latn), a numr lookup that
gives each digit its .numr glyph, a dnom lookup that gives each digit its .dnom glyph, and a frac lookup that gives the
slash its .frac glyph. Each text is a letter of the script, so that the run goes to its shaper, then digits around a
slash. The Latin row goes to the default shaper.

Each row holds the name of the shaper, the text and the glyph IDs that HarfBuzz gives. AutomaticFractionsTests reads the
reference. The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

import uharfbuzz as hb

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

FONT = "AutomaticFractions.ttf"
REFERENCE = os.path.join(FONTS, "AutomaticFractions.harfbuzz.json")

FRACTION_SLASH = 0x2044
DIGITS = list(range(0x30, 0x3A))

# The shaper, the OpenType script and a letter of the script.
SHAPERS = [
    ("Hangul", "hang", 0xAC00),
    ("Indic", "dev2", 0x0915),
    ("Khmer", "khmr", 0x1780),
    ("Universal", "bali", 0x1B13),
    ("Default", "latn", 0x0061),
]


def features():
    fea = "languagesystem DFLT dflt;\n" + "".join("languagesystem %s dflt;\n" % tag for _, tag, _ in SHAPERS)
    for feature in ("numr", "dnom"):
        fea += "feature %s {\n" % feature
        fea += "".join("  sub u%04X by u%04X.%s;\n" % (d, d, feature) for d in DIGITS)
        fea += "} %s;\n" % feature
    fea += "feature frac {\n  sub u%04X by u%04X.frac;\n} frac;\n" % (FRACTION_SLASH, FRACTION_SLASH)
    return fea


def shape(font, text):
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(font, buffer)
    return [info.codepoint for info in buffer.glyph_infos]


def main():
    code_points = sorted(set(DIGITS) | {FRACTION_SLASH} | {letter for _, _, letter in SHAPERS})
    glyphs = ["u%04X.%s" % (d, f) for f in ("numr", "dnom") for d in DIGITS] + ["u%04X.frac" % FRACTION_SLASH]
    font = load_font(build_font(FONT, code_points, features(), extra_glyphs=glyphs))

    rows = []
    for shaper, _, letter in SHAPERS:
        text = chr(letter) + "12" + chr(FRACTION_SLASH) + "34"
        rows.append([shaper, text, shape(font, text)])
    write_reference(REFERENCE, rows, font=FONT)


if __name__ == "__main__":
    main()
