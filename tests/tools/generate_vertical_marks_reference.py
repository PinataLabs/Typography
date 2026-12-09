#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds the VerticalMarks fonts and writes a HarfBuzz reference for each, the glyphs that HarfBuzz gives for marks that
GPOS attaches in horizontal and in vertical text (issue #217), for marks that it places itself in a font without GPOS
(issue #225), and for the vertical origins of fonts without vmtx and of a variable font with VORG (issue #227).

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

VerticalMarksWithoutVmtx.ttf and VerticalMarksCffWithoutVmtx.otf have no vhea or vmtx table, so HarfBuzz centres the
box of each glyph between the ascender and the descender. VerticalMarksCff2.otf is a CFF2 variable font with VORG, built
from a regular and a bold master whose VORG origins and advance heights differ, so that its VVAR has a vertical origin
map. Its rows are shaped at three weights, and each ends with the variations of its instance.

VerticalMarksUprightClusters.ttf has an ideograph and four combining marks after it, one grapheme cluster that is
upright in vertical mixed text, though each mark is sideways on its own (issue #233). Its GDEF table makes the
circumflex U+0302 a mark and the others bases, so that HarfBuzz keeps their advances, which are not zero along either
line. `vert` substitutes the circumflex, `mark` attaches it, adds 400 to the advances of the grave U+0300 and the tilde U+0303
and attaches a chain of acutes U+0301 cursively, and a `kern` table kerns two tildes. HarfBuzz applies the `kern` table in
horizontal text only. `mark` also adds to both advances of U+4E8C before two circumflexes. HarfBuzz adds to the advance
along the line only, so the circumflexes do not move across it.

VerticalMarksCursive.ttf chains ideographs, Hebrew letters and Arabic letters with cursive lookups, among glyphs whose
vertical origins differ (issue #237). HarfBuzz shapes a bottom-to-top buffer top to bottom with its glyphs in reverse,
so there the exit anchor of a glyph joins the entry anchor of the glyph before it in the text. The Hebrew and Arabic
texts are also shaped right to left in horizontal text ("rtl").

VerticalMarksBottomToTop.ttf has Hebrew and Arabic letters with lookups whose result depends on the order of the
glyphs: a ligature, a contextual substitution, a pair adjustment, a contextual adjustment, marks on the components of
a ligature, a multiple substitution, and the joining forms of Arabic (issue #242). HarfBuzz turns a bottom-to-top buffer top to bottom before
GSUB and GPOS (`hb_ensure_native_direction`), so each lookup sees the last letter of the text first, and each letter
keeps its marks after it. HarfBuzz gives the joining forms in that order too.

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
from fontTools import varLib
from fontTools.designspaceLib import AxisDescriptor, DesignSpaceDocument, SourceDescriptor
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.t2CharStringPen import T2CharStringPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import newTable
from fontTools.ttLib.tables._k_e_r_n import KernTable_format_0

from harfbuzz_reference import FONTS, load_font, write_reference

# The fonts and what each has: a VORG table, vhea and vmtx tables, and GPOS.
FONTS_TO_BUILD = {
    "VerticalMarks.ttf": {},
    "VerticalMarksCff.otf": {"vorg": True},
    "VerticalMarksWithoutGpos.ttf": {"gpos": False},
    "VerticalMarksWithoutVmtx.ttf": {"vmtx": False},
    "VerticalMarksCffWithoutVmtx.otf": {"vmtx": False},
}
VARIABLE_FONT = "VerticalMarksCff2.otf"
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
# What the bold master of VerticalMarksCff2.otf adds to the VORG origins, to their default and to the advance heights. The
# deltas are even, so that half of each is a whole unit.
BOLD_ORIGIN_DELTAS = {"u4E00": 120, "u0302": -80, "u0323": 40, "u4E09": -60, "u0304": 100}
BOLD_DEFAULT_ORIGIN_DELTA = -140
BOLD_HEIGHT_DELTA = 200
# The weights at which VerticalMarksCff2.otf is shaped. HarfBuzz adds the VVAR origin deltas at an instance other than the
# default only.
VARIABLE_WEIGHTS = [100, 500, 900]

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

UPRIGHT_CLUSTERS_FONT = "VerticalMarksUprightClusters.ttf"
# As GLYPHS, for VerticalMarksUprightClusters.ttf.
UPRIGHT_CLUSTERS_GLYPHS = {
    "u4E8C": (1900, (150, -200, 1750, 1500), 1700, 100),
    "u0302": (0, (-200, 1700, 200, 1900), 0, -1700),
    "u0300": (600, (100, 200, 500, 700), 900, 300),
    "u0301": (700, (100, 200, 600, 700), 1100, 250),
    "u0303": (800, (100, 300, 700, 600), 1000, 200),
    "u0302.vert": (0, (-300, 1700, 300, 1800), 0, -1700),
}
UPRIGHT_CLUSTERS_KERNING = {("u0303", "u0303"): -500}

UPRIGHT_CLUSTERS_FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;

table GDEF {
    GlyphClassDef [u4E8C u0300 u0301 u0303], , [u0302 u0302.vert], ;
} GDEF;

feature vert {
    sub u0302 by u0302.vert;
} vert;

markClass [u0302 u0302.vert] <anchor 100 300> @TOP;

feature mark {
    lookup MARK_TO_BASE {
        pos base u4E8C <anchor 400 1500> mark @TOP;
    } MARK_TO_BASE;
    lookup ADVANCE {
        pos [u0300 u0303] <0 0 400 400>;
    } ADVANCE;
    lookup CURSIVE {
        pos cursive u0301 <anchor 300 200> <anchor 500 -400>;
    } CURSIVE;
    lookup BASE_ADVANCE {
        pos u4E8C' <0 0 120 160> [u0302 u0302.vert] [u0302 u0302.vert];
    } BASE_ADVANCE;
} mark;
"""

CURSIVE_FONT = "VerticalMarksCursive.ttf"
# As GLYPHS, for VerticalMarksCursive.ttf.
CURSIVE_GLYPHS = {
    "u05D1": (1200, (100, 0, 1100, 1000), 1300, 200),
    "u05D2": (900, (100, 0, 800, 1000), 1100, 300),
    "u05D3": (1100, (100, 0, 1000, 1000), 1500, 100),
    "u0628": (1300, (100, -200, 1200, 600), 1400, 250),
    "u062A": (1000, (100, -200, 900, 600), 1200, 350),
    "u062B": (1500, (100, -200, 1400, 600), 1600, 150),
    "u4E00": (1800, (100, 0, 1700, 1400), 1500, 200),
    "u4E8C": (1900, (150, -200, 1750, 1500), 1700, 100),
    "u4E09": (2001, (100, 0, 1300, 1400), 1600, 150),
    "u4E03": (1600, (100, 0, 1500, 1400), 1800, 250),
    "u4E07": (2200, (100, -100, 2100, 1400), 1400, 100),
    "u4E08": (1400, (100, 0, 1300, 1300), 1900, 300),
}

# Each entry and exit anchor is off both axes, so that a chain moves its glyphs along the line and across it. HarfBuzz
# applies `curs` in horizontal text only, so `mark` holds the lookups. The Arabic lookup has the RightToLeft flag. In
# U+4E03 U+4E07 U+4E08, the lookup with the RightToLeft flag attaches U+4E07 to U+4E08 after the first lookup attached
# U+4E08 to U+4E07 and U+4E07 to U+4E03, so HarfBuzz reverses the chain and separates U+4E08 from U+4E07.
CURSIVE_FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;
languagesystem hebr dflt;
languagesystem arab dflt;

feature mark {
    script hani;
    lookup IDEOGRAPH_CURSIVE {
        pos cursive u4E00 <anchor 900 1500> <anchor 600 -100>;
        pos cursive u4E8C <anchor 1000 1600> <anchor 1100 -300>;
        pos cursive u4E09 <anchor 800 1450> <anchor 700 -50>;
        pos cursive u4E03 <anchor 700 1550> <anchor 900 -150>;
        pos cursive u4E07 <anchor 1300 1450> <anchor 800 -250>;
        pos cursive u4E08 <anchor 600 1350> <anchor 500 -100>;
    } IDEOGRAPH_CURSIVE;
    lookup IDEOGRAPH_REATTACH {
        lookupflag RightToLeft;
        pos cursive u4E07 <anchor NULL> <anchor 1500 -350>;
        pos cursive u4E08 <anchor 400 1250> <anchor NULL>;
    } IDEOGRAPH_REATTACH;
    script hebr;
    lookup HEBREW_CURSIVE {
        pos cursive u05D1 <anchor 1100 300> <anchor 100 -200>;
        pos cursive u05D2 <anchor 850 -100> <anchor 50 250>;
        pos cursive u05D3 <anchor 1000 150> <anchor 200 -350>;
    } HEBREW_CURSIVE;
    script arab;
    lookup ARABIC_CURSIVE {
        lookupflag RightToLeft;
        pos cursive u0628 <anchor 1250 200> <anchor 50 -150>;
        pos cursive u062A <anchor 950 -250> <anchor 0 300>;
        pos cursive u062B <anchor 1450 100> <anchor 150 -300>;
    } ARABIC_CURSIVE;
} mark;
"""

# The texts of VerticalMarksCursive.ttf. The ideographs are shaped in horizontal and in vertical text. The Hebrew and
# Arabic texts are shaped right to left in horizontal text, as a control, and from the bottom of the column to its top.
CURSIVE_CASES = [
    ("IdeographCursiveChainOfThree", [0x4E00, 0x4E8C, 0x4E09]),
    ("IdeographCursiveChainReattached", [0x4E03, 0x4E07, 0x4E08]),
]
RIGHT_TO_LEFT_CURSIVE_CASES = [
    ("HebrewCursiveChain", [0x05D1, 0x05D1, 0x05D1]),
    ("HebrewCursiveChainOfThree", [0x05D1, 0x05D2, 0x05D3]),
    ("ArabicCursiveChain", [0x0628, 0x0628, 0x0628]),
    ("ArabicCursiveChainOfThree", [0x0628, 0x062A, 0x062B]),
]

BOTTOM_TO_TOP_FONT = "VerticalMarksBottomToTop.ttf"
# As GLYPHS, for VerticalMarksBottomToTop.ttf.
BOTTOM_TO_TOP_GLYPHS = {
    "u05D1": (1200, (100, 0, 1100, 1000), 1300, 200),
    "u05D2": (900, (100, 0, 800, 1000), 1100, 300),
    "u05D3": (1100, (100, 0, 1000, 1000), 1500, 100),
    "u05B4": (0, (-700, -300, -500, -100), 0, 400),
    "u05B7": (0, (-800, -350, -400, -250), 0, 450),
    "u05D1_u05D2": (2100, (100, 0, 2000, 1000), 1700, 150),
    "u05D3.alt": (1150, (100, 0, 1050, 1100), 1450, 50),
    "u05D4": (1000, (100, 0, 900, 1000), 1250, 180),
    "u0627": (500, (100, 0, 400, 1400), 1600, 100),
    "u0628": (1300, (100, -200, 1200, 600), 1400, 250),
    "u062A": (1000, (100, -200, 900, 600), 1200, 350),
    "u062B": (1500, (100, -200, 1400, 600), 1600, 150),
    "u0627.fina": (550, (100, 0, 450, 1400), 1650, 120),
    "u0628.init": (700, (100, -200, 600, 600), 1000, 260),
    "u0628.medi": (750, (100, -200, 650, 600), 1050, 270),
    "u0628.fina": (1350, (100, -200, 1250, 600), 1450, 280),
    "u062A.init": (600, (100, -200, 500, 600), 900, 360),
    "u062A.medi": (650, (100, -200, 550, 600), 950, 370),
    "u062A.fina": (1050, (100, -200, 950, 600), 1250, 380),
    "u062B.init": (800, (100, -200, 700, 600), 1100, 160),
    "u062B.medi": (850, (100, -200, 750, 600), 1150, 170),
    "u062B.fina": (1550, (100, -200, 1450, 600), 1650, 180),
}

# Each lookup matches two glyphs in one order only. HarfBuzz applies `kern` in horizontal text only, so `mark` holds the
# adjustments, whose values move a glyph along the line and across it and change both of its advances.
BOTTOM_TO_TOP_FEATURES = """
languagesystem DFLT dflt;
languagesystem hebr dflt;
languagesystem arab dflt;

feature ccmp {
    script hebr;
    lookup HEBREW_LIGATURE {
        lookupflag IgnoreMarks;
        sub u05D1 u05D2 by u05D1_u05D2;
    } HEBREW_LIGATURE;
    lookup HEBREW_CONTEXT {
        lookupflag 0;
        sub u05D3' u05D1 by u05D3.alt;
    } HEBREW_CONTEXT;
    lookup HEBREW_MULTIPLE {
        sub u05D4 by u05D2 u05D3;
    } HEBREW_MULTIPLE;
} ccmp;

feature init {
    script arab;
    sub u0628 by u0628.init;
    sub u062A by u062A.init;
    sub u062B by u062B.init;
} init;

feature medi {
    script arab;
    sub u0628 by u0628.medi;
    sub u062A by u062A.medi;
    sub u062B by u062B.medi;
} medi;

feature fina {
    script arab;
    sub u0627 by u0627.fina;
    sub u0628 by u0628.fina;
    sub u062A by u062A.fina;
    sub u062B by u062B.fina;
} fina;

markClass u05B4 <anchor -600 -100> @BOTTOM;
markClass u05B7 <anchor -600 -250> @BOTTOM;

feature mark {
    script hebr;
    lookup HEBREW_PAIR {
        pos u05D2 u05D3 <30 40 -200 -300>;
    } HEBREW_PAIR;
    lookup HEBREW_CONTEXT_ADJUSTMENT {
        pos u05D1' <50 60 100 150> u05D1;
    } HEBREW_CONTEXT_ADJUSTMENT;
    lookup HEBREW_MARK_TO_BASE {
        pos base u05D1 <anchor 650 -50> mark @BOTTOM;
        pos base u05D2 <anchor 450 -80> mark @BOTTOM;
    } HEBREW_MARK_TO_BASE;
    lookup HEBREW_MARK_TO_LIGATURE {
        pos ligature u05D1_u05D2 <anchor 600 -60> mark @BOTTOM
            ligComponent <anchor 1600 -120> mark @BOTTOM;
    } HEBREW_MARK_TO_LIGATURE;
} mark;
"""

# The texts of VerticalMarksBottomToTop.ttf, which are shaped right to left in horizontal text, as a control, and from
# the bottom of the column to its top. A lookup that matches a text in one of the two matches its reverse in the other.
BOTTOM_TO_TOP_SHAPING_CASES = [
    ("LigatureInTextOrder", [0x05D1, 0x05D2]),
    ("LigatureAgainstTextOrder", [0x05D2, 0x05D1]),
    ("ContextualSubstitutionInTextOrder", [0x05D3, 0x05D1]),
    ("ContextualSubstitutionAgainstTextOrder", [0x05D1, 0x05D3]),
    ("PairAdjustmentInTextOrder", [0x05D2, 0x05D3]),
    ("PairAdjustmentAgainstTextOrder", [0x05D3, 0x05D2]),
    ("ContextualAdjustment", [0x05D1, 0x05D1]),
    ("ContextualAdjustmentOfThree", [0x05D1, 0x05D1, 0x05D3]),
    ("MarkOnBase", [0x05D2, 0x05B4, 0x05D3]),
    ("MarksOnLigatureInTextOrder", [0x05D1, 0x05B4, 0x05D2, 0x05B7]),
    ("MarksOnLigatureAgainstTextOrder", [0x05D2, 0x05B4, 0x05D1, 0x05B7]),
    ("MultipleSubstitutionBeforeLetter", [0x05D4, 0x05D1]),
    ("MultipleSubstitutionAfterLetter", [0x05D1, 0x05D4]),
    ("MultipleSubstitutionWithMark", [0x05D4, 0x05B4, 0x05D1]),
    ("ArabicJoiningOfThree", [0x0628, 0x062A, 0x062B]),
    ("ArabicJoiningAfterAlef", [0x0627, 0x0628]),
    ("ArabicJoiningBeforeAlef", [0x0628, 0x0627]),
    ("ArabicJoiningAroundAlef", [0x062A, 0x0627, 0x062B, 0x0628]),
]

UPRIGHT_CLUSTERS_CASES = [
    ("VertOnMarkOfUprightCluster", [0x4E8C, 0x0302]),
    ("AdvanceOfUprightCluster", [0x4E8C, 0x0300, 0x4E8C]),
    ("CursiveInUprightCluster", [0x4E8C, 0x0301, 0x0301, 0x0301]),
    ("KernInUprightCluster", [0x4E8C, 0x0303, 0x0303, 0x4E8C]),
    ("AdvanceOfBaseBeforeMarks", [0x4E8C, 0x0302, 0x0302]),
]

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


def build_master(file_name, vorg=False, vmtx=True, gpos=True, origin_deltas=None, default_origin_delta=0, height_delta=0):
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
    if vorg:
        deltas = origin_deltas or {}
        table = newTable("VORG")
        table.majorVersion, table.minorVersion = 1, 0
        table.defaultVertOriginY = VORG_DEFAULT_ORIGIN + default_origin_delta
        table.VOriginRecords = {n: y + deltas.get(n, 0) for n, y in VORG_ORIGINS.items()}
        table.numVertOriginYMetrics = len(VORG_ORIGINS)
        builder.font["VORG"] = table
    builder.setupHorizontalMetrics({".notdef": (1000, 0), **{n: (g[0], g[1][0]) for n, g in GLYPHS.items()}})
    builder.setupHorizontalHeader(ascent=1600, descent=-400)
    if vmtx:
        heights = {n: (g[2] + height_delta if g[2] else 0, g[3]) for n, g in GLYPHS.items()}
        builder.setupVerticalMetrics({".notdef": (UNITS_PER_EM, 0), **heights})
        builder.setupVerticalHeader(ascent=1000, descent=-1000)
    builder.setupNameTable({"familyName": family, "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=1600, sTypoDescender=-400, usWinAscent=1600, usWinDescent=400)
    builder.setupPost(keepGlyphNames=False)
    addOpenTypeFeaturesFromString(builder.font, FEATURES if gpos else FEATURES_WITHOUT_GPOS)
    return builder.font


def build_box_font(file_name, glyph_metrics):
    """Builds a TrueType font with a box for each glyph and the metrics of GLYPHS, without features."""
    builder = FontBuilder(UNITS_PER_EM, isTTF=True)
    builder.setupGlyphOrder([".notdef"] + list(glyph_metrics))
    builder.setupCharacterMap({int(n[1:], 16): n for n in glyph_metrics if "." not in n and "_" not in n})
    glyphs = {".notdef": TTGlyphPen(None).glyph()}
    for glyph_name, (_, box, _, _) in glyph_metrics.items():
        pen = TTGlyphPen(None)
        draw_box(pen, box)
        glyphs[glyph_name] = pen.glyph()
    builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics({".notdef": (1000, 0), **{n: (g[0], g[1][0]) for n, g in glyph_metrics.items()}})
    builder.setupHorizontalHeader(ascent=1600, descent=-400)
    builder.setupVerticalMetrics({".notdef": (UNITS_PER_EM, 0), **{n: (g[2], g[3]) for n, g in glyph_metrics.items()}})
    builder.setupVerticalHeader(ascent=1000, descent=-1000)
    builder.setupNameTable({"familyName": os.path.splitext(file_name)[0], "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=1600, sTypoDescender=-400, usWinAscent=1600, usWinDescent=400)
    builder.setupPost(keepGlyphNames=False)
    return builder


def build_cursive_font():
    builder = build_box_font(CURSIVE_FONT, CURSIVE_GLYPHS)
    addOpenTypeFeaturesFromString(builder.font, CURSIVE_FEATURES)
    return builder.font


def build_bottom_to_top_font():
    builder = build_box_font(BOTTOM_TO_TOP_FONT, BOTTOM_TO_TOP_GLYPHS)
    addOpenTypeFeaturesFromString(builder.font, BOTTOM_TO_TOP_FEATURES)
    return builder.font


def build_upright_clusters_font():
    builder = build_box_font(UPRIGHT_CLUSTERS_FONT, UPRIGHT_CLUSTERS_GLYPHS)
    kerning = KernTable_format_0()
    kerning.version, kerning.format, kerning.coverage, kerning.tupleIndex = 0, 0, 1, 0
    kerning.kernTable = dict(UPRIGHT_CLUSTERS_KERNING)
    kern = newTable("kern")
    kern.version, kern.kernTables = 0, [kerning]
    builder.font["kern"] = kern
    addOpenTypeFeaturesFromString(builder.font, UPRIGHT_CLUSTERS_FEATURES)
    return builder.font


def save(font, file_name):
    path = os.path.join(FONTS, file_name)
    font.save(path)
    return path


def build_variable_font():
    """Builds VerticalMarksCff2.otf from a regular and a bold master that differ in their VORG origins and advance heights,
    so that its VVAR has a vertical origin map (issue #227)."""
    document = DesignSpaceDocument()
    axis = AxisDescriptor()
    axis.name, axis.tag = "Weight", "wght"
    axis.minimum, axis.default, axis.maximum = 100, 100, 900
    document.addAxis(axis)
    masters = [
        (100, build_master(VARIABLE_FONT, vorg=True)),
        (900, build_master(VARIABLE_FONT, vorg=True, origin_deltas=BOLD_ORIGIN_DELTAS,
                           default_origin_delta=BOLD_DEFAULT_ORIGIN_DELTA, height_delta=BOLD_HEIGHT_DELTA)),
    ]
    for index, (weight, master) in enumerate(masters):
        source = SourceDescriptor()
        source.name = source.styleName = "master%d" % index
        source.location = {"Weight": weight}
        source.font = master
        document.addSource(source)
    font, _, _ = varLib.build(document)
    return save(font, VARIABLE_FONT)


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


def shape_cases(font, cases_by_directions=((CASES, ("ltr", "ttb")), (BOTTOM_TO_TOP_CASES, ("btt",))), **header):
    rows = []
    for cases, directions in cases_by_directions:
        for case, code_points in cases:
            text = "".join(map(chr, code_points))
            for direction in directions:
                rows.append([case, text, direction, shape(font, code_points, direction), *header.values()])
    return rows


def main():
    for file_name, options in FONTS_TO_BUILD.items():
        font = load_font(save(build_master(file_name, **options), file_name))
        write_reference(os.path.join(FONTS, os.path.splitext(file_name)[0] + ".harfbuzz.json"), shape_cases(font))

    font = load_font(save(build_upright_clusters_font(), UPRIGHT_CLUSTERS_FONT))
    rows = shape_cases(font, ((UPRIGHT_CLUSTERS_CASES, ("ltr", "ttb")),))
    write_reference(os.path.join(FONTS, os.path.splitext(UPRIGHT_CLUSTERS_FONT)[0] + ".harfbuzz.json"), rows)

    font = load_font(save(build_cursive_font(), CURSIVE_FONT))
    rows = shape_cases(font, ((CURSIVE_CASES, ("ltr", "ttb")), (RIGHT_TO_LEFT_CURSIVE_CASES, ("rtl", "btt"))))
    write_reference(os.path.join(FONTS, os.path.splitext(CURSIVE_FONT)[0] + ".harfbuzz.json"), rows)

    font = load_font(save(build_bottom_to_top_font(), BOTTOM_TO_TOP_FONT))
    rows = shape_cases(font, ((BOTTOM_TO_TOP_SHAPING_CASES, ("rtl", "btt")),))
    write_reference(os.path.join(FONTS, os.path.splitext(BOTTOM_TO_TOP_FONT)[0] + ".harfbuzz.json"), rows)

    font = load_font(build_variable_font())
    rows = []
    for weight in VARIABLE_WEIGHTS:
        font.set_variations({"wght": weight})
        rows += shape_cases(font, variations={"wght": weight})
    write_reference(os.path.join(FONTS, os.path.splitext(VARIABLE_FONT)[0] + ".harfbuzz.json"), rows)


if __name__ == "__main__":
    main()
