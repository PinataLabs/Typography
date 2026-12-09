#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds LookupIteration.ttf and writes LookupIteration.harfbuzz.json, the glyph at which HarfBuzz tries a lookup
again after the lookup applied (issue #206).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_lookup_iteration_reference.py

HarfBuzz applies a lookup at each glyph in turn (apply_forward in hb-ot-layout.cc). When the lookup does not apply, it
goes on at the next glyph. When the lookup applies, the lookup sets the glyph to go on at:

* A context or chain context lookup goes on after the last glyph of its input, moved by the glyphs that its nested
  lookups added or removed (apply_lookup in hb-ot-layout-gsubgpos.hh).
* A multiple substitution goes on after the glyphs that it put in, and one of no glyphs at the glyph after the one it
  removed (Sequence::apply).
* A pair positioning lookup goes on at the second glyph of the pair, or after it when the second value record has a
  format (PairSet::apply and PairPosFormat2::apply).

Each case has glyphs of its own:

* ContextSubst: a GSUB context lookup (type 5) of input a a gives the first a an alternate. On aaa it does not match at
  the second a, which is part of the input that it matched.
* ChainSubst: the same with a chain context lookup (type 6) of b b.
* ContextLength: a chain context lookup of d d replaces the first d with d d. On ddd it goes on after the input, so the
  last d does not start a new match.
* MultipleSubst: a multiple substitution replaces c with c.alt c. It does not apply again to the c that it put in.
* DeleteGlyph: a multiple substitution removes each e, also the one after the e that it removed.
* ContextPos: a GPOS context lookup of input x x moves the first x up 10 units. On xxx it moves only the first x.
* PairFirstValue, the control: a pair of p p with only the first value record moves each p but the last, because
  HarfBuzz goes on at the second glyph of the pair.
* PairSecondValue: a pair of q q with both value records goes on after the pair, so on qqq the second q is not the first
  of a pair.
* PairClassSecondValue: the same with a pair of classes, PairPos format 2, of r r.

feaLib builds a context substitution with no backtrack and no lookahead as a context lookup (type 5), so the script
turns the lookup of ChainSubst into a chain context lookup. It builds context positioning as chain context lookups
(type 8).
Each row holds the case, the text, and the glyph ID, x and y of each glyph. LookupIterationTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

from fontTools.ttLib import TTFont
from fontTools.ttLib.tables import otTables

from harfbuzz_reference import FONTS, build_font, load_font, shape_line, write_reference

FILE_NAME = "LookupIteration.ttf"
REFERENCE = os.path.join(FONTS, "LookupIteration.harfbuzz.json")

CASES = [
    ("ContextSubst", "aaa"),
    ("ChainSubst", "bbb"),
    ("ContextLength", "ddd"),
    ("MultipleSubst", "cc"),
    ("DeleteGlyph", "eef"),
    ("ContextPos", "xxx"),
    ("PairFirstValue", "ppp"),
    ("PairSecondValue", "qqq"),
    ("PairClassSecondValue", "rrr"),
]

A, B, C, D, E, P, Q, R, X = "u0061", "u0062", "u0063", "u0064", "u0065", "u0070", "u0071", "u0072", "u0078"

FEATURES = f"""
languagesystem DFLT dflt;
languagesystem latn dflt;

lookup A_ALT {{ sub {A} by {A}.alt; }} A_ALT;
lookup B_ALT {{ sub {B} by {B}.alt; }} B_ALT;
lookup D_TWICE {{ sub {D} by {D} {D}; }} D_TWICE;

feature calt {{
    lookup CONTEXT {{ sub {A}' lookup A_ALT {A}'; }} CONTEXT;
    lookup CHAIN {{ sub {B}' lookup B_ALT {B}'; }} CHAIN;
    lookup LENGTH {{ sub {D}' lookup D_TWICE {D}'; }} LENGTH;
    lookup MULTIPLE {{ sub {C} by {C}.alt {C}; }} MULTIPLE;
    lookup DELETE {{ sub {E} by NULL; }} DELETE;
}} calt;

lookup X_UP {{ pos {X} <0 10 0 0>; }} X_UP;

@R_CLASS = [{R}];

feature kern {{
    lookup CONTEXT_POS {{ pos {X}' lookup X_UP {X}'; }} CONTEXT_POS;
    lookup PAIR_FIRST {{ pos {P} {P} -100; }} PAIR_FIRST;
    lookup PAIR_SECOND {{ pos {Q} <0 0 -100 0> {Q} <0 20 0 0>; }} PAIR_SECOND;
    lookup PAIR_CLASS {{ pos @R_CLASS <0 0 -100 0> @R_CLASS <0 20 0 0>; }} PAIR_CLASS;
}} kern;
"""


def to_chain_lookup(lookup):
    """Turns a context substitution lookup of format 3 into a chain context lookup with no backtrack and no
    lookahead."""
    subtables = []
    for context in lookup.SubTable:
        assert context.Format == 3
        subtable = otTables.ChainContextSubst()
        subtable.Format = 3
        subtable.BacktrackGlyphCount = 0
        subtable.BacktrackCoverage = []
        subtable.InputGlyphCount = context.GlyphCount
        subtable.InputCoverage = context.Coverage
        subtable.LookAheadGlyphCount = 0
        subtable.LookAheadCoverage = []
        subtable.SubstCount = context.SubstCount
        subtable.SubstLookupRecord = context.SubstLookupRecord
        subtables.append(subtable)
    lookup.SubTable = subtables
    lookup.SubTableCount = len(subtables)
    lookup.LookupType = 6


def main():
    code_points = sorted({ord(c) for _, text in CASES for c in text})
    path = build_font(FILE_NAME, code_points, FEATURES, extra_glyphs=[A + ".alt", B + ".alt", C + ".alt"])

    font = TTFont(path)
    gsub = font["GSUB"].table.LookupList.Lookup
    gpos = font["GPOS"].table.LookupList.Lookup

    # A_ALT, B_ALT, D_TWICE, then the lookups of calt.
    to_chain_lookup(gsub[4])
    assert [lookup.LookupType for lookup in gsub] == [1, 1, 2, 5, 6, 5, 2, 2]

    # X_UP, then the lookups of kern.
    assert [lookup.LookupType for lookup in gpos] == [1, 8, 2, 2, 2]
    assert [subtable.Format for subtable in gpos[2].SubTable + gpos[3].SubTable + gpos[4].SubTable] == [1, 1, 2]
    font.save(path)

    hb_font = load_font(path)
    rows = [[case, text, shape_line(hb_font, text)[0]] for case, text in CASES]
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
