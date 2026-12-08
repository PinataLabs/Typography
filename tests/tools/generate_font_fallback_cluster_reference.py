#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds FontFallbackCluster.ttf, FontFallbackClusterFallback.ttf and FontFallbackClusterSecond.ttf and writes
FontFallbackCluster.harfbuzz.json, which glyphs HarfBuzz gives when a fallback font draws a whole grapheme cluster
(issue #216).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_font_fallback_cluster_reference.py

A caller of HarfBuzz that takes a font for each grapheme cluster, as a browser does, shapes a grapheme cluster in a
buffer of the first font that has each of its characters. So a character that the font of the text has takes the
fallback font when another character of its grapheme cluster is missing.

FontFallbackCluster.ttf is the font of the text. It has space, a, the combining acute and circumflex, the heart
U+2764, ZWJ, and Devanagari ka and virama, glyphs 1 to 8. FontFallbackClusterFallback.ttf is the first fallback font. It
has x, y, the fire emoji U+1F525, U+FE0F, ZWJ, the heart, Devanagari ssa, ka and virama, the acute and space, glyphs 1
to 11, then a ligature of the heart, U+FE0F, ZWJ and fire, and a half form of ka. So no character has the same glyph ID
in the two fonts. FontFallbackClusterSecond.ttf is the second fallback font, which only FontFallbackTests uses. It has
y, the circumflex and z.

* HeartOnFire: the heart, U+FE0F, ZWJ and fire. The font of the text has the heart and ZWJ and lacks fire. The
  fallback font draws the whole grapheme cluster, so its ligature forms.
* Conjunct: Devanagari ka, virama, ZWJ and ssa, one grapheme cluster (UAX #29, rule GB9c). The font of the text lacks
  ssa. The fallback font draws the whole grapheme cluster, so ka and virama take its half form.
* MissingBase: x and the acute. The font of the text has the acute and lacks x. The fallback font draws both, and
  its mark-to-base lookup attaches the acute.
* BetweenLetters: a, x, the acute and a. Only the grapheme cluster of x takes the fallback font.

Each case is the grapheme clusters of its text. The text is shaped as the runs of the caller, in a buffer for each
run of grapheme clusters that one font draws. As a control, the grapheme clusters that the font of the text has whole
are shaped too: the heart alone, ka and virama, and a and the acute stay with the font of the text. Each row holds the
case, the text, the number of grapheme clusters of the text, and the glyph ID, x and y of each glyph.
FontFallbackClusterTests reads it. The output is deterministic for one HarfBuzz version. The reference records the
version that wrote it.
"""

import os

import uharfbuzz as hb

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

REFERENCE = os.path.join(FONTS, "FontFallbackCluster.harfbuzz.json")

PRIMARY = [0x0020, 0x0061, 0x0301, 0x0302, 0x2764, 0x200D, 0x0915, 0x094D]
FALLBACK = [0x0078, 0x0079, 0x1F525, 0xFE0F, 0x200D, 0x2764, 0x0937, 0x0915, 0x094D, 0x0301, 0x0020]
FALLBACK_EXTRA = ["u2764_uFE0F_u200D_u1F525", "u0915.half"]
SECOND = [0x0079, 0x0302, 0x007A]

# The default-ignorable characters of the cases, which HarfBuzz hides in a font that lacks them.
IGNORABLE = [0x200D, 0xFE0F]

LANGUAGES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem dev2 dflt;
"""

FALLBACK_FEATURES = LANGUAGES + """
table GDEF {
    GlyphClassDef [u0078 u0079 u1F525 u2764 u0937 u0915 u0915.half], [u2764_uFE0F_u200D_u1F525], [u0301 u094D], ;
} GDEF;

feature ccmp {
    sub u2764 uFE0F u200D u1F525 by u2764_uFE0F_u200D_u1F525;
} ccmp;

feature half {
    sub u0915 u094D by u0915.half;
} half;

markClass u0301 <anchor 0 500> @ACUTE;

feature mark {
    pos base u0078 <anchor 300 700> mark @ACUTE;
} mark;
"""

SECOND_FEATURES = LANGUAGES + """
table GDEF {
    GlyphClassDef [u0079 u007A], , [u0302], ;
} GDEF;

markClass u0302 <anchor 0 500> @CIRCUMFLEX;

feature mark {
    pos base u0079 <anchor 300 700> mark @CIRCUMFLEX;
} mark;
"""

# The case and the grapheme clusters of its text.
CASES = [
    ("HeartOnFire", [[0x2764, 0xFE0F, 0x200D, 0x1F525]]),
    ("Conjunct", [[0x0915, 0x094D, 0x200D, 0x0937]]),
    ("MissingBase", [[0x0078, 0x0301]]),
    ("BetweenLetters", [[0x0061], [0x0078, 0x0301], [0x0061]]),
    ("HeartAlone", [[0x2764]]),
    ("ViramaAlone", [[0x0915, 0x094D]]),
    ("OwnBase", [[0x0061, 0x0301]]),
]


def font_runs(clusters):
    """Gives the start, the end and the font of each run of grapheme clusters that one font draws. A grapheme cluster
    takes the first font that has each of its characters, other than the default-ignorable ones."""
    runs = []
    start = 0
    for cluster in clusters:
        font = next(name for name, code_points in (("primary", PRIMARY), ("fallback", FALLBACK))
                    if all(c in code_points or c in IGNORABLE for c in cluster))
        if runs and runs[-1][2] == font:
            runs[-1][1] = start + len(cluster)
        else:
            runs.append([start, start + len(cluster), font])
        start += len(cluster)
    return runs


def shape(fonts, code_points, runs):
    """Shapes each run in a buffer of its font, with the rest of the text as context, and gives the glyph ID, x and y
    of each glyph, in font units from the start of the line."""
    glyphs = []
    x = 0
    for start, end, font in runs:
        buffer = hb.Buffer()
        buffer.add_codepoints(code_points, start, end - start)
        buffer.guess_segment_properties()
        hb.shape(fonts[font], buffer)
        for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
            glyphs.append([info.codepoint, x + position.x_offset, position.y_offset])
            x += position.x_advance
    return glyphs


def main():
    fonts = {
        "primary": load_font(build_font("FontFallbackCluster.ttf", PRIMARY, LANGUAGES)),
        "fallback": load_font(build_font("FontFallbackClusterFallback.ttf", FALLBACK, FALLBACK_FEATURES, FALLBACK_EXTRA)),
    }
    build_font("FontFallbackClusterSecond.ttf", SECOND, SECOND_FEATURES)

    rows = []
    for case, clusters in CASES:
        text = [c for cluster in clusters for c in cluster]
        rows.append([case, "".join(map(chr, text)), len(clusters), shape(fonts, text, font_runs(clusters))])

    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
