#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds eight fonts and writes LigatureProperties.harfbuzz.json, how a substitution keeps or resets the ligature
properties of a glyph in HarfBuzz.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_ligature_properties_reference.py

HarfBuzz gives each glyph a ligature id and a component. A ligature takes a new id, and a mark that it skips takes the
id and the component that the mark follows. Mark-to-ligature attaches a mark of the same id to that component, and any
other mark to the last component.

LigatureProperties.ttf first substitutes the circumflex by the sequence of one glyph circumflex.alt. It then ligates a
and b, skipping marks, then substitutes the acute by acute.alt (a single substitution) and the grave by grave.a and
grave.b (a multiple substitution). Mark-to-ligature has an anchor at x 110 on the first component of a_b and at x 710 on
the second.

* a, acute, b: a single substitution keeps the id and the component of the acute, so acute.alt goes on the first
  component.
* a, grave, b: a multiple substitution of a glyph that has an id keeps the id and the component on each glyph
  (Sequence.hh), so grave.a and grave.b both go on the first component.
* a, circumflex, b: HarfBuzz takes a sequence of one glyph for a single substitution, which leaves the circumflex no
  component (Sequence.hh). So the ligature gives circumflex.alt the first component, as it gives a mark that no lookup
  changed.
* a, b, acute and c, acute, c, grave: the acute after the ligature goes on the last component, and on c the marks
  attach to their base.

LigaturePropertiesWithoutGlyphClasses.ttf has no GDEF table and no GPOS table. It ligates a and b into a_b, b and d
into b_d, and acute and a into acute_a, which are all ligatures. It then substitutes a_b by c and d, b_d by the sequence
of one glyph c, and acute_a by b and b, then, ignoring ligatures, c by c.alt.

* a, b: a multiple substitution of a ligature gives each glyph the base class (Sequence.hh), so the lookup that ignores
  ligatures changes c.
* b, d: a sequence of one glyph is a single substitution, which keeps the ligature class. So the lookup that ignores
  ligatures skips the c that b_d becomes.
* d, acute, a: the ligature of acute and a has the general category Lo where the acute has Mn (ligate_input). The
  glyphs that the multiple substitution makes of it copy that category, so they are no marks, and HarfBuzz places no
  mark on d. They keep their advance.
* c: the lookup that ignores ligatures changes c, which no substitution made. d, acute: the acute is a mark, and
  HarfBuzz places it on d.

LigaturePropertiesIndic.ttf is a Devanagari font with the dev2 script. In ccmp, a multiple substitution lookup
substitutes ra by the sequence of one glyph ra.alt, and na by two na. rphf ligates ra.alt and virama into reph. In pref,
a lookup substitutes ta by ta.alt after ka and virama, and then virama and ta ligate into tapref.

* ra, virama, ka: HarfBuzz takes a sequence of one glyph for a single substitution, so the reph is a ligature that did
  not multiply, which moves after the base ka.
* ka, virama, ta, i: ta is a pre-base-reordering candidate, but its pref ligature does not form, as ta is now ta.alt.
  So HarfBuzz finds the base again at ta.alt, and moves the pre-base matra i from before ka to after the virama.
* pa, virama, ta, i and pa, virama, ta: tapref forms and goes before the base pa, after the matra. ka, virama, ta: no
  tapref forms.

LigaturePropertiesNested.ttf ligates a and b into a_b, and then, skipping marks, a_b and c into a_b_c, and d and c
into d_c. Mark-to-ligature has an anchor at x 100, 700 and 1300 on the three components of a_b_c, and at x 100 and 700
on the two of d_c.

* a, b, acute, c: the acute that a_b_c skips follows a_b, so it goes on the last component that a_b gives, the second
  (ligate_input).
* d, acute, c: the acute follows d, which gives one component, so it goes on the first.
* a, b, c, acute: the acute after the ligature goes on the last component.

LigaturePropertiesBits.ttf tests the widths of the fields that HarfBuzz keeps the ligature properties in: three bits for
the ligature id, which takes the values 1 to 7 in turn (_hb_allocate_lig_id), and four bits for the component of a mark
or of a glyph of a multiple substitution (_hb_glyph_info_set_lig_props_for_mark). The font ligates a and b into a_b, then
each pair of e into e_e, then, skipping marks, c and d into c_d, which it then deletes. It ligates eighteen f, skipping
marks, into f18, and substitutes x by the eighteen glyphs g01 to g18. Mark-to-ligature has an anchor at x 100 and 700 on
the two components of a_b, and at x 100 times n on component n of f18. Mark-to-base has an anchor on g01 only.

* a, b, c, acute, d and twelve e: c_d is the eighth ligature, so it takes the id of a_b. The acute keeps that id when
  c_d is deleted, and goes on the first component of a_b, as it has component 1. With ten e, c_d is the seventh ligature,
  and the acute goes on the last component.
* sixteen f, acute, two f: the acute is on component 16, which is 0 in four bits, so it goes on the last component.
  Seventeen f, acute, f: component 17 is 1 in four bits, so the acute goes on the first.
* x, acute: g17 has component 16, which is 0 in four bits, so the acute takes it for the glyph that it attaches to
  (MarkBasePosFormat1). g17 is not in the coverage, so the acute does not attach.

LigaturePropertiesCircle.ttf has no GDEF table and no GPOS table. It has U+25CC and a sign of the Indic, Khmer,
Myanmar and universal shapers: Devanagari i and u, Khmer U+17BB, Myanmar U+102D and Balinese U+1B36. Each sign alone is
a broken cluster, so the shaper inserts a dotted circle. HarfBuzz inserts it after it gives each glyph its class, and
gives it none, not the class of U+25CC (hb-ot-shaper-syllabic.cc). blws ligates the circle and u, U+17BB, U+102D or
U+1B36 into circle_u. psts then substitutes, ignoring ligatures, circle_u by circle_u.alt, and, ignoring base glyphs,
U+25CC by u25CC.alt. LigaturePropertiesCircleGdef.ttf has the same glyphs and features and a GDEF table: U+25CC and
u25CC.alt are bases, circle_u and circle_u.alt ligatures, and the signs marks.

* u, U+17BB, U+102D and U+1B36: in the font without GDEF, the circle has no class, so it is no base, and circle_u is a
  ligature (ligate_input), which the lookup that ignores ligatures skips. With GDEF, circle_u is a ligature too.
* U+25CC, u: the circle of the text is a base, so circle_u is the ligature of a base and a mark, which takes no
  ligature class without GDEF. The lookup that ignores ligatures changes it.
* i: the circle has no class, so the lookup that ignores base glyphs changes it, with GDEF too. U+25CC, i: the circle
  of the text is a base, and the lookup skips it.

LigaturePropertiesComponents.ttf ligates e and the acute into eacute, the ligature of a base and a mark, which has no
ligature id. It ligates x and y into x_y, and substitutes x_y by p1 and the mark p2, and a by a1 and a2. Then,
skipping marks, it ligates eacute and f into eacute_f, z and p1 into z_p1, and a1 and a2 into a12. Mark-to-ligature
has an anchor at x 100 and 700 on the two components of eacute_f, and at x 100, 700 and 1300 on the three of z_p1
and of a12.

* e, acute, grave, f: eacute is no ligature, so it gives one component, whatever characters it holds, and the grave
  that eacute_f skips goes on the first (ligate_input). e, acute, f, grave: the grave after the ligature goes on the
  last component.
* z, x, y: p2 keeps the ligature id of x_y, which p1 has, but it has no component, as a glyph of a ligature has none.
  So HarfBuzz stops at it when it moves the marks after p1 to z_p1 (ligate_input), and p2 goes on the last component.
* a, grave: mark-to-ligature puts a mark of another ligature on the last component of the three that the font gives
  a12 (MarkLigPosFormat1), whatever number of components or characters a12 holds.

LigaturePropertiesComponentsFallback.ttf has the same glyphs and substitutions, and no GDEF or GPOS table, so HarfBuzz
places marks around their base itself, on an equal part of a ligature for each component.

* e, acute, grave, f and e, acute, f, grave: eacute_f has two components, so the grave goes over the middle of the
  first half, at x 150, and of the second, at x 450.
* a, grave: a2 is a glyph after the first that a multiple substitution made, so it gives no component of its own
  (_hb_glyph_info_get_lig_num_comps_in_ligation). a12 has one component, and the grave goes over its middle.
* sixteen f, grave: the font ligates the sixteen f into f16. HarfBuzz keeps the number of components of a ligature in
  four bits (_hb_glyph_info_set_lig_props_for_ligature), so f16 has none, and the grave goes over its middle.

The reference holds the font, each text and the glyph ID and place of each glyph, in font units from the start of the
line, as HarfBuzz gives them. LigaturePropertiesTests reads it.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

from fontTools.ttLib import TTFont

from harfbuzz_reference import FONTS, build_font, load_font, shape_line, write_reference

REFERENCE = os.path.join(FONTS, "LigatureProperties.harfbuzz.json")

FONT = "LigatureProperties.ttf"
CODE_POINTS = [0x61, 0x62, 0x63, 0x0300, 0x0301, 0x0302]
EXTRA_GLYPHS = ["a_b", "acute.alt", "grave.a", "grave.b", "circumflex.alt"]
FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
markClass [u0301 u0300 u0302 acute.alt grave.a grave.b circumflex.alt] <anchor 0 0> @Accent;
lookup Sequence { sub u0302 by circumflex.alt; sub circumflex.alt by u0302 u0302; } Sequence;
lookup Ligate { lookupflag IgnoreMarks; sub u0061 u0062 by a_b; } Ligate;
lookup Single { sub u0301 by acute.alt; } Single;
lookup Multiple { sub u0300 by grave.a grave.b; } Multiple;
feature liga { lookup Sequence; lookup Ligate; lookup Single; lookup Multiple; } liga;
feature mark {
    pos base u0063 <anchor 300 500> mark @Accent;
    pos ligature a_b <anchor 110 600> mark @Accent ligComponent <anchor 710 600> mark @Accent;
} mark;
"""
TEXTS = ["áb", "àb", "âb", "ab́", "ć", "c̀"]

FONT_WITHOUT_GLYPH_CLASSES = "LigaturePropertiesWithoutGlyphClasses.ttf"
CODE_POINTS_WITHOUT_GLYPH_CLASSES = [0x61, 0x62, 0x63, 0x64, 0x0301]
EXTRA_GLYPHS_WITHOUT_GLYPH_CLASSES = ["a_b", "b_d", "acute_a", "c.alt"]
FEATURES_WITHOUT_GLYPH_CLASSES = """
languagesystem DFLT dflt; languagesystem latn dflt;
lookup Ligate { sub u0061 u0062 by a_b; sub u0062 u0064 by b_d; sub u0301 u0061 by acute_a; } Ligate;
lookup Multiple { sub a_b by u0063 u0064; sub b_d by u0063; sub acute_a by u0062 u0062; } Multiple;
lookup SkipLigatures { lookupflag IgnoreLigatures; sub u0063 by c.alt; } SkipLigatures;
feature liga { lookup Ligate; lookup Multiple; lookup SkipLigatures; } liga;
"""
TEXTS_WITHOUT_GLYPH_CLASSES = ["ab", "bd", "d́a", "c", "d́"]

INDIC_FONT = "LigaturePropertiesIndic.ttf"
INDIC_CODE_POINTS = [0x0915, 0x0924, 0x0928, 0x092A, 0x0930, 0x093F, 0x094D]
INDIC_EXTRA_GLYPHS = ["ra.alt", "reph", "ta.alt", "tapref"]
INDIC_FEATURES = """
languagesystem DFLT dflt; languagesystem dev2 dflt;
lookup Sequence { sub u0930 by ra.alt; sub u0928 by u0928 u0928; } Sequence;
feature ccmp { lookup Sequence; } ccmp;
feature rphf { sub ra.alt u094D by reph; } rphf;
lookup TaAlt { sub u0924 by ta.alt; } TaAlt;
lookup AfterKa { sub u0915 u094D u0924' lookup TaAlt; } AfterKa;
lookup Pref { sub u094D u0924 by tapref; } Pref;
feature pref { lookup AfterKa; lookup Pref; } pref;
"""
INDIC_TEXTS = ["र्क", "क्ति", "प्ति", "क्त",
               "प्त"]


NESTED_FONT = "LigaturePropertiesNested.ttf"
NESTED_CODE_POINTS = [0x61, 0x62, 0x63, 0x64, 0x0301]
NESTED_EXTRA_GLYPHS = ["a_b", "a_b_c", "d_c"]
NESTED_FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
markClass [u0301] <anchor 0 0> @Accent;
lookup Pair { sub u0061 u0062 by a_b; } Pair;
lookup Triple { lookupflag IgnoreMarks; sub a_b u0063 by a_b_c; sub u0064 u0063 by d_c; } Triple;
feature liga { lookup Pair; lookup Triple; } liga;
feature mark {
    pos ligature a_b_c <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent
        ligComponent <anchor 1300 500> mark @Accent;
    pos ligature d_c <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent;
} mark;
table GDEF { GlyphClassDef [u0061 u0062 u0063 u0064], [a_b a_b_c d_c], [u0301], ; } GDEF;
"""
NESTED_TEXTS = ["ab́c", "d́c", "abć"]

COMPONENTS_FONT = "LigaturePropertiesComponents.ttf"
COMPONENTS_CODE_POINTS = [0x61, 0x65, 0x66, 0x78, 0x79, 0x7A, 0x0300, 0x0301]
COMPONENTS_EXTRA_GLYPHS = ["eacute", "eacute_f", "x_y", "p1", "p2", "z_p1", "a1", "a2", "a12", "f16"]
COMPONENTS_FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
markClass [u0300 u0301 p2] <anchor 0 0> @Accent;
lookup BaseMark { sub u0065 u0301 by eacute; } BaseMark;
lookup Pair { sub u0078 u0079 by x_y; } Pair;
lookup Split { sub x_y by p1 p2; sub u0061 by a1 a2; } Split;
lookup Ligate { lookupflag IgnoreMarks; sub eacute u0066 by eacute_f; sub u007A p1 by z_p1; sub a1 a2 by a12; } Ligate;
lookup Sixteen {
    sub u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066 u0066
        by f16;
} Sixteen;
feature liga { lookup BaseMark; lookup Pair; lookup Split; lookup Ligate; lookup Sixteen; } liga;
feature mark {
    pos ligature eacute_f <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent;
    pos ligature z_p1 <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent
        ligComponent <anchor 1300 500> mark @Accent;
    pos ligature a12 <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent
        ligComponent <anchor 1300 500> mark @Accent;
} mark;
table GDEF {
    GlyphClassDef [u0061 u0065 u0066 u0078 u0079 u007A eacute p1 a1 a2], [eacute_f x_y z_p1 a12 f16],
        [u0300 u0301 p2], ;
} GDEF;
"""
COMPONENTS_TEXTS = ["é̀f", "éf̀", "zxy", "à"]
COMPONENTS_FALLBACK_FONT = "LigaturePropertiesComponentsFallback.ttf"
COMPONENTS_FALLBACK_TEXTS = ["é̀f", "éf̀", "à", "f" * 16 + "̀"]

BITS_FONT = "LigaturePropertiesBits.ttf"
BITS_CODE_POINTS = [0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x78, 0x0301]
BITS_GLYPHS = " ".join("g%02d" % i for i in range(1, 19))
BITS_EXTRA_GLYPHS = ["a_b", "c_d", "e_e", "f18"] + BITS_GLYPHS.split()
BITS_FEATURES = """
languagesystem DFLT dflt; languagesystem latn dflt;
markClass [u0301] <anchor 0 0> @Accent;
lookup First { sub u0061 u0062 by a_b; } First;
lookup Fill { sub u0065 u0065 by e_e; } Fill;
lookup Last { lookupflag IgnoreMarks; sub u0063 u0064 by c_d; } Last;
lookup Delete { sub c_d by NULL; } Delete;
lookup Eighteen { lookupflag IgnoreMarks; sub F18 by f18; } Eighteen;
lookup Split { sub u0078 by G18; } Split;
feature liga { lookup First; lookup Fill; lookup Last; lookup Delete; lookup Eighteen; lookup Split; } liga;
feature mark {
    pos base g01 <anchor 300 500> mark @Accent;
    pos ligature a_b <anchor 100 500> mark @Accent ligComponent <anchor 700 500> mark @Accent;
    pos ligature f18 ANCHORS;
} mark;
table GDEF { GlyphClassDef [u0061 u0062 u0063 u0064 u0065 u0066 u0078 G18], [a_b c_d e_e f18], [u0301], ; } GDEF;
""".replace("F18", " ".join(["u0066"] * 18)).replace("G18", BITS_GLYPHS).replace(
    "ANCHORS", " ligComponent ".join("<anchor %d 500> mark @Accent" % (100 * i) for i in range(1, 19)))
BITS_TEXTS = ["abćd" + "ee" * 6, "abćd" + "ee" * 5, "f" * 16 + "́ff", "f" * 17 + "́f", "x́"]

CIRCLE_FONT = "LigaturePropertiesCircle.ttf"
CIRCLE_GDEF_FONT = "LigaturePropertiesCircleGdef.ttf"
CIRCLE_CODE_POINTS = [0x0915, 0x093F, 0x0941, 0x1780, 0x17BB, 0x1000, 0x102D, 0x1B13, 0x1B36, 0x25CC]
CIRCLE_EXTRA_GLYPHS = ["circle_u", "circle_u.alt", "u25CC.alt"]
CIRCLE_FEATURES = """
languagesystem DFLT dflt; languagesystem dev2 dflt; languagesystem khmr dflt; languagesystem mym2 dflt;
languagesystem bali dflt;
feature blws {
    sub u25CC u0941 by circle_u; sub u25CC u17BB by circle_u; sub u25CC u102D by circle_u; sub u25CC u1B36 by circle_u;
} blws;
lookup SkipLigatures { lookupflag IgnoreLigatures; sub circle_u by circle_u.alt; } SkipLigatures;
lookup SkipBases { lookupflag IgnoreBaseGlyphs; sub u25CC by u25CC.alt; } SkipBases;
feature psts { lookup SkipLigatures; lookup SkipBases; } psts;
"""
CIRCLE_GDEF = """
table GDEF {
    GlyphClassDef [u0915 u1780 u1000 u1B13 u25CC u25CC.alt], [circle_u circle_u.alt], [u093F u0941 u17BB u102D u1B36], ;
} GDEF;
"""
CIRCLE_TEXTS = ["ु", "◌ु", "ុ", "ိ", "ᬶ", "ि", "◌ि"]


def build(file_name, code_points, features, extra_glyphs, without_gdef=False, without_gpos=False):
    path = build_font(file_name, code_points, features, extra_glyphs=extra_glyphs)
    if without_gdef or without_gpos:
        font = TTFont(path)
        for tag, remove in (("GDEF", without_gdef), ("GPOS", without_gpos)):
            if remove and tag in font:
                del font[tag]
        font.save(path)
    return load_font(path)


def main():
    rows = []
    for file_name, code_points, features, extra_glyphs, without_gdef, texts in [
            (FONT, CODE_POINTS, FEATURES, EXTRA_GLYPHS, False, TEXTS),
            (FONT_WITHOUT_GLYPH_CLASSES, CODE_POINTS_WITHOUT_GLYPH_CLASSES, FEATURES_WITHOUT_GLYPH_CLASSES,
             EXTRA_GLYPHS_WITHOUT_GLYPH_CLASSES, True, TEXTS_WITHOUT_GLYPH_CLASSES),
            (INDIC_FONT, INDIC_CODE_POINTS, INDIC_FEATURES, INDIC_EXTRA_GLYPHS, False, INDIC_TEXTS),
            (NESTED_FONT, NESTED_CODE_POINTS, NESTED_FEATURES, NESTED_EXTRA_GLYPHS, False, NESTED_TEXTS),
            (BITS_FONT, BITS_CODE_POINTS, BITS_FEATURES, BITS_EXTRA_GLYPHS, False, BITS_TEXTS),
            (CIRCLE_FONT, CIRCLE_CODE_POINTS, CIRCLE_FEATURES, CIRCLE_EXTRA_GLYPHS, True, CIRCLE_TEXTS),
            (CIRCLE_GDEF_FONT, CIRCLE_CODE_POINTS, CIRCLE_FEATURES + CIRCLE_GDEF, CIRCLE_EXTRA_GLYPHS, False,
             CIRCLE_TEXTS)]:
        hb_font = build(file_name, code_points, features, extra_glyphs, without_gdef)
        rows.extend([file_name, text, shape_line(hb_font, text)[0]] for text in texts)
    for file_name, without_positioning, texts in [(COMPONENTS_FONT, False, COMPONENTS_TEXTS),
                                                  (COMPONENTS_FALLBACK_FONT, True, COMPONENTS_FALLBACK_TEXTS)]:
        hb_font = build(file_name, COMPONENTS_CODE_POINTS, COMPONENTS_FEATURES, COMPONENTS_EXTRA_GLYPHS,
                        without_positioning, without_positioning)
        rows.extend([file_name, text, shape_line(hb_font, text)[0]] for text in texts)
    write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
