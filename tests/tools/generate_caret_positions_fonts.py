#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds CaretPositions.ttf and CaretPositionsNoCarets.ttf, the fonts that LaidOutText.GetCaretPosition is tested with
(issue #299, part C of #262).

Usage (from the repository root, fontTools 4.68 or later):

    python tests/tools/generate_caret_positions_fonts.py

Both fonts have the same glyphs, 1000 units to the em, and the same GSUB `liga` feature. Only CaretPositions.ttf has a
GDEF ligature caret list. Each glyph is a box 700 units high, so the vertical origin of a glyph is 700, as vmtx has a top
side bearing of 0.

* `a`, `b`, `c`: 600 wide, 1000 high.
* `f`, `i`: 350 and 300 wide, 1000 high. `f f i` forms `f_f_i`, 1000 wide and 3000 high, which has the carets 300 and 600
  where an even split gives 333.3 and 666.7. U+0301 is a mark of no width.
* `alef`, `bet`, `gimel`, `dalet`, `he`: 500, 550, 450, 500 and 500 wide, 1000 high. `dalet he` forms `dalet_he`, 1000 wide
  and 2000 high, which has the caret 400 where an even split gives 500. The two are in the order of the text, so in a
  right-to-left run the `dalet` is at the right.
* `sheva` (U+05B0) is a mark of no width. `dalet sheva he` forms `dalet_he` and leaves the mark after it, as a ligature
  that ignores marks does in Arabic for lam, fatha and alef.
* `x` (U+0078) is 400 wide and `liga` deletes it, as a font does for a character that it drops.
* `y`, `z` (U+0079, U+007A): 500 and 400 wide. `y z` forms `y_z`, 800 wide and 2000 high. Its outline has a point at
  (300, 250), and its only caret is the format 2 caret at that point, which is at 300 units across and 450 units below the
  vertical origin, where an even split gives 400 and 1000.
* U+0020: 300 wide.

A caret in the font is a coordinate of its glyph, and the y axis of the glyph grows upward. The tests read the vertical
caret of a glyph as the distance below its vertical origin, 700 minus the coordinate.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "PinataLabs.Typography.Tests", "Fonts")

HEIGHT = 700
ASCENT = 800
DESCENT = -200

CODE_POINTS = {
    0x20: "space",
    0x61: "a",
    0x62: "b",
    0x63: "c",
    0x66: "f",
    0x69: "i",
    0x301: "acute",
    0x78: "x",
    0x79: "y",
    0x7A: "z",
    0x5B0: "sheva",
    0x5D0: "alef",
    0x5D1: "bet",
    0x5D2: "gimel",
    0x5D3: "dalet",
    0x5D4: "he",
}

# The advance width and the advance height of each glyph.
ADVANCES = {
    ".notdef": (500, 1000),
    "space": (300, 1000),
    "a": (600, 1000),
    "b": (600, 1000),
    "c": (600, 1000),
    "f": (350, 1000),
    "i": (300, 1000),
    "acute": (0, 0),
    "alef": (500, 1000),
    "bet": (550, 1000),
    "gimel": (450, 1000),
    "dalet": (500, 1000),
    "he": (500, 1000),
    "sheva": (0, 0),
    "x": (400, 1000),
    "y": (500, 1000),
    "z": (400, 1000),
    "y_z": (800, 2000),
    "f_f_i": (1000, 3000),
    "dalet_he": (1000, 2000),
}

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem hebr dflt;

lookup ligatures {
    sub f f i by f_f_i;
    sub y z by y_z;
} ligatures;

lookup deletion {
    sub x by NULL;
} deletion;

lookup ligaturesIgnoringMarks {
    lookupflag IgnoreMarks;
    sub dalet he by dalet_he;
} ligaturesIgnoringMarks;

feature liga {
    lookup ligatures;
    lookup deletion;
    lookup ligaturesIgnoringMarks;
} liga;

table GDEF {
    GlyphClassDef [space a b c f i x y z alef bet gimel dalet he], [f_f_i dalet_he y_z], [acute sheva], ;
%s
} GDEF;
"""

CARETS = """    LigatureCaretByPos f_f_i 300 600;
    LigatureCaretByPos dalet_he 400;
    LigatureCaretByIndex y_z 1;"""


def box(width, name=None):
    pen = TTGlyphPen(None)
    if name == "y_z":
        pen.moveTo((0, 0))
        pen.lineTo((300, 250))
        pen.lineTo((0, HEIGHT))
        pen.lineTo((width, HEIGHT))
        pen.lineTo((width, 0))
        pen.closePath()
    elif width > 0:
        pen.moveTo((0, 0))
        pen.lineTo((0, HEIGHT))
        pen.lineTo((width, HEIGHT))
        pen.lineTo((width, 0))
        pen.closePath()
    return pen.glyph()


def build(path, carets):
    names = list(ADVANCES)
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(names)
    builder.setupCharacterMap(CODE_POINTS)
    builder.setupGlyf({name: box(width, name) for name, (width, _) in ADVANCES.items()})
    builder.setupHorizontalMetrics({name: (width, 0) for name, (width, _) in ADVANCES.items()})
    builder.setupHorizontalHeader(ascent=ASCENT, descent=DESCENT)
    builder.setupNameTable({"familyName": "CaretPositions" + ("" if carets else "NoCarets"), "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=ASCENT, sTypoDescender=DESCENT, usWinAscent=ASCENT, usWinDescent=-DESCENT)
    builder.setupPost()
    builder.setupVerticalMetrics({name: (height, 0) for name, (_, height) in ADVANCES.items()})
    builder.setupVerticalHeader(ascent=500, descent=-500)

    font = builder.font
    addOpenTypeFeaturesFromString(font, FEATURES % (CARETS if carets else ""))
    font["head"].created = font["head"].modified = 0
    builder.save(path)


build(os.path.join(FONTS, "CaretPositions.ttf"), carets=True)
build(os.path.join(FONTS, "CaretPositionsNoCarets.ttf"), carets=False)
