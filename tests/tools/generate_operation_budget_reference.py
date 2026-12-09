#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds OperationBudget.ttf and writes OperationBudget.harfbuzz.json, how many nested lookups HarfBuzz applies before
it runs out of its operation budget (issue #209).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_operation_budget_reference.py

HarfBuzz gives each buffer a budget, max_ops, of 4096 operations for each glyph and at least 65536 (hb-limits.hh). The
budget is set when shaping starts, so GSUB and GPOS share it. Each nested lookup of a context lookup takes one
operation (recurse in hb-ot-layout-gsubgpos.hh), and apply_lookup applies no further nested lookup once the budget is
spent. Some buffer operations take operations too: moving glyphs to the output buffer, and marking glyphs unsafe to
break. When one of them finds the budget spent, the buffer is in error, and no lookup applies to it after that.

Each case of the font has a chain of 60 context lookups, each of which names the next one twice, so a glyph that
starts at the top of the chain would take 2^60 nested lookups. The chains stay inside the nesting limit of 64 levels.

* GSUB: a context lookup of calt starts Latin a at the top of a GSUB chain whose last lookup puts the same glyph back.
  HarfBuzz moves glyphs at each nested lookup, so the buffer is in error soon after the budget is spent. The next
  lookup of calt, which gives a and c alternates, does not apply, and GPOS does not move the glyphs either.
  * DeepGsub: a, which runs out of the budget.
  * ShallowGsub, the positive control: c starts 10 lookups from the end of the chain, takes 2046 nested lookups, and
    gets its alternate.
  * ShallowThenDeep: c and then a. The alternate lookup gives neither glyph an alternate.
  * GsubStopsGpos: a and then x. GPOS does not move x.
* GPOS: the chain is of ContextPos lookups (type 7) of one glyph, which take one operation for each nested lookup and
  nothing else, and its last lookup moves Latin x and w up 1 unit. So the place of each glyph counts the nested lookups
  that HarfBuzz applied to it.
  * BudgetMinimum: x starts at the top of the chain. The budget of one glyph is the minimum, 65536.
  * BudgetPerGlyph: 32 w start 12 lookups from the end of the chain, so each takes 16382 nested lookups. The budget
    of 32 glyphs is 131072, so 8 of them take all their nested lookups and the ninth some.
  * GposStopsLaterLookups: x and then q. A chain context lookup moves q up 10 units with a nested lookup, and a later
    lookup moves q up 100 units. HarfBuzz marks q unsafe to break when the chain context lookup matches it, which finds
    the budget spent, so neither lookup moves q.
  * GposControl, the positive control: q alone moves up 110 units.

feaLib builds context positioning as chain context lookups (type 8), so the script turns the lookups of the GPOS chain,
which have no backtrack and no lookahead, into context lookups. A chain context lookup takes one more operation each
time it matches, which would make the budget of BudgetMinimum and BudgetPerGlyph depend on more than nested lookups.
HarfBuzz reports that shaping failed when the buffer is in error, and uharfbuzz raises MemoryError for that, but the
buffer holds the glyphs that HarfBuzz gives, as hb_shape leaves them for a caller that does not check.
Each row holds the case, the text, whether HarfBuzz reported a failure, and the glyph ID, x and y of each glyph.
OperationBudgetTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

from fontTools.ttLib import TTFont
from fontTools.ttLib.tables import otTables

from harfbuzz_reference import FONTS, build_font, load_font, write_reference
from generate_nesting_limit_reference import shape

FILE_NAME = "OperationBudget.ttf"
REFERENCE = os.path.join(FONTS, "OperationBudget.harfbuzz.json")

CASES = [
    ("DeepGsub", "a"),
    ("ShallowGsub", "c"),
    ("ShallowThenDeep", "ca"),
    ("GsubStopsGpos", "ax"),
    ("BudgetMinimum", "x"),
    ("BudgetPerGlyph", "w" * 32),
    ("GposStopsLaterLookups", "xq"),
    ("GposControl", "q"),
]

DEPTH = 60
A, C, Q, W, X = "u0061", "u0063", "u0071", "u0077", "u0078"


def chain(prefix, glyphs, rule, leaf):
    """Gives the lookups of a chain, from the last up: the leaf and then each context lookup, which names the one below
    it twice."""
    lookups = ["lookup %s%d { %s } %s%d;" % (prefix, DEPTH, leaf, prefix, DEPTH)]
    for level in range(DEPTH - 1, 0, -1):
        below = "%s%d" % (prefix, level + 1)
        lookups.append("lookup %s%d { %s %s' lookup %s lookup %s; } %s%d;" % (prefix, level, rule, glyphs, below, below, prefix, level))
    return "\n".join(lookups)


# GSUB lookups 0 to 59 are the chain, 60 to 62 those of calt. GPOS lookups 0 to 59 are the chain, 60 the nested lookup
# of q, 61 to 65 those of kern.
FEATURES = f"""
languagesystem DFLT dflt;
languagesystem latn dflt;

{chain("G", f"[{A} {C}]", "sub", f"sub [{A} {C}] by [{A} {C}];")}

feature calt {{
    lookup C_ENTER {{ sub {C}' lookup G50 lookup G50; }} C_ENTER;
    lookup A_ENTER {{ sub {A}' lookup G1 lookup G1; }} A_ENTER;
    lookup ALTERNATES {{ sub [{A} {C}] by [{A}.alt {C}.alt]; }} ALTERNATES;
}} calt;

{chain("P", f"[{X} {W}]", "pos", f"pos [{X} {W}] <0 1 0 0>;")}
lookup Q_UP {{ pos {Q} <0 10 0 0>; }} Q_UP;

feature kern {{
    lookup X_ENTER {{ pos {X}' lookup P1 lookup P1; }} X_ENTER;
    lookup W_ENTER {{ pos {W}' lookup P48 lookup P48; }} W_ENTER;
    lookup Q_CHAIN {{ pos {Q}' lookup Q_UP; }} Q_CHAIN;
    lookup Q_LATER {{ pos {Q} <0 100 0 0>; }} Q_LATER;
    lookup WIDEN {{ pos [{A} {C} {A}.alt {C}.alt] <0 0 1000 0>; }} WIDEN;
}} kern;
"""


def to_context_lookup(lookup):
    """Turns a chain context positioning lookup with no backtrack and no lookahead into a context lookup."""
    subtables = []
    for chained in lookup.SubTable:
        assert chained.Format == 3 and chained.BacktrackGlyphCount == 0 and chained.LookAheadGlyphCount == 0
        subtable = otTables.ContextPos()
        subtable.Format = 3
        subtable.GlyphCount = chained.InputGlyphCount
        subtable.Coverage = chained.InputCoverage
        subtable.PosCount = chained.PosCount
        subtable.PosLookupRecord = chained.PosLookupRecord
        subtables.append(subtable)
    lookup.SubTable = subtables
    lookup.SubTableCount = len(subtables)
    lookup.LookupType = 7


def main():
    code_points = sorted({ord(c) for _, text in CASES for c in text})
    path = build_font(FILE_NAME, code_points, FEATURES, extra_glyphs=[A + ".alt", C + ".alt"])

    font = TTFont(path)
    gsub = font["GSUB"].table.LookupList.Lookup
    gpos = font["GPOS"].table.LookupList.Lookup
    assert [lookup.LookupType for lookup in gsub] == [1] + [5] * (DEPTH - 1) + [5, 5, 1]

    # The chain, X_ENTER and W_ENTER.
    for index in list(range(1, DEPTH)) + [61, 62]:
        to_context_lookup(gpos[index])
    assert [lookup.LookupType for lookup in gpos] == [1] + [7] * (DEPTH - 1) + [1, 7, 7, 8, 1, 1]
    font.save(path)

    hb_font = load_font(path)
    rows = [[case, text, *shape(hb_font, text)] for case, text in CASES]
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
