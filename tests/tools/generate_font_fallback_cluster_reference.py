#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds the FontFallbackCluster fonts and writes FontFallbackCluster.harfbuzz.json, which glyphs HarfBuzz gives when
a fallback font draws a whole grapheme cluster (issue #216), and when a ligature of the font of the text joins a grapheme
cluster with a missing mark to another (issue #225).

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

FontFallbackClusterLigature.ttf is a font of the text that has a, b, ZWNJ and space, and ligates a and b past marks. It
has no GDEF table, so the .notdef of a mark that it lacks is a mark. FontFallbackClusterLigatureFallback.ttf has five
letters that no case uses, so that its glyph IDs differ from those of the font of the text, then the acute, space, b
and a, and a mark-to-base lookup for the acute on a and b. Each case shapes the grapheme clusters of each font alone,
so no ligature joins a grapheme cluster of one font to one of another.

* LigatureOverMissingMark: a, the acute and b, with FontFallbackClusterFallback.ttf, which lacks a. No font has the
  grapheme cluster of a and the acute, so a takes the font of the text, the acute the fallback font and b the font
  of the text, each in its own buffer.
* LigatureOverMissingMarkOfWholeFallback: a, the acute and b. The fallback font draws a and the acute.
* LigatureBeforeZwnj: a, then b, ZWNJ and the acute, one grapheme cluster. ZWNJ starts a cluster of HarfBuzz inside
  that grapheme cluster. The fallback font draws it, and the font of the text draws a.
* LigatureBeforeZwnjAlone: a, b and ZWNJ. As a control, the font of the text draws them all.

UprightMarkOnFallbackBase is vertical mixed text (issue #228): U+30FC and the circumflex, one grapheme cluster, with
VerticalMarks.ttf as the font of the text and NotoSansKR-Regular.otf as the fallback font. VerticalMarks.ttf, which
generate_vertical_marks_reference.py builds, has the circumflex and lacks U+30FC, and NotoSansKR has U+30FC, with a vert
form, and lacks the circumflex. The grapheme cluster is upright, so the caller shapes both of its runs top to bottom
("ttb"), the circumflex alone in a buffer of the font of the text. UprightAdvanceOnFallbackBase is the same with
VerticalMarksUprightClusters.ttf as the font of the text and two tildes U+0303, which that font makes a base and adds
400 to the advance of, so each tilde keeps an advance down the column (issue #233). The other cases are horizontal ("ltr").

Each case is the grapheme clusters of its text. The text is shaped as the runs of the caller, in a buffer for each
run of grapheme clusters that one font draws. As a control, the grapheme clusters that the font of the text has whole
are shaped too: the heart alone, ka and virama, and a and the acute stay with the font of the text. Each row holds the
case, the text, the number of grapheme clusters of the text, the glyph ID, x and y of each glyph, the font of the
text and the fallback fonts, and the direction. A "ttb" row gives where HarfBuzz puts the horizontal origin of each
glyph, from the middle of the column at its top, with y up.
FontFallbackClusterTests reads it. The output is deterministic for one HarfBuzz version. The reference records the
version that wrote it.
"""

import os

import uharfbuzz as hb
from fontTools.ttLib import TTFont

from harfbuzz_reference import FONTS, build_font, load_font, write_reference

REFERENCE = os.path.join(FONTS, "FontFallbackCluster.harfbuzz.json")

PRIMARY = [0x0020, 0x0061, 0x0301, 0x0302, 0x2764, 0x200D, 0x0915, 0x094D]
FALLBACK = [0x0078, 0x0079, 0x1F525, 0xFE0F, 0x200D, 0x2764, 0x0937, 0x0915, 0x094D, 0x0301, 0x0020]
FALLBACK_EXTRA = ["u2764_uFE0F_u200D_u1F525", "u0915.half"]
SECOND = [0x0079, 0x0302, 0x007A]
LIGATURE = [0x0061, 0x0062, 0x200C, 0x0020]
LIGATURE_EXTRA = ["u0061_u0062"]
LIGATURE_FALLBACK = [0x0078, 0x0079, 0x007A, 0x0077, 0x0076, 0x0301, 0x0020, 0x0062, 0x0061]

# The default-ignorable characters of the cases, which HarfBuzz hides in a font that lacks them.
IGNORABLE = [0x200C, 0x200D, 0xFE0F]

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

# Ligates a and b past marks. Without a GDEF table, the .notdef of a mark that the font lacks is a mark too.
LIGATURE_FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;

feature liga {
    lookupflag IgnoreMarks;
    sub u0061 u0062 by u0061_u0062;
} liga;
"""

LIGATURE_FALLBACK_FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;

table GDEF {
    GlyphClassDef [u0061 u0062], , [u0301], ;
} GDEF;

markClass u0301 <anchor 0 500> @ACUTE;

feature mark {
    pos base [u0061 u0062] <anchor 300 700> mark @ACUTE;
} mark;
"""

# The file of each font.
FONT_FILES = {
    "primary": "FontFallbackCluster.ttf",
    "fallback": "FontFallbackClusterFallback.ttf",
    "ligature": "FontFallbackClusterLigature.ttf",
    "ligatureFallback": "FontFallbackClusterLigatureFallback.ttf",
    "verticalMarks": "VerticalMarks.ttf",
    "notoSansKR": "NotoSansKR-Regular.otf",
    "uprightClusters": "VerticalMarksUprightClusters.ttf",
}

# The case, the font of the text and the fallback fonts, the grapheme clusters of its text, and the direction.
CASES = [
    ("HeartOnFire", ["primary", "fallback"], [[0x2764, 0xFE0F, 0x200D, 0x1F525]], "ltr"),
    ("Conjunct", ["primary", "fallback"], [[0x0915, 0x094D, 0x200D, 0x0937]], "ltr"),
    ("MissingBase", ["primary", "fallback"], [[0x0078, 0x0301]], "ltr"),
    ("BetweenLetters", ["primary", "fallback"], [[0x0061], [0x0078, 0x0301], [0x0061]], "ltr"),
    ("HeartAlone", ["primary", "fallback"], [[0x2764]], "ltr"),
    ("ViramaAlone", ["primary", "fallback"], [[0x0915, 0x094D]], "ltr"),
    ("OwnBase", ["primary", "fallback"], [[0x0061, 0x0301]], "ltr"),
    ("LigatureOverMissingMark", ["ligature", "fallback"], [[0x0061, 0x0301], [0x0062]], "ltr"),
    ("LigatureOverMissingMarkOfWholeFallback", ["ligature", "ligatureFallback"], [[0x0061, 0x0301], [0x0062]], "ltr"),
    ("LigatureBeforeZwnj", ["ligature", "ligatureFallback"], [[0x0061], [0x0062, 0x200C, 0x0301]], "ltr"),
    ("LigatureBeforeZwnjAlone", ["ligature", "ligatureFallback"], [[0x0061], [0x0062, 0x200C]], "ltr"),
    ("UprightMarkOnFallbackBase", ["verticalMarks", "notoSansKR"], [[0x30FC, 0x0302]], "ttb"),
    ("UprightAdvanceOnFallbackBase", ["uprightClusters", "notoSansKR"], [[0x30FC, 0x0303, 0x0303]], "ttb"),
]


def font_runs(chain, clusters, code_points):
    """Gives the start, the end and the font of each run of characters that one font draws. A grapheme cluster takes
    the first font that has each of its characters, other than the default-ignorable ones. When no font has them all,
    each character takes the first font that has it, and a default-ignorable one the font of the character before it."""
    def first_font(cluster_code_points):
        return next((name for name in chain
                     if all(c in code_points[name] or c in IGNORABLE for c in cluster_code_points)), None)

    fonts = []
    for cluster in clusters:
        font = first_font(cluster)
        fonts += [font] * len(cluster) if font else [first_font([c]) or fonts[-1] for c in cluster]

    runs = []
    for index, font in enumerate(fonts):
        if runs and runs[-1][2] == font:
            runs[-1][1] = index + 1
        else:
            runs.append([index, index + 1, font])
    return runs


def build_font_without_gdef(file_name, code_points, features, extra_glyphs):
    path = build_font(file_name, code_points, features, extra_glyphs)
    font = TTFont(path)
    if "GDEF" in font:
        del font["GDEF"]
        font.save(path)
    return path


def shape(fonts, code_points, runs, direction):
    """Shapes each run in a buffer of its font, with the rest of the text as context, and gives the glyph ID, x and y
    of each glyph, in units of an em of 1000 from the start of the line."""
    glyphs = []
    x = y = 0
    for start, end, font in runs:
        buffer = hb.Buffer()
        buffer.add_codepoints(code_points, start, end - start)
        buffer.guess_segment_properties()
        buffer.direction = direction
        hb.shape(fonts[font], buffer)
        for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
            glyphs.append([info.codepoint, x + position.x_offset, y + position.y_offset])
            x += position.x_advance
            y += position.y_advance
    return glyphs


def main():
    fonts = {
        "primary": load_font(build_font("FontFallbackCluster.ttf", PRIMARY, LANGUAGES)),
        "fallback": load_font(build_font("FontFallbackClusterFallback.ttf", FALLBACK, FALLBACK_FEATURES, FALLBACK_EXTRA)),
        "ligature": load_font(build_font_without_gdef("FontFallbackClusterLigature.ttf", LIGATURE, LIGATURE_FEATURES, LIGATURE_EXTRA)),
        "ligatureFallback": load_font(build_font("FontFallbackClusterLigatureFallback.ttf", LIGATURE_FALLBACK, LIGATURE_FALLBACK_FEATURES)),
        "verticalMarks": load_font(os.path.join(FONTS, "VerticalMarks.ttf")),
        "notoSansKR": load_font(os.path.join(FONTS, "NotoSansKR-Regular.otf")),
        "uprightClusters": load_font(os.path.join(FONTS, "VerticalMarksUprightClusters.ttf")),
    }
    build_font("FontFallbackClusterSecond.ttf", SECOND, SECOND_FEATURES)

    code_points = {}
    for name, font in fonts.items():
        # FontFallbackClusterTests lays the text out at a size that keeps an em of 1000 units unscaled.
        font.scale = (1000, 1000)
        code_points[name] = set(TTFont(os.path.join(FONTS, FONT_FILES[name])).getBestCmap())

    rows = []
    for case, chain, clusters, direction in CASES:
        text = [c for cluster in clusters for c in cluster]
        files = [FONT_FILES[name] for name in chain]
        glyphs = shape(fonts, text, font_runs(chain, clusters, code_points), direction)
        rows.append([case, "".join(map(chr, text)), len(clusters), glyphs, files, direction])

    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
