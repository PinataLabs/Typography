#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds TextShaper.ttf and writes TextShaper.harfbuzz.json, the glyphs that HarfBuzz gives for a run of text: the glyph
ID, the cluster, the advance, and the x and y offset of each glyph in visual order, in font units.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_text_shaper_reference.py

The script does not read the HarfBuzz source. It shapes each case with the script, language, direction and features
that the case lists, and writes what HarfBuzz returns. A cluster is the UTF-16 index of the first character of the
glyph, as HarfBuzz gives it at its default cluster level. uharfbuzz counts code points, so the script converts them.

TextShaper.ttf has empty glyphs 600 wide. Its features:

* `liga`: f i, f f and f f i.
* `dlig`: a b, with IgnoreMarks, so that a mark between the two letters does not stop the ligature.
* `rlig` in the script `arab` only: a b. A caller that names the script Arabic gets it for Latin letters.
* `locl` in the language `TRK `: i becomes a glyph of its own.
* `smcp`: a and b become small capitals. It is off unless the caller turns it on.
* `kern`: A V is 80 units closer, and o l is 700 units closer, which leaves o with a negative advance. The language
  system `TRK ` of `latn` has no `kern` feature.
* `mark`: the marks U+0301 and U+0323 attach above and below e and a.
* `mkmk`: U+0301 attaches above U+0323, to stack the marks.

The font has no precomposed e acute, so the shaper decomposes it, and it has i diaeresis, so the shaper composes i and
U+0308. It also has a `kern` table, which HarfBuzz reads only when the GPOS table has no `kern` feature for the script
and the language: T o is 100 units closer, and A V is 50 units closer, where GPOS makes it 80.

The cases of real faces take the letters and marks of a block from the cmap table of the face. Each case is a base with
one mark, a base with two marks, and a word of bases with marks, so that the marks of the face are on show. Each face
also has words of its script, with the conjuncts, the reordered vowel signs, the ligatures and the vowel points that
the script uses. The faces are those of the shaping tests: Latin, Greek and Cyrillic, Hebrew, Arabic, the Indic scripts,
Khmer, Myanmar, Balinese and Hangul.

Other cases:

* TextShaperLarge.ttf, a font of 16384 units to the em with wide glyphs, so that an advance is above 32767 or below zero,
  and a mark that moves by more than 32767 units.
* TextShaperArabic.ttf, an Arabic font with the letters beh and alef and their presentation forms, whose GSUB table has the
  four joining forms for the language system `URD ` of Arabic only, so that HarfBuzz joins the letters with the forms of the
  font in Urdu, and with the glyphs of the presentation forms in any other language.
* Features that the caller turns off, and languages: Hebrew points without the `mark` feature, which HarfBuzz composes to
  presentation forms; the reph of Devanagari without `rphf`; Arabic fonts with no joining forms of their own, with each
  of isol, fina, medi and init off; Segoe UI in Turkish, whose language system has no `kern` feature, so that the `kern`
  table applies; and Sumana in the language systems of Marathi and Nepali, which have no Indic features.
* Devanagari syllables with many vowel signs, cantillation marks, conjoined consonants or joiners, which HarfBuzz keeps
  in one syllable however many there are.
* Runs with no direction, so that HarfBuzz guesses it from the script: digits and brackets in an Arabic, a Hebrew and a
  Latin run, and runs with a strong character.
* Variable fonts at three weights each, with the advances and the GPOS deltas that the weight gives.
* Emoji with a variation selector, a skin tone, a joiner, a tag sequence and regional indicators.
* Characters that a face has no glyph for, to show which of them HarfBuzz keeps in the cluster before them, among them the
  halfwidth katakana sound marks and the other characters of the grapheme cluster class Extend.
* Two subsets of Noto Sans KR that the script writes into NotoSansKRSubsets, one without the syllables U+AC00 and
  U+AC01 and one without the leading consonant U+1100, so that HarfBuzz can neither compose nor take apart some
  syllables. The folder has the SIL Open Font License of Noto Sans KR, which lets a modified version be shared.
* Four fonts of empty glyphs for the Hangul shaper, with jamo features in GPOS, tone marks 0 wide, a .notdef 0 wide, a
  tone mark with a COLR layer 0 wide, and a syllable that the font maps only with a variation selector.

* Runs in a direction that is not the one of their script: Latin from right to left, also inside RLO and PDF, Hebrew
  points and Arabic letters from left to right, and Arabic digits from left to right. HarfBuzz shapes such a run in the
  direction of its script with its grapheme clusters in reverse, so "i f" from right to left gives the ligature f i, and
  "f i" does not. A run of digits of a right-to-left script with no letter keeps its order. Fonts of the normalization
  tests show such runs with marks in their fallback places and with a `kern` table.

TextShaperTests and TextShaperPositionTests read the references.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import unicodedata

import harfbuzz_reference as ref
import uharfbuzz as hb
from fontTools import subset
from fontTools.colorLib.builder import buildCOLR, buildCPAL
from fontTools.ttLib import TTFont, newTable
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable
from fontTools.ttLib.tables._k_e_r_n import KernTable_format_0

REFERENCE = os.path.join(ref.FONTS, "TextShaper.harfbuzz.json")
FONT = "TextShaper.ttf"


def U(*groups):
    """Gives the string of the code points that the hexadecimal groups list, as in U("0061 0301")."""
    return "".join(chr(int(c, 16)) for g in groups for c in g.split())


# The glyphs of TextShaper.ttf, by code point. The glyph of a code point is named u and its hexadecimal value.
CODE_POINTS = [0x20, 0x41, 0x56, 0x54, 0x61, 0x62, 0x63, 0x65, 0x66, 0x69, 0x6C, 0x6F, 0xEF, 0x0301, 0x0308, 0x0323,
               0x200C, 0x200D]
EXTRA_GLYPHS = ["f_i", "f_f", "f_f_i", "a_b", "i.trk", "a.sc", "b.sc"]

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem latn TRK;
languagesystem arab dflt;

markClass u0301 <anchor 0 600> @ABOVE;
markClass u0323 <anchor 0 -100> @BELOW;
markClass u0301 <anchor 0 800> @ABOVE_MARK;

feature liga {
    sub u0066 u0066 u0069 by f_f_i;
    sub u0066 u0066 by f_f;
    sub u0066 u0069 by f_i;
} liga;

feature dlig {
    lookupflag IgnoreMarks;
    sub u0061 u0062 by a_b;
} dlig;

feature rlig {
    script arab;
    sub u0061 u0062 by a_b;
} rlig;

feature locl {
    script latn;
    language TRK;
    sub u0069 by i.trk;
} locl;

feature smcp {
    sub u0061 by a.sc;
    sub u0062 by b.sc;
} smcp;

lookup KERN_PAIRS {
    pos u0041 u0056 -80;
    pos u006F u006C -700;
} KERN_PAIRS;

feature kern {
    script DFLT;
    lookup KERN_PAIRS;
    script latn;
    lookup KERN_PAIRS;
    script arab;
    lookup KERN_PAIRS;
} kern;

feature mark {
    pos base u0065 <anchor 300 700> mark @ABOVE;
    pos base u0061 <anchor 300 700> mark @ABOVE;
    pos base u0065 <anchor 300 0> mark @BELOW;
    pos base u0061 <anchor 300 0> mark @BELOW;
} mark;

feature mkmk {
    pos mark u0323 <anchor 0 600> mark @ABOVE_MARK;
} mkmk;

table GDEF {
    GlyphClassDef [u0041 u0056 u0054 u0061 u0062 u0063 u0065 u0066 u0069 u006C u006F u00EF a_b i.trk a.sc b.sc],
                  [f_i f_f f_f_i],
                  [u0301 u0308 u0323],
                  ;
} GDEF;
"""

# TextShaperLarge.ttf has W 40960 wide, o 20000 wide and i 8192 wide in an em of 16384 units. A pair kern moves the advance of
# the first glyph by up to 32000 units, so the advances come to 8960 and 50000, below zero, and above 65535. A mark on
# W moves back by the advance of W.
LARGE_FONT = "TextShaperLarge.ttf"
LARGE_CODE_POINTS = [0x20, 0x57, 0x69, 0x6F, 0x0301]
LARGE_ADVANCES = {0x57: 40960, 0x6F: 20000, 0x69: 8192, 0x20: 8192, 0x0301: 0}
LARGE_FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;

markClass u0301 <anchor 0 0> @ABOVE;

feature kern {
    pos u0057 u0069 -32000;
    pos u0069 u006F -12000;
    pos u006F u0069 30000;
    pos u0057 u0057 32000;
} kern;

feature mark {
    pos base u0057 <anchor 0 20000> mark @ABOVE;
    pos base u006F <anchor 30000 20000> mark @ABOVE;
} mark;

table GDEF {
    GlyphClassDef [u0057 u0069 u006F], , [u0301], ;
} GDEF;
"""
LARGE_TEXTS = ["Wi", "io", "oi", "WW", "Wio", "WiW", "o" + U("0301"), "W" + U("0301"), "W" + U("0301 0301"), "W o"]

# A run of digits and brackets has no strong character, so HarfBuzz gives it the direction of its script. The runs that have a
# strong character are as the first character says. These cases give no direction.
AUTO_DIRECTION_CASES = [
    ("AutoDirectionNoStrongArabic", "123 ()", {"script": "Arab"}),
    ("AutoDirectionNoStrongHebrew", "123 ()", {"script": "Hebr"}),
    ("AutoDirectionNoStrongLatin", "123 ()", {"script": "Latn"}),
    ("AutoDirectionNoStrongNoScript", "123 ()", {}),
    ("AutoDirectionStrongHebrew", U("05D0 05D1") + " 123", {"script": "Hebr"}),
    ("AutoDirectionStrongArabicAfterDigits", "12 " + U("0628 0627"), {"script": "Arab"}),
    ("AutoDirectionStrongLatin", "ab 123", {"script": "Latn"}),
]

# TextShaperArabic.ttf has the beh and the alef with the glyphs of their presentation forms. The GSUB table has isol, fina, init and medi
# for the language system URD of arab only, and none for the others.
ARABIC_FONT = "TextShaperArabic.ttf"
ARABIC_CODE_POINTS = [0x20, 0x0627, 0x0628, 0xFE8D, 0xFE8E, 0xFE8F, 0xFE90, 0xFE91, 0xFE92]
ARABIC_EXTRA_GLYPHS = ["beh.isol", "beh.fina", "beh.init", "beh.medi"]
ARABIC_FEATURES = """
languagesystem DFLT dflt;
languagesystem arab dflt;
languagesystem arab URD;

feature isol { script arab; language URD; sub u0628 by beh.isol; } isol;
feature fina { script arab; language URD; sub u0628 by beh.fina; } fina;
feature init { script arab; language URD; sub u0628 by beh.init; } init;
feature medi { script arab; language URD; sub u0628 by beh.medi; } medi;
"""
ARABIC_TEXTS = [U("0628 0628 0628"), U("0628 0627 0628 0020 0628")]
ARABIC_LANGUAGES = [None, ("ur", "URD "), ("ar", "ARA ")]

# Each case is (name, font, text, options). The options can have `script`, `language`, `direction` and `features`.
SYNTHETIC_CASES = [
    ("Ligature", "fi", {}),
    ("LigatureThree", "ffi", {}),
    ("LigatureInWord", "office", {}),
    ("LigatureOff", "ffi", {"features": {"liga": False}}),
    ("LigatureOffAndKernOn", "fi", {"features": {"liga": False, "kern": True}}),
    ("LigatureStoppedByZwnj", "f" + U("200C") + "i", {}),
    ("LigatureThroughZwj", "f" + U("200D") + "i", {}),
    ("LigatureWithMarkBetween", "f" + U("0301") + "i", {}),
    ("LigatureIgnoringMarks", "a" + U("0301") + "b", {"features": {"dlig": True}}),
    ("LigatureIgnoringMarksWithTwoMarks", "a" + U("0301 0323") + "b", {"features": {"dlig": True}}),
    ("LigatureThenMark", "fi" + U("0301"), {}),
    ("ScriptOnlyFeatureNotAppliedToLatin", "ab", {}),
    ("ScriptOnlyFeatureAppliedWhenScriptIsArabic", "ab", {"script": "Arab", "direction": "rtl"}),
    ("Language", "ii", {}),
    ("LanguageTurkish", "ii", {"language": ("tr", "TRK ")}),
    ("LanguageWithoutLookups", "ii", {"language": ("ro", "ROM ")}),
    ("SmallCapsOff", "ab", {}),
    ("SmallCapsOn", "ab", {"features": {"smcp": True}}),
    ("Kerning", "AVA", {}),
    ("KerningOff", "AVA", {"features": {"kern": False}}),
    ("NegativeAdvance", "ole", {}),
    ("MarkAbove", "e" + U("0301"), {}),
    ("MarkAboveAndBelow", "e" + U("0301 0323"), {}),
    ("MarkAboveAndBelowReversed", "e" + U("0323 0301"), {}),
    ("MarkAboveOnSecondBase", "ae" + U("0301"), {}),
    ("MarksOnTwoBases", "a" + U("0301") + "e" + U("0323"), {}),
    ("MarkStack", "a" + U("0323 0301"), {}),
    ("MarkOff", "e" + U("0301"), {"features": {"mark": False}}),
    ("MarkWithoutBase", U("0301") + "e", {}),
    ("Decomposition", U("00E9"), {}),
    ("DecompositionInWord", "c" + U("00E9") + "c", {}),
    ("Composition", "i" + U("0308"), {}),
    ("CompositionInWord", "ci" + U("0308") + "c", {}),
    ("AstralBeforeMark", U("1F600") + "e" + U("0301"), {}),
    ("AstralAfterLigature", "fi" + U("1F600") + "e", {}),
    ("MissingGlyph", "e" + U("4E00") + "e", {}),
    ("ZeroWidthJoiner", "e" + U("200D") + "e", {}),
    ("Space", "e e", {}),
    ("RightToLeft", "fie", {"script": "Arab", "direction": "rtl"}),
    ("RightToLeftMark", "e" + U("0301") + "a", {"script": "Arab", "direction": "rtl"}),
    ("RightToLeftLigature", "fi", {"script": "Arab", "direction": "rtl"}),
    ("RightToLeftLigatureThenMark", "fi" + U("0301") + "e", {"script": "Arab", "direction": "rtl"}),
    ("RightToLeftLatin", "fie", {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinLigature", "if", {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftOverrideLatinLigature", U("202E") + "if" + U("202C"), {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinMark", "ie" + U("0301"), {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinMarkStack", "ia" + U("0323 0301"), {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinMarkWithoutBase", U("0301") + "e", {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinKerning", "VA", {"script": "Latn", "direction": "rtl"}),
    ("RightToLeftLatinKernTable", "oT", {"script": "Latn", "direction": "rtl", "language": ("tr", "TRK ")}),
    ("KernTableAfterGposKern", "AVA To", {}),
    ("KernTableForLanguageWithoutGposKern", "AVA To", {"language": ("tr", "TRK ")}),
    ("KernTableForLanguageWithoutGposKernOff", "AVA To", {"language": ("tr", "TRK "), "features": {"kern": False}}),
    ("KernTableForLanguageWithLigature", "fiAVA", {"language": ("tr", "TRK ")}),
]

# Letters and marks of a block of a real face are listed as (font, ISO 15924 code, direction, blocks of the letters,
# blocks of the marks, extra characters).
REAL_FACES = [
    ("EBGaramond-Regular.ttf", "Latn", "ltr", [(0x41, 0x7A)], [(0x0300, 0x036F)]),
    ("DejaVuSans.ttf", "Latn", "ltr", [(0x61, 0x7A)], [(0x0300, 0x036F)]),
    ("DejaVuSans.ttf", "Grek", "ltr", [(0x03B1, 0x03C9)], [(0x0300, 0x0345)]),
    ("DejaVuSans.ttf", "Cyrl", "ltr", [(0x0430, 0x044F)], [(0x0300, 0x0489)]),
    ("DejaVuSans.ttf", "Hebr", "rtl", [(0x05D0, 0x05EA)], [(0x0591, 0x05C7)]),
    ("DejaVuSans.ttf", "Arab", "rtl", [(0x0628, 0x064A)], [(0x064B, 0x0655), (0x0670, 0x0670)]),
    ("Dubai-Regular.ttf", "Arab", "rtl", [(0x0627, 0x064A)], [(0x064B, 0x0655), (0x0670, 0x0670)]),
    ("me_quran_volt_newmet.ttf", "Arab", "rtl", [(0x0627, 0x064A)], [(0x0610, 0x061A), (0x064B, 0x065F),
                                                                  (0x0670, 0x0670), (0x06D6, 0x06ED)]),
    ("TimesNewRoman.ttf", "Hebr", "rtl", [(0x05D0, 0x05EA)], [(0x0591, 0x05C7)]),
    ("Segoeui.ttf", "Hebr", "rtl", [(0x05D0, 0x05EA)], [(0x0591, 0x05C7)]),
    ("Segoeui.ttf", "Arab", "rtl", [(0x0627, 0x064A)], [(0x064B, 0x0655), (0x0670, 0x0670)]),
    ("TimesNewRoman.ttf", "Arab", "rtl", [(0x0627, 0x064A)], [(0x064B, 0x0655), (0x0670, 0x0670)]),
    ("OpenSans-Regular.ttf", "Latn", "ltr", [(0x41, 0x7A)], [(0x0300, 0x036F)]),
    ("OpenSans-Regular.ttf", "Grek", "ltr", [(0x03B1, 0x03C9)], [(0x0300, 0x0345)]),
    ("SourceSansPro-Regular.otf", "Latn", "ltr", [(0x41, 0x7A)], [(0x0300, 0x036F)]),
    ("NotoSansDevanagari-Regular.ttf", "Deva", "ltr", [(0x0915, 0x0939)], [(0x0900, 0x0903), (0x093A, 0x094F)]),
    ("Sumana-Regular.ttf", "Deva", "ltr", [(0x0915, 0x0939)], [(0x0900, 0x0903), (0x093A, 0x094F)]),
    ("NotoSansBengali-Regular.ttf", "Beng", "ltr", [(0x0995, 0x09B9)], [(0x0981, 0x0983), (0x09BC, 0x09D7)]),
    ("NotoSansGujarati-Regular.ttf", "Gujr", "ltr", [(0x0A95, 0x0AB9)], [(0x0A81, 0x0A83), (0x0ABC, 0x0ACD)]),
    ("NotoSansGurmukhi-Regular.ttf", "Guru", "ltr", [(0x0A15, 0x0A39)], [(0x0A01, 0x0A03), (0x0A3C, 0x0A4D)]),
    ("NotoSansKannada-Regular.ttf", "Knda", "ltr", [(0x0C95, 0x0CB9)], [(0x0C81, 0x0C83), (0x0CBC, 0x0CD6)]),
    ("NotoSansMalayalam-Regular.ttf", "Mlym", "ltr", [(0x0D15, 0x0D3A)], [(0x0D01, 0x0D03), (0x0D3B, 0x0D4E)]),
    ("NotoSansOriya-Regular.ttf", "Orya", "ltr", [(0x0B15, 0x0B39)], [(0x0B01, 0x0B03), (0x0B3C, 0x0B57)]),
    ("NotoSansTamil-Regular.ttf", "Taml", "ltr", [(0x0B95, 0x0BB9)], [(0x0B82, 0x0B83), (0x0BBE, 0x0BCD)]),
    ("NotoSansTelugu-Regular.ttf", "Telu", "ltr", [(0x0C15, 0x0C39)], [(0x0C00, 0x0C04), (0x0C3C, 0x0C56)]),
    ("NotoSansKhmer-Regular.ttf", "Khmr", "ltr", [(0x1780, 0x17A2)], [(0x17B6, 0x17D3)]),
    ("NotoSansMyanmar/NotoSansMyanmar-Regular.ttf", "Mymr", "ltr", [(0x1000, 0x1021)], [(0x102B, 0x103E)]),
    ("NotoSansBalinese-Regular.ttf", "Bali", "ltr", [(0x1B05, 0x1B33)], [(0x1B00, 0x1B04), (0x1B34, 0x1B44)]),
]

# Hangul syllables are not marks on a base, so a face lists the jamo that make them: a leading consonant, a vowel and a
# trailing consonant, as (font, leading, vowels, trailing).
HANGUL_FACES = [
    ("NotoSansKR-Regular.otf", [0x1100, 0x1102, 0x1109, 0x110B, 0x1112], [0x1161, 0x1165, 0x1169, 0x116E, 0x1175],
     [0x11A8, 0x11AB, 0x11BC]),
]

# Syllables that HarfBuzz leaves in jamo or takes apart, which it puts in one cluster, and syllables that compose, with and
# without a tone mark: old jamo that do not compose, a trailing consonant that does not compose with <LV>, a lone leading
# consonant, and a tone mark after a syllable and after a lone consonant.
HANGUL_CLUSTER_TEXTS = [
    U("A960 D7B0 D7CB"), U("1100 1161 D7CB"), U("AC00 11C3"), U("A960 1161 11A8"), U("AC00 11A8"), U("1100"),
    U("1100 1161 11A8"), U("1100 1161"), U("AC01 11A8"), U("1100 1100 1161"), U("AC00 302E"), U("1100 1161 11A8 302F"),
    U("A960 D7B0 D7CB 302E"), U("AC00 11C3 302F"), U("1100 302E"), U("302E"),
]

# Subsets of Noto Sans KR that lack glyphs of the full face, so that HarfBuzz cannot compose or take apart a syllable as it
# does in the full face, as (file, the characters that the subset keeps). The script writes them into the folder, which
# has the SIL Open Font License of Noto Sans KR.
HANGUL_SUBSET_FOLDER = "NotoSansKRSubsets"
HANGUL_SUBSETS = [
    # The jamo, and the syllable U+AC04 but not U+AC00 or U+AC01: HarfBuzz takes U+AC00 apart, and a trailing consonant
    # after it joins the syllable only when the two compose to U+AC04.
    ("NotoSansKR-NoAC00AC01.otf", U("0020 1100 1102 1161 1165 11A8 11AB 11C3 A960 D7B0 D7CB AC04 302E 302F 25CC")),
    # The syllables U+AC00 and U+AC04 but not U+AC01 or the leading consonant U+1100: HarfBuzz cannot take a syllable apart.
    ("NotoSansKR-No1100.otf", U("0020 AC00 AC04 1161 11A8 11AB 11C3 302E 302F 25CC")),
]

# Syllables, jamo and tone marks for the subsets: a syllable the subset lacks, a trailing consonant after it that composes
# with it, does not compose with it, or composes to a syllable that the subset lacks, and each with a tone mark.
HANGUL_SUBSET_TEXTS = [
    U("AC00"), U("AC00 11A8"), U("AC00 11C3"), U("AC00 11AB"), U("AC00 11A8 302E"), U("AC00 11C3 302E"), U("AC00 302E"),
    U("AC00 11A8 11A8"), U("AC01"), U("AC01 302E"), U("1100 1161"), U("1100 1161 302E"), U("1100 1161 11A8"),
    U("1100 1161 11A8 302E"), U("1100 302E"), U("A960 D7B0 D7CB"), U("AC00 0020 AC00 11C3 302F"), U("AC00 11C3 11C3 302E"),
    U("AC00 11C3 302E 302E"),
]

# Fonts of empty glyphs for the Hangul shaper, which build_hangul_fonts writes. Each has the jamo U+1100, U+1161, U+11A8
# and U+11C3, the syllables U+AC00 and U+B098 and the dotted circle, and lacks U+1102, U+AC01 and U+B099.
# * TextShaperHangul.ttf has the tone marks, the second of them 0 wide. Its GPOS table adds 100 to the advance of a
#   glyph with `ljmo`, 10 with `vjmo` and 1 with `tjmo`, so the advance shows which jamo features HarfBuzz gives each
#   glyph. The lookups cover the syllables too. Its `mark` feature attaches U+0301 to a tone mark and to the dotted circle.
# * TextShaperHangulNotdef.ttf lacks the tone marks, and its .notdef is 0 wide.
# * In TextShaperHangulColr.ttf, U+302E is 600 wide and its COLR layer is 0 wide.
# * TextShaperHangulUvs.ttf maps U+AC00 only with the variation selector U+FE00.
HANGUL_SHAPER_CODE_POINTS = [0x20, 0x1100, 0x1161, 0x11A8, 0x11C3, 0xAC00, 0xB098, 0x25CC]
HANGUL_SHAPER_FEATURES = """
languagesystem DFLT dflt;
languagesystem hang dflt;
feature ljmo { pos [u1100 uAC00 uB098] <0 0 100 0>; } ljmo;
feature vjmo { pos [u1161 uAC00 uB098] <0 0 10 0>; } vjmo;
feature tjmo { pos [u11A8 u11C3 uAC00 uB098] <0 0 1 0>; } tjmo;
markClass u0301 <anchor 0 600> @ABOVE;
feature mark {
    pos base u25CC <anchor 300 700> mark @ABOVE;
    pos base u302E <anchor 100 700> mark @ABOVE;
} mark;
"""
HANGUL_SHAPER_TEXTS = [
    U("AC00"), U("1100 1161"), U("AC00 11A8"), U("AC00 11C3"), U("1100 1161 11C3"), U("11A8"), U("1100 11A8"), U("B099"),
    U("B099 11A8"), U("AC00 302E"), U("AC00 302F"), U("1100 1161 11C3 302E"), U("302E"), U("302F"), U("1100 302E"),
    U("1100 302F"), U("302E 0301"), U("302F 0301"), U("1100 302E 0301"), U("AC00 FE00"),
    # A tone mark after a default-ignorable character gets a dotted circle, and both go over the syllable before it.
    U("AC00 FE00 302E"), U("AC00 034F 302E"), U("AC00 200D 302E"),
]


# Words of each script with the marks that are in use: vowel points, conjuncts, reordered vowel signs, ligatures.
ARABIC_WORDS = ["بِسْمِ اللَّهِ الرَّحْمَنِ الرَّحِيمِ", "مُحَمَّد", "السَّلَامُ عَلَيْكُمْ", "لا إله إلا الله", "لَأَ لِإ"]
HEBREW_WORDS = ["בְּרֵאשִׁית בָּרָא אֱלֹהִים", "שָׁלוֹם", "אֲנִי", "וַיְהִי"]
WORDS = {
    ("EBGaramond-Regular.ttf", "Latn"): ["office", "affluent fifty", "ffl ffi fl fi", "caf" + U("00E9 0020 006E 0061 00EF 0076 0065 0020 00C5") + "str" + U("00F6") + "m", "cafe" + U("0301")],
    ("DejaVuSans.ttf", "Latn"): ["office", "cafe" + U("0301") + " na" + U("0308") + "ve", "a" + U("0323 0301")],
    ("DejaVuSans.ttf", "Arab"): ARABIC_WORDS,
    ("DejaVuSans.ttf", "Hebr"): HEBREW_WORDS,
    ("Dubai-Regular.ttf", "Arab"): ARABIC_WORDS,
    ("me_quran_volt_newmet.ttf", "Arab"): ARABIC_WORDS,
    ("TimesNewRoman.ttf", "Hebr"): HEBREW_WORDS,
    ("Segoeui.ttf", "Hebr"): HEBREW_WORDS,
    ("Segoeui.ttf", "Arab"): ARABIC_WORDS,
    ("TimesNewRoman.ttf", "Arab"): ARABIC_WORDS,
    ("OpenSans-Regular.ttf", "Latn"): ["office", "cafe" + U("0301") + " na" + U("0308") + "ve", "a" + U("0323 0301")],
    ("SourceSansPro-Regular.otf", "Latn"): ["office", "affluent fifty", "cafe" + U("0301") + " na" + U("0308") + "ve", "a" + U("0323 0301")],
    ("NotoSansDevanagari-Regular.ttf", "Deva"): ["संस्कृतम्", "हिन्दी", "क्षत्रिय", "कर्म", "दुःख", "ज्ञान", "श्री", "किताब कुत्ता"],
    ("Sumana-Regular.ttf", "Deva"): ["संस्कृतम्", "हिन्दी", "क्षत्रिय", "कर्म", "दुःख", "ज्ञान", "श्री"],
    ("NotoSansBengali-Regular.ttf", "Beng"): ["বাংলা", "ভাষা", "ক্ষমা", "কোথায়", "সংস্কৃত", "কৌশল"],
    ("NotoSansGujarati-Regular.ttf", "Gujr"): ["ગુજરાતી", "ક્ષેત્ર", "કર્મ"],
    ("NotoSansGurmukhi-Regular.ttf", "Guru"): ["ਪੰਜਾਬੀ", "ਸਿੱਖ", "ਕਿਤਾਬ"],
    ("NotoSansKannada-Regular.ttf", "Knda"): ["ಕನ್ನಡ", "ಕ್ಷಮೆ", "ಕೊಡು"],
    ("NotoSansMalayalam-Regular.ttf", "Mlym"): ["മലയാളം", "ക്ഷമ", "കൊടു"],
    ("NotoSansOriya-Regular.ttf", "Orya"): ["ଓଡ଼ିଆ", "କ୍ଷମା", "କୌ"],
    ("NotoSansTamil-Regular.ttf", "Taml"): ["தமிழ்", "கொடு", "கௌ"],
    ("NotoSansTelugu-Regular.ttf", "Telu"): ["తెలుగు", "క్ష", "కొ"],
    ("NotoSansKhmer-Regular.ttf", "Khmr"): ["ខ្មែរ", "ភាសាខ្មែរ", "ស្រុក", "កើត"],
    ("NotoSansMyanmar/NotoSansMyanmar-Regular.ttf", "Mymr"): ["မြန်မာ", "ဘာသာစကား", "ကျွန်ုပ်"],
    ("NotoSansBalinese-Regular.ttf", "Bali"): ["ᬩᬮᬶ", "ᬩᬲᬩᬮᬶ", "ᬓ᭄ᬱ"],
}

# Emoji with a variation selector, a skin tone, a joiner or a pair of regional indicators, which the font draws as one glyph
# or as several, with the glyph IDs and the clusters of HarfBuzz either way.
EMOJI_FACES = [
    ("Twemoji Mozilla.ttf", [
        U("2764 FE0F"), U("2764 FE0F 0061"), "a" + U("2764 FE0F 2764"), U("1F44D 1F3FD"), U("1F44D 1F3FD 1F44D"),
        U("1F468 200D 1F469 200D 1F467"), U("1F468 200D 1F469") + "a", U("1F1E9 1F1EA"), U("1F1E9 1F1EA 1F1EB 1F1F7"),
        "1" + U("FE0F 20E3"), "1" + U("FE0F 20E3 0032"), U("1F3F4 E0067 E0062 E0065 E006E E0067 E007F"),
        U("1F600") + "a" + U("1F601"),
    ]),
]

# Characters that the face has no glyph for are still in clusters, as HarfBuzz joins them: after a zero width joiner, a
# pictograph joins its cluster, and the second of a pair of regional indicators does.
CLUSTER_FACES = [
    ("EBGaramond-Regular.ttf", "Latn", [
        U("1F468 200D 1F469 200D 1F467"), "a" + U("200D 1F468") + "b", U("200D 1F468"), "a" + U("200D") + "b",
        U("1F1E9 1F1EA"), U("1F1E9 1F1EA 1F1EB 1F1F7"), U("1F1E9 1F1EA 1F1EB"), "a" + U("1F1E9") + "b",
        U("1F1E9 1F1E9 1F1E9 1F1E9 1F1E9"), U("2764 FE0F 200D 1F525"), U("1F44D 1F3FD") + "a" + U("1F44D 1F3FD"),
        "1" + U("FE0F 20E3") + "a", U("1F3F4 E0067 E0062") + "a", "a" + U("200C") + "b", "a" + U("034F") + "b",
        # What continues a cluster follows the grapheme cluster class Extend, and not a list of characters: the halfwidth
        # katakana sound marks (letters, with Grapheme_Extend), an emoji modifier and a tag after a character that is no
        # emoji, a spacing mark that Unicode keeps for canonical equivalence, and a spacing mark, an enclosing mark and a
        # tone mark. The zero width non-joiner is Extend too, and ends a cluster.
        U("FF76 FF9E FF8A FF9F"), U("30AB FF9E 30AB"), U("4E00 FF9F 4E00"), U("4E00 1F3FB 4E00"), U("4E00 E0020 E007F 4E00"),
        U("4E00 09BE 4E00"), U("4E00 0903 4E00"), U("4E00 20DD 4E00"), U("4E00 302E 4E00"), U("4E00 200C 4E00"),
        U("4E00 200D 4E00"), U("4E00 200D 1F468"),
    ]),
]

# Variable fonts at the default and at other values of the weight axis: HVAR changes the advances, and the GPOS deltas move
# the pairs and the marks. The advance and the offsets are whole font units, as HarfBuzz rounds them.
VARIABLE_FACES = [
    ("Teko/Teko-Variable.ttf", [300, 450, 700], [
        "AVATAR To", "Wa Yo", "fi ffl", U("0939 093F 0928 094D 0926 0940"), U("0915 094D 0937 0924 094D 0930 093F 092F"),
        U("0915 093C 094D 0937 093F 0902"),
    ]),
    ("SourceSans3/SourceSans3VF-Upright.otf", [200, 400, 900], [
        "AVATAR To", "Wa Yo", "fi ffl office", "e" + U("0301"), "a" + U("0323 0301"), "o" + U("0302 0303 0301"),
        "A" + U("030A") + "ngstr" + U("00F6") + "m", "f" + U("0301") + "i",
    ]),
]

# Hebrew points with a letter, shaped with and without the mark feature. Without it, HarfBuzz composes the letter and the
# point to a presentation form when the font has one.
HEBREW_POINTS = ["שׁ", "שּׁ", "בּ", "וֹ", "בֿ", "יִ"]

# Hebrew words with points from left to right, which HarfBuzz shapes from right to left with their grapheme clusters in
# reverse.
LEFT_TO_RIGHT_HEBREW = [U("05E9 05C1 05B8 05DC 05D5 05B9 05DD"), U("05D1 05BC 05B0 05E8 05B5 05D0 05E9 05B4 05C1 05D9 05EA")]

# Arabic-Indic digits from left to right keep their order. A letter among them makes HarfBuzz reverse the run.
LEFT_TO_RIGHT_ARABIC_DIGITS = [U("0661 0662 0663"), U("0661 0662 0020 0628 0627")]

# Runs against the direction of their script in fonts of the normalization tests: (font, script, direction, texts).
# NormalizationHebrew.ttf and NormalizationScan.ttf have no GPOS, so the marks take their fallback places, and
# HebrewKernMark.ttf has a kern table, which kerns the pairs in the order that HarfBuzz shapes the run in.
AGAINST_SCRIPT_FACES = [
    ("NormalizationHebrew.ttf", "Hebr", "ltr", [U("05E9 05C1 05B8 05DC 05D5 05B9 05DD")]),
    ("NormalizationScan.ttf", "Latn", "rtl", ["ie" + U("0301 0323") + "a"]),
    ("HebrewKernMark.ttf", "Latn", "rtl", ["a" + U("0301") + "b", "ba" + U("0301")]),
    ("HebrewKernMark.ttf", "Hebr", "ltr", [U("05D0 05B8 05D1")]),
]

# Latin words in a font with a GPOS kern feature and a kern table, in a language whose language system has no kern feature.
KERN_WORDS = ["AVATAR To", "Wa Yo", "Te AV", "To", "LT"]

# Devanagari with the rphf feature on and off. Without it, a ra and a virama before a consonant do not form a reph.
REPH_FACES = ["NotoSansDevanagari-Regular.ttf", "Sumana-Regular.ttf"]
REPH_WORDS = [U("0930 094D 0915"), U("0915 0930 094D 092E"), U("0938 0930 094D 0935 0924")]

# Sumana has no Indic features in the language systems of Marathi and Nepali, so the shaper finds no reph, half form or
# conjunct there, and HarfBuzz takes the default language system for any other language. In ta, virama, ra, i, no
# feature joins the glyphs, so the vowel sign that goes before its consonant moves to the ra after the virama, and its
# cluster joins the ra only.
LANGUAGE_FACES = [("Sumana-Regular.ttf", "Deva", [("mr", "MAR "), ("ne", "NEP "), ("hi", "HIN ")],
                   [U("0938 0902 0938 094D 0915 0943 0924 092E 094D"), U("0939 093F 0928 094D 0926 0940"), U("0915 0930 094D 092E"),
                    U("0926 0941 0903 0916"), U("0936 094D 0930 0940"), U("0924 094D 0930 093F")])]

# Fonts with the Arabic presentation forms and no GSUB table, or a GSUB table with other features. HarfBuzz joins the
# letters with the forms of the font when the font has none of isol, fina, medi and init, and only if all four are planned.
ARABIC_FALLBACK_FONTS = ["NormalizationArabicFallback.ttf", "NormalizationArabicFallbackWithoutMedial.ttf",
                         "NormalizationArabicFallbackInit.ttf"]
ARABIC_FALLBACK_WORDS = [U("0622 0627 0628"), U("0628 0628 0628"), U("0644 0627 0020 0633 0644 0645")]
JOINING_FEATURES = ["isol", "fina", "medi", "init"]

# Devanagari syllables with more of a repeated part than an Indic syllable machine with a bounded count would take: vowel
# signs after a base, after a dotted circle and alone, cantillation marks, consonants joined by a virama, and joiners
# before a vowel sign. HarfBuzz keeps each in one cluster with no dotted circle inside it.
LONG_SYLLABLE_FACE = "NotoSansDevanagari-Regular.ttf"
LONG_SYLLABLES = [
    U("0947 0947 0947 0947 0947"), U("0947 0947 0947 0947 0947 0947"), U("0915 0947 094E 0963 0947 0946"),
    U("0947 094E 0963 0947 0946"), U("0947 094E 0963 0947"), U("094E 0963 0947 0946"), U("25CC 0947 0947 0947 0947 0947"),
    U("0915 0947 0947 0947 0947 0947 0947 0947 0947"), U("0915 0951 0951 0951 0951 0951"),
    U("0915 094D 0915 094D 0915 094D 0915 094D 0915 094D 0915"), U("0915 200D 200D 200D 200D 200D 0947"),
]

# Indic text where the syllable grammar and the categories of HarfBuzz 15.0.0 decide the syllables: a consonant with
# stacker before a consonant, a syllable modifier with no position alone or before a vowel sign, a joiner, virama, joiner
# and ra after a vowel sign, and characters whose category HarfBuzz overrides or leaves out of its blocks.
INDIC_GRAMMAR_FACES = [
    ("NotoSansDevanagari-Regular.ttf", "Deva", [
        U("1CF5 0915"), U("1CF5 0915 093F"), U("1CF6 0915 094D 0937"), U("1CF5 00A0"), U("1CF5 25CC"), U("1CF5"),
        U("1CF5 093F"), U("00B2"), U("0915 00B2"), U("0915 00B2 093F"), U("00B2 0951"), U("2074"), U("0915 2083 0947"),
        U("0915 093F 200D 094D 200D 0930"), U("0915 0947 200D 094D 200D 0930"), U("11B0A 093F"), U("1DFB"), U("20F0"),
        U("2015"), U("0915 2015"), U("2015 093F"), U("0915 2015 093F"), U("2022"), U("0915 2022"), U("2022 093F"), U("0915 2022 093F"), U("25FB"), U("0915 25FB"), U("25FB 093F"), U("0915 25FB 093F"),
    ]),
    ("NotoSansKannada-Regular.ttf", "Knda", [
        U("0CF1 0C95"), U("0CF1 0C95 0CBF"), U("0CF2 0C95 0CCD 0C95"), U("0CF1"), U("0CF1 25CC"), U("0C80"), U("0C80 0CBF"),
    ]),
    ("NotoSansBengali-Regular.ttf", "Beng", [U("0995 09FE 09BF"), U("0995 09BF 09FE"), U("09FE"), U("09FC"), U("09FC 09BF"),
                                            U("11DF1 09BF"), U("11DF0")]),
    ("NotoSansGurmukhi-Regular.ttf", "Guru", [U("0A15 0A51 0A3F"), U("0A15 0A51"), U("0A15 00B2 0A40")]),
    ("NotoSansGujarati-Regular.ttf", "Gujr", [U("0A95 0AFB 0ABF"), U("0AFB")]),
    ("NotoSansOriya-Regular.ttf", "Orya", [U("0B15 0B55 0B3F"), U("0B55"), U("0B15 0B55 0B4D 0B37")]),
    ("NotoSansMalayalam-Regular.ttf", "Mlym", [U("0D04"), U("0D04 0D3F")]),
]

BASES_PER_CASE = 8
MARKS_PER_CASE = 10


def add_kern_table(path):
    """Adds the legacy `kern` table to the font at the path."""
    subtable = KernTable_format_0()
    subtable.version = 0
    subtable.format = 0
    subtable.coverage = 1
    font = TTFont(path)
    names = font.getBestCmap()
    subtable.kernTable = {(names[0x54], names[0x6F]): -100, (names[0x41], names[0x56]): -50}
    table = newTable("kern")
    table.version = 0
    table.kernTables = [subtable]
    font["kern"] = table
    font.save(path)


def utf16_indexes(text):
    """Gives, for each code point of the text, the UTF-16 index of its first code unit."""
    indexes = [0]
    for c in text:
        indexes.append(indexes[-1] + (2 if ord(c) > 0xFFFF else 1))
    return indexes


def shape(font, text, script=None, language=None, direction=None, features=None, **_):
    """Gives the glyphs in visual order as [glyph ID, cluster, x advance, x offset, y offset], and the direction that
    HarfBuzz shaped with. A language is the BCP 47 tag that HarfBuzz takes and the OpenType tag of the language system
    that it maps to. A direction of None is the one that HarfBuzz guesses from the script, and from the text when there
    is no script."""
    buffer = hb.Buffer()
    buffer.add_str(text)
    if script is not None:
        buffer.script = script
    if direction is not None:
        buffer.direction = direction
    if language is not None:
        buffer.language = language[0]
    buffer.guess_segment_properties()
    hb.shape(font, buffer, features or {})
    indexes = utf16_indexes(text)
    glyphs = [[i.codepoint, indexes[i.cluster], p.x_advance, p.x_offset, p.y_offset]
              for i, p in zip(buffer.glyph_infos, buffer.glyph_positions)]
    return glyphs, buffer.direction


def row(name, font_name, hb_font, text, **options):
    """Gives the row of a case: the inputs that the case set, and the direction that HarfBuzz shaped with. A case with
    no direction (None) has `auto`, and the direction is the one that HarfBuzz guessed."""
    glyphs, direction = shape(hb_font, text, **options)
    result = {"name": name, "font": font_name, "text": text}
    if "script" in options:
        result["script"] = options["script"]
    if "language" in options:
        result["language"] = options["language"][1]
    result["direction"] = direction
    if options.get("direction", "") is None:
        result["auto"] = True
    if "features" in options:
        result["features"] = options["features"]
    if "variations" in options:
        result["variations"] = options["variations"]
    result["glyphs"] = glyphs
    return result


def block_chars(cmap, blocks, categories):
    """Gives the characters of the blocks that the face has and whose general category is in the categories."""
    return [chr(c) for lo, hi in blocks for c in range(lo, hi + 1)
            if c in cmap and unicodedata.category(chr(c)) in categories]


def spread(items, count):
    """Gives count items spread over the list, the first and the last of them included."""
    if len(items) <= count:
        return items
    return [items[round(i * (len(items) - 1) / (count - 1))] for i in range(count)]


def real_face_texts(path, letters, marks):
    cmap = TTFont(path).getBestCmap()
    bases = spread(block_chars(cmap, letters, {"Lu", "Ll", "Lo", "Lm"}), BASES_PER_CASE)
    marks = spread(block_chars(cmap, marks, {"Mn", "Mc", "Me"}), MARKS_PER_CASE)
    texts = []
    for i, mark in enumerate(marks):
        texts.append(bases[i % len(bases)] + mark)
    for i, mark in enumerate(marks):
        other = marks[(i + 3) % len(marks)]
        texts.append(bases[(i + 1) % len(bases)] + mark + other)
    for i in range(0, len(marks) - 2, 2):
        texts.append("".join(bases[(i + j) % len(bases)] + marks[i + j] for j in range(3)))
        texts.append("".join(bases[(i + j) % len(bases)] + marks[i + j] + marks[(i + j + 5) % len(marks)]
                             for j in range(3)))
    # A mark at the start of the text, between a base and a space, and after a space.
    texts.append(marks[0] + bases[0])
    texts.append(bases[0] + " " + marks[1] + bases[1])
    return list(dict.fromkeys(texts))


def hangul_texts(leading, vowels, trailing):
    """Gives syllables as jamo: a leading consonant and a vowel, with and without a trailing consonant, and words of
    them, so that the shaper composes some of them and leaves others."""
    texts = []
    for i, lead in enumerate(leading):
        vowel = vowels[i % len(vowels)]
        texts.append(chr(lead) + chr(vowel))
        texts.append(chr(lead) + chr(vowel) + chr(trailing[i % len(trailing)]))
        texts.append(chr(lead) + chr(vowels[(i + 2) % len(vowels)]) + chr(vowel))
        texts.append(chr(lead) + chr(trailing[i % len(trailing)]))
    texts.append("".join(chr(leading[i]) + chr(vowels[i]) for i in range(len(leading))))
    texts.append("".join(chr(leading[i]) + chr(vowels[i]) + chr(trailing[i % len(trailing)]) for i in range(len(leading))))
    return list(dict.fromkeys(texts))


def build_subset(source, path, characters):
    """Saves the subset of the font that has the glyphs of the characters, the glyphs that its layout features give them,
    and its names."""
    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    font = TTFont(source)
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=[ord(c) for c in characters])
    subsetter.subset(font)
    font.save(path)


def build_hangul_fonts():
    """Builds the fonts of empty glyphs for the Hangul shaper and gives their file names."""
    names = []
    path = ref.build_font("TextShaperHangul.ttf", HANGUL_SHAPER_CODE_POINTS + [0x0301, 0x302E, 0x302F],
                          HANGUL_SHAPER_FEATURES, advances={0x302F: 0})
    names.append(os.path.basename(path))

    path = ref.build_font("TextShaperHangulNotdef.ttf", HANGUL_SHAPER_CODE_POINTS)
    font = TTFont(path)
    font["hmtx"][".notdef"] = (0, 0)
    font.save(path)
    names.append(os.path.basename(path))

    path = ref.build_font("TextShaperHangulColr.ttf", HANGUL_SHAPER_CODE_POINTS + [0x302E], extra_glyphs=["layer"])
    font = TTFont(path)
    # The font keeps no glyph names, so the extra glyph is the last one.
    layer = font.getGlyphOrder()[-1]
    font["hmtx"][layer] = (0, 0)
    font["COLR"] = buildCOLR({font.getBestCmap()[0x302E]: [(layer, 0)]}, version=0)
    font["CPAL"] = buildCPAL([[(1.0, 0.0, 0.0, 1.0)]])
    font.save(path)
    names.append(os.path.basename(path))

    path = ref.build_font("TextShaperHangulUvs.ttf", [c for c in HANGUL_SHAPER_CODE_POINTS if c != 0xAC00] + [0x302E],
                          extra_glyphs=["uAC00.vs"])
    font = TTFont(path)
    uvs = CmapSubtable.newSubtable(14)
    uvs.platformID, uvs.platEncID, uvs.language = 0, 5, 0xFF
    uvs.cmap = {}
    uvs.uvsDict = {0xFE00: [(0xAC00, font.getGlyphOrder()[-1])]}
    font["cmap"].tables.append(uvs)
    font.save(path)
    names.append(os.path.basename(path))
    return names


def main():
    rows = []

    path = ref.build_font(FONT, CODE_POINTS, FEATURES, EXTRA_GLYPHS)
    add_kern_table(path)
    hb_font = ref.load_font(path)
    for name, text, options in SYNTHETIC_CASES:
        rows.append(row(name, FONT, hb_font, text, **options))

    for font_name, script, direction, letters, marks in REAL_FACES:
        path = os.path.join(ref.FONTS, font_name)
        hb_font = ref.load_font(path)
        for text in real_face_texts(path, letters, marks) + WORDS.get((font_name, script), []):
            rows.append(row(script, font_name, hb_font, text, script=script, direction=direction))

    for font_name, script, texts in CLUSTER_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in texts:
            rows.append(row("Clusters", font_name, hb_font, text, script=script, direction="ltr"))

    for font_name, weights, texts in VARIABLE_FACES:
        for weight in weights:
            hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
            hb_font.set_variations({"wght": weight})
            for text in texts:
                rows.append(row("Variable", font_name, hb_font, text, direction="ltr", variations={"wght": weight}))

    for font_name, texts in EMOJI_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in texts:
            rows.append(row("Emoji", font_name, hb_font, text, direction="ltr"))

    path = ref.build_font(LARGE_FONT, LARGE_CODE_POINTS, LARGE_FEATURES, units_per_em=16384, advances=LARGE_ADVANCES)
    hb_font = ref.load_font(path)
    for text in LARGE_TEXTS:
        rows.append(row("LargeUnitsPerEm", LARGE_FONT, hb_font, text, direction="ltr"))

    hb_font = ref.load_font(ref.build_font(ARABIC_FONT, ARABIC_CODE_POINTS, ARABIC_FEATURES, ARABIC_EXTRA_GLYPHS))
    for language in ARABIC_LANGUAGES:
        options = {} if language is None else {"language": language}
        for text in ARABIC_TEXTS:
            rows.append(row("ArabicLanguage", ARABIC_FONT, hb_font, text, script="Arab", direction="rtl", **options))
            for feature in JOINING_FEATURES:
                rows.append(row("ArabicLanguageOff", ARABIC_FONT, hb_font, text, script="Arab", direction="rtl", features={feature: False}, **options))
            rows.append(row("ArabicLanguageLeftToRight", ARABIC_FONT, hb_font, text, script="Arab", direction="ltr", **options))

    hb_font = ref.load_font(os.path.join(ref.FONTS, "DejaVuSans.ttf"))
    for name, text, options in AUTO_DIRECTION_CASES:
        rows.append(row(name, "DejaVuSans.ttf", hb_font, text, direction=None, **options))

    for text in HEBREW_POINTS:
        hb_font = ref.load_font(os.path.join(ref.FONTS, "DejaVuSans.ttf"))
        rows.append(row("HebrewPoints", "DejaVuSans.ttf", hb_font, text, script="Hebr", direction="rtl"))
        rows.append(row("HebrewPointsWithoutMark", "DejaVuSans.ttf", hb_font, text, script="Hebr", direction="rtl", features={"mark": False}))
        rows.append(row("HebrewPointsLeftToRight", "DejaVuSans.ttf", hb_font, text, script="Hebr", direction="ltr"))

    hb_font = ref.load_font(os.path.join(ref.FONTS, "DejaVuSans.ttf"))
    for text in LEFT_TO_RIGHT_HEBREW:
        rows.append(row("HebrewLeftToRight", "DejaVuSans.ttf", hb_font, text, script="Hebr", direction="ltr"))
    for text in LEFT_TO_RIGHT_ARABIC_DIGITS:
        rows.append(row("ArabicDigitsLeftToRight", "DejaVuSans.ttf", hb_font, text, script="Arab", direction="ltr"))

    for font_name, script, direction, texts in AGAINST_SCRIPT_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in texts:
            rows.append(row("AgainstScriptDirection", font_name, hb_font, text, script=script, direction=direction))

    hb_font = ref.load_font(os.path.join(ref.FONTS, "Segoeui.ttf"))
    for text in KERN_WORDS:
        rows.append(row("KernTable", "Segoeui.ttf", hb_font, text, script="Latn", direction="ltr"))
        rows.append(row("KernTableLanguageWithoutKern", "Segoeui.ttf", hb_font, text, script="Latn", direction="ltr", language=("tr", "TRK ")))

    for font_name in REPH_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in REPH_WORDS:
            rows.append(row("Reph", font_name, hb_font, text, script="Deva", direction="ltr"))
            rows.append(row("RephOff", font_name, hb_font, text, script="Deva", direction="ltr", features={"rphf": False}))

    hb_font = ref.load_font(os.path.join(ref.FONTS, LONG_SYLLABLE_FACE))
    for text in LONG_SYLLABLES:
        rows.append(row("LongSyllable", LONG_SYLLABLE_FACE, hb_font, text, script="Deva", direction="ltr"))

    for font_name, script, texts in INDIC_GRAMMAR_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in texts:
            rows.append(row("IndicGrammar", font_name, hb_font, text, script=script, direction="ltr"))

    for font_name, script, languages, texts in LANGUAGE_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for language in languages:
            for text in texts:
                rows.append(row("IndicLanguage", font_name, hb_font, text, script=script, direction="ltr", language=language))

    for font_name in ARABIC_FALLBACK_FONTS:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in ARABIC_FALLBACK_WORDS:
            rows.append(row("ArabicFallback", font_name, hb_font, text, script="Arab", direction="rtl"))
            for feature in JOINING_FEATURES:
                rows.append(row("ArabicFallbackOff", font_name, hb_font, text, script="Arab", direction="rtl", features={feature: False}))

    for font_name, leading, vowels, trailing in HANGUL_FACES:
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in hangul_texts(leading, vowels, trailing) + ["한국어 조선글", "각 힣"] + HANGUL_CLUSTER_TEXTS:
            rows.append(row("Hang", font_name, hb_font, text, script="Hang", direction="ltr"))

    for file_name, characters in HANGUL_SUBSETS:
        font_name = HANGUL_SUBSET_FOLDER + "/" + file_name
        path = os.path.join(ref.FONTS, HANGUL_SUBSET_FOLDER, file_name)
        build_subset(os.path.join(ref.FONTS, "NotoSansKR-Regular.otf"), path, characters)
        hb_font = ref.load_font(path)
        for text in HANGUL_SUBSET_TEXTS:
            rows.append(row("HangSubset", font_name, hb_font, text, script="Hang", direction="ltr"))

    for font_name in build_hangul_fonts():
        hb_font = ref.load_font(os.path.join(ref.FONTS, font_name))
        for text in HANGUL_SHAPER_TEXTS:
            rows.append(row("HangShaper", font_name, hb_font, text, script="Hang", direction="ltr"))

    ref.write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
