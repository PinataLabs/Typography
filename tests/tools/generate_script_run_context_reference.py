#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds ScriptRunContext.ttf and writes ScriptRunContext.harfbuzz.json, which lookups HarfBuzz applies across the
boundary of two script runs (issue #194).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_script_run_context_reference.py

A caller of HarfBuzz itemizes text by script and shapes each run in a buffer of its own, with the text around it as
context. A lookup then matches and attaches only glyphs of the run it shapes. The script itemizes each text as the
library does, with `script_runs` of `harfbuzz_reference.py`: a character of the scripts Common, Inherited or Unknown joins the run before it, or the run after it at
the start of the text. Each case of the font has a lookup that applies only when the glyph of the other run is there:

* BrahmiBefore and BrahmiAfter, the probe of the issue: a calt lookup gives Devanagari ka its alternate after Brahmi
  A, and another one before Brahmi A.
* Ligature: an IgnoreMarks lookup ligates Latin a with Greek alpha, with a mark between them that joins the Latin run.
* ContextInput: a context lookup whose input is Latin b and Greek beta.
* ReverseBacktrack: a reverse chaining lookup gives Latin c its alternate after Greek gamma.
* CommonInRun and CommonAtBoundary: exclamation mark is Common. It is in the run of Latin d before it, where a lookup
  matches it, and in the run of Devanagari kha before it, where a lookup that needs Latin e after it does not.
* HanBeforeKana and KanaBeforeHan: Han, Hiragana and Katakana are one run in Japanese text (issue #204), so a kern
  pair of Han U+6F22 and Hiragana U+3042 and a calt lookup that gives Katakana U+30A2 its alternate before Han U+5B57
  apply. Text is Japanese when its language is Japanese, or when it has no language and its paragraph has Hiragana or
  Katakana. In text of the Chinese language they are runs of their own, and neither lookup applies. A run of Han and
  kana has the script Han, so the font gives it its lookups for hani: the kern pair is -100 for hani and -200 for kana.
* HanBeforeProlongedSoundMark: the prolonged sound mark U+30FC is Common and joins the Han run.
* ChineseParagraphBeforeKana, KanaParagraphBeforeChinese and JapaneseParagraphs: a paragraph separator U+2029 ends a
  paragraph, and the Han of a paragraph with no kana is not Japanese, so it is a run of its own. A calt lookup gives
  U+3042 and U+5B57 their alternates after U+6F22 and U+2029 in one run.
* Pair, ChainedBacktrack, ChainedLookahead and ChainedInputPosition: GPOS kerns Latin f before Greek delta, moves
  Latin g after Greek epsilon and h before Greek zeta, and widens n of the input n theta.
* MarkToBase, MarkToMark and MarkToLigature: a Cyrillic mark after a Latin base, a Latin mark, and a Latin ligature.
* Cursive: Latin m and Greek eta join.
* ShrunkInputAtEnd and ShrunkInputBeforeRun: a chained context lookup whose input is Latin o and p, after u, ligates
  them with its first nested lookup, and gives p or Greek omega an alternate with its second, at the second glyph of
  the input. The ligature leaves an input of one glyph, so HarfBuzz skips the second, at the end of the text and before
  the Greek run.
* GrownInput: a context lookup whose input is Latin v and w splits v into v and a tail with its first nested lookup,
  and gives the glyph at index 1 an alternate with its second. HarfBuzz takes the tail for index 1.
* JoinerInput and JoinerPosition: the input of a context lookup names ZWJ, Latin q, ZWJ and r in GSUB and s, ZWJ and t
  in GPOS, and a nested lookup changes the glyph after ZWJ. HarfBuzz changes the first r or t, where the input
  matched, not the one after it (issue #203).
* DirectionChange and DirectionChangePair: a caller also splits text where its direction changes, as the Unicode
  Bidirectional Algorithm resolves it. A digit after a Hebrew letter is a run from left to right in a run from right
  to left. A calt lookup gives Hebrew alef its alternate before digit one, and GPOS moves digit two after Hebrew bet
  (issue #202).
* DirectionPieceScript: the digit three after a Hebrew letter is a run of its own direction, which keeps the script of
  its script run, Hebrew. A calt lookup of the Hebrew script alone gives it its alternate.
* OrientationChange: in vertical text a caller splits text where its orientation changes. Han U+5B57 is upright and
  the hyphen-minus is sideways, so they are a run from top to bottom and a run from left to right. A ccmp lookup gives
  U+5B57 its alternate before the hyphen-minus. HarfBuzz applies calt only to horizontal text.
* MarkOrientation: a mark takes the orientation of its base, as a grapheme cluster does in CSS, so the sideways acute
  after U+5B57 is in its upright run, where a ccmp lookup gives the acute its alternate after U+5B57.
* ZwjOrientation: every character of a grapheme cluster takes the orientation of the cluster. The man and woman emoji
  are upright and ZWJ is sideways, but they are one cluster, so they are one upright run, where a ccmp lookup ligates
  them.
* ZwjAfterLetter: an emoji after ZWJ continues a grapheme cluster only after another emoji (UAX #29, rule GB11), so
  the upright U+1F600 after Latin a and ZWJ is a cluster of its own, in a run of its own. A ccmp lookup gives it its
  alternate after a and ZWJ.
* ZwnjOrientation: HarfBuzz starts a cluster at ZWNJ, which is sideways, but ZWNJ is Extend and continues the grapheme
  cluster of the man emoji (UAX #29, rule GB9), and the woman emoji after ZWJ continues it too (rule GB11). So the
  text is one upright run. ZWNJ keeps the emoji from forming their ligature, and a ccmp lookup gives the woman emoji
  its alternate after the man emoji, which ZWNJ and ZWJ do not hide from a context.

Each text is shaped as the runs of a caller, and, for the cases that a script names, also in one buffer of that
script, which shows that the lookup applies. Each row holds the case, the text, how the text is split, and the glyph
ID, x and y of each glyph, from left to right. The text is split into script runs (""), into script runs of text of
the OpenType language that a tag names ("JAN" or "ZHS"), into script runs of text of several paragraphs
("paragraphs"), into script runs and runs of one direction ("bidi"), into runs of one orientation in vertical text
("orientation"), or not at all: in one buffer of the script that an ISO 15924 code names, or in one vertical buffer of
Han ("ttb"). A glyph of a vertical run has x and
y 0. ScriptRunContextTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

import uharfbuzz as hb
from fontTools.ttLib import TTFont

from harfbuzz_reference import FONTS, build_font, load_font, script_runs, write_reference

FILE_NAME = "ScriptRunContext.ttf"
REFERENCE = os.path.join(FONTS, "ScriptRunContext.harfbuzz.json")

# The case, its text, and the scripts of the buffers that show that the lookup applies, if any. Each text is split into
# script runs, which run from left to right.
CASES = [
    ("BrahmiBefore", [0x11005, 0x0915], "Latn"),
    ("BrahmiAfter", [0x0915, 0x11005], "Latn"),
    ("Ligature", [0x0061, 0x0301, 0x03B1], "Latn"),
    ("ContextInput", [0x0062, 0x03B2], "Latn"),
    ("ReverseBacktrack", [0x03B3, 0x0063], "Latn"),
    ("CommonInRun", [0x0064, 0x0021], None),
    ("CommonAtBoundary", [0x0916, 0x0021, 0x0065], "Latn"),
    ("HanBeforeKana", [0x6F22, 0x3042], "Hani", "Kana"),
    ("KanaBeforeHan", [0x30A2, 0x5B57], "Hani"),
    ("HanBeforeProlongedSoundMark", [0x5B57, 0x30FC], None),
    ("Pair", [0x0066, 0x03B4], "Latn"),
    ("ChainedBacktrack", [0x03B5, 0x0067], "Latn"),
    ("ChainedLookahead", [0x0068, 0x03B6], "Latn"),
    ("ChainedInputPosition", [0x006E, 0x03B8], "Latn"),
    ("MarkToBase", [0x0069, 0x0483], "Latn"),
    ("MarkToMark", [0x006A, 0x0301, 0x0484], "Latn"),
    ("MarkToLigature", [0x006B, 0x006C, 0x0487], "Latn"),
    ("Cursive", [0x006D, 0x03B7], "Latn"),
    ("ShrunkInputAtEnd", [0x03C9, 0x0075, 0x006F, 0x0070], None),
    ("ShrunkInputBeforeRun", [0x0075, 0x006F, 0x0070, 0x03C9], "Latn"),
    ("GrownInput", [0x0076, 0x0077], None),
    ("JoinerInput", [0x0071, 0x200D, 0x0072, 0x0072], None),
    ("JoinerPosition", [0x0073, 0x200D, 0x0074, 0x0074], None),
]

# The case, its text, and its OpenType language. Each text is split into script runs, which run from left to right.
LANGUAGE_CASES = [
    ("HanBeforeKana", [0x6F22, 0x3042], "JAN"),
    ("HanBeforeKana", [0x6F22, 0x3042], "ZHS"),
    ("KanaBeforeHan", [0x30A2, 0x5B57], "JAN"),
    ("KanaBeforeHan", [0x30A2, 0x5B57], "ZHS"),
]

# The case, its text of several paragraphs, and the script of one buffer that shows that the lookup applies, if any.
PARAGRAPH_CASES = [
    ("ChineseParagraphBeforeKana", [0x6F22, 0x2029, 0x3042], "Hani"),
    ("KanaParagraphBeforeChinese", [0x3042, 0x6F22, 0x2029, 0x5B57], "Hani"),
    ("JapaneseParagraphs", [0x3042, 0x6F22, 0x2029, 0x3042], None),
]

# The case, its text, the script of one buffer, and the runs of the text from left to right: their start, end and
# direction. In a paragraph from right to left, a digit after a letter is a run from left to right at its left.
BIDI_CASES = [
    ("DirectionChange", [0x05D0, 0x0031], "Hebr", [(1, 2, "ltr"), (0, 1, "rtl")]),
    ("DirectionChangePair", [0x05D1, 0x0032], "Hebr", [(1, 2, "ltr"), (0, 1, "rtl")]),
    ("DirectionPieceScript", [0x05D2, 0x0033], "Hebr", [(1, 2, "ltr"), (0, 1, "rtl")]),
]

# The case, its text, and its runs of one orientation in vertical text: their start, end and direction.
VERTICAL_CASES = [
    ("OrientationChange", [0x5B57, 0x002D], [(0, 1, "ttb"), (1, 2, "ltr")]),
    ("MarkOrientation", [0x5B57, 0x0301], [(0, 2, "ttb")]),
    ("ZwjOrientation", [0x1F468, 0x200D, 0x1F469], [(0, 3, "ttb")]),
    ("ZwjAfterLetter", [0x0061, 0x200D, 0x1F600], [(0, 2, "ltr"), (2, 3, "ttb")]),
    ("ZwnjOrientation", [0x1F468, 0x200C, 0x200D, 0x1F469], [(0, 4, "ttb")]),
]

MARKS = [0x0301, 0x0483, 0x0484, 0x0487]

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem grek dflt;
languagesystem cyrl dflt;
languagesystem dev2 dflt;
languagesystem brah dflt;
languagesystem hani dflt;
languagesystem kana dflt;
languagesystem hebr dflt;

table GDEF {
    GlyphClassDef , [u006B_u006C], [u0301 u0483 u0484 u0487], ;
} GDEF;

lookup B_ALT {
    sub u0062 by u0062.alt;
} B_ALT;

lookup N_MOVE {
    pos u006E 100;
} N_MOVE;

lookup LIGATE_OP {
    sub u006F u0070 by u006F_u0070;
} LIGATE_OP;

lookup P_ALT {
    sub [u0070 u03C9] by [u0070.alt u03C9.alt];
} P_ALT;

lookup V_SPLIT {
    sub u0076 by u0076 u0076.tail;
} V_SPLIT;

lookup W_ALT {
    sub [u0077 u0076.tail] by [u0077.alt u0076.tail.alt];
} W_ALT;

lookup R_ALT {
    sub u0072 by u0072.alt;
} R_ALT;

lookup T_MOVE {
    pos u0074 <0 100 0 0>;
} T_MOVE;

feature calt {
    lookup ISSUE {
        sub u11005 u0915' by u0915.back;
        sub u0915' u11005 by u0915.ahead;
    } ISSUE;

    lookup LIGATURE {
        lookupflag IgnoreMarks;
        sub u0061 u03B1 by u0061_u03B1;
    } LIGATURE;

    lookup CONTEXT_INPUT {
        sub u0062' lookup B_ALT u03B2';
    } CONTEXT_INPUT;

    lookup REVERSE {
        rsub u03B3 u0063' by u0063.rsub;
    } REVERSE;

    lookup COMMON {
        sub u0064' u0021 by u0064.alt;
        sub u0021' u0065 by u0021.alt;
    } COMMON;

    lookup CJK {
        sub u30A2' u5B57 by u30A2.ahead;
        sub u5B57 u30FC' by u30FC.back;
    } CJK;

    lookup PARAGRAPH {
        sub u6F22 u2029 u3042' by u3042.back;
        sub u6F22 u2029 u5B57' by u5B57.back;
    } PARAGRAPH;

    lookup LIGATE_KL {
        sub u006B u006C by u006B_u006C;
    } LIGATE_KL;

    lookup SHRUNK_INPUT {
        sub u0075 u006F' lookup LIGATE_OP u0070' lookup P_ALT;
    } SHRUNK_INPUT;

    lookup GROWN_INPUT {
        sub u0076' lookup V_SPLIT u0077' lookup W_ALT;
    } GROWN_INPUT;

    lookup JOINER_INPUT {
        sub u0071' u200D' u0072' lookup R_ALT;
    } JOINER_INPUT;

    lookup DIRECTION {
        sub u05D0' u0031 by u05D0.alt;
    } DIRECTION;

    script hebr;
    lookup HEBREW_DIGIT {
        sub u0033 by u0033.alt;
    } HEBREW_DIGIT;
} calt;

feature ccmp {
    lookup ORIENTATION {
        sub u5B57' u002D by u5B57.alt;
        sub u5B57 u0301' by u0301.alt;
        sub u0061 u200D u1F600' by u1F600.alt;
    } ORIENTATION;

    lookup ZWJ_SEQUENCE {
        sub u1F468 u200D u1F469 by u1F468_u200D_u1F469;
    } ZWJ_SEQUENCE;

    lookup AFTER_MAN {
        sub u1F468 u1F469' by u1F469.alt;
    } AFTER_MAN;
} ccmp;

feature kern {
    lookup PAIR {
        pos u0066 u03B4 -100;
    } PAIR;

    lookup CHAINED_POSITION {
        pos u03B5 u0067' <100 0 0 0>;
        pos u0068' <100 0 0 0> u03B6;
    } CHAINED_POSITION;

    lookup CHAINED_INPUT {
        pos u006E' lookup N_MOVE u03B8';
    } CHAINED_INPUT;

    lookup JOINER_POSITION {
        pos u0073' u200D' u0074' lookup T_MOVE;
    } JOINER_POSITION;

    lookup DIRECTION_PAIR {
        pos u05D1 <0 0 0 0> u0032 <100 0 0 0>;
    } DIRECTION_PAIR;

    script hani;
    lookup JAPANESE_PAIR_HANI {
        pos u6F22 u3042 -100;
    } JAPANESE_PAIR_HANI;

    script kana;
    lookup JAPANESE_PAIR_KANA {
        pos u6F22 u3042 -200;
    } JAPANESE_PAIR_KANA;
} kern;

markClass u0483 <anchor 0 500> @TOP;
markClass u0484 <anchor 0 500> @MARK_TOP;
markClass u0487 <anchor 0 500> @LIGATURE_TOP;

feature mark {
    lookup MARK_TO_BASE {
        pos base u0069 <anchor 300 700> mark @TOP;
    } MARK_TO_BASE;

    lookup MARK_TO_LIGATURE {
        pos ligature u006B_u006C <anchor 150 700> mark @LIGATURE_TOP
            ligComponent <anchor 450 700> mark @LIGATURE_TOP;
    } MARK_TO_LIGATURE;
} mark;

feature mkmk {
    lookup MARK_TO_MARK {
        pos mark u0301 <anchor 0 800> mark @MARK_TOP;
    } MARK_TO_MARK;
} mkmk;

feature curs {
    lookup CURSIVE {
        pos cursive u006D <anchor NULL> <anchor 600 100>;
        pos cursive u03B7 <anchor 0 0> <anchor NULL>;
    } CURSIVE;
} curs;
"""

EXTRA_GLYPHS = [
    "u0915.back", "u0915.ahead", "u0061_u03B1", "u0062.alt", "u0063.rsub", "u0064.alt", "u0021.alt",
    "u3042.back", "u5B57.back", "u30A2.ahead", "u30FC.back", "u006B_u006C", "u006F_u0070", "u0070.alt", "u03C9.alt", "u0072.alt",
    "u0076.tail", "u0077.alt", "u0076.tail.alt", "u05D0.alt", "u0033.alt", "u5B57.alt", "u0301.alt",
    "u1F468_u200D_u1F469", "u1F600.alt", "u1F469.alt",
]


def shape(font, code_points, runs, script=None):
    """Shapes each run in a buffer of its own, with the rest of the text as context, and gives the glyph ID, x and y of
    each glyph, in font units from the left of the line. The runs are in their order from left to right: their start,
    end, direction and, when HarfBuzz is not to guess it, script. A glyph of a run from top to bottom has x and y 0 and
    does not move the glyphs after it."""
    glyphs = []
    x = 0
    for start, end, direction, *run_script in runs:
        buffer = hb.Buffer()
        buffer.add_codepoints(code_points, start, end - start)
        if script or run_script and run_script[0]:
            buffer.script = script or run_script[0]
        buffer.direction = direction
        buffer.guess_segment_properties()
        hb.shape(font, buffer)
        for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
            if direction == "ttb":
                glyphs.append([info.codepoint, 0, 0])
                continue
            glyphs.append([info.codepoint, x + position.x_offset, position.y_offset])
            x += position.x_advance
    return glyphs


def left_to_right_runs(string, language=None):
    return [(start, end, "ltr", script) for start, end, script in script_runs(string, language)]


def main():
    cases = CASES + LANGUAGE_CASES + PARAGRAPH_CASES + BIDI_CASES + VERTICAL_CASES
    code_points = sorted({c for case in cases for c in case[1]})
    path = build_font(FILE_NAME, code_points, FEATURES, extra_glyphs=EXTRA_GLYPHS)

    # Check that the lookups have the types that the cases test.
    # The lookups of type 1 are B_ALT, P_ALT, W_ALT, R_ALT, HEBREW_DIGIT, N_MOVE, T_MOVE and those of the inline
    # substitutions and positions.
    font = TTFont(path)
    types = [lookup.LookupType for lookup in font["GSUB"].table.LookupList.Lookup]
    assert types == [1, 4, 1, 2, 1, 1, 6, 1, 1, 4, 5, 8, 6, 1, 6, 1, 6, 1, 4, 6, 5, 5, 6, 1, 1, 6, 1, 4, 6, 1], types
    types = [lookup.LookupType for lookup in font["GPOS"].table.LookupList.Lookup]
    assert types == [1, 1, 2, 8, 1, 8, 8, 2, 2, 2, 4, 5, 6, 3], types

    font = load_font(path)
    rows = []
    for case, text, *scripts in CASES:
        string = "".join(map(chr, text))
        rows.append([case, string, "", shape(font, text, left_to_right_runs(string))])
        for script in filter(None, scripts):
            rows.append([case, string, script, shape(font, text, [(0, len(text), "ltr")], script)])

    for case, text, language in LANGUAGE_CASES:
        string = "".join(map(chr, text))
        rows.append([case, string, language, shape(font, text, left_to_right_runs(string, language))])

    for case, text, script in PARAGRAPH_CASES:
        string = "".join(map(chr, text))
        rows.append([case, string, "paragraphs", shape(font, text, left_to_right_runs(string))])
        if script:
            rows.append([case, string, script, shape(font, text, [(0, len(text), "ltr")], script)])

    for case, text, script, runs in BIDI_CASES:
        string = "".join(map(chr, text))
        rows.append([case, string, "bidi", shape(font, text, runs, script)])
        rows.append([case, string, script, shape(font, text, [(0, len(text), "rtl")], script)])

    for case, text, runs in VERTICAL_CASES:
        string = "".join(map(chr, text))
        rows.append([case, string, "orientation", shape(font, text, runs, "Hani")])
        rows.append([case, string, "ttb", shape(font, text, [(0, len(text), "ttb")], "Hani")])

    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
