#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes LayoutFeatures.harfbuzz.json, the glyphs that HarfBuzz gives for a line whose text runs turn features on or
off or set the language system, as a caller of HarfBuzz shapes it.

Usage (from the repository root, uharfbuzz):

    python tests/tools/generate_layout_features_reference.py

The fonts:

* TextShaper.ttf, which generate_text_shaper_reference.py builds: `liga` makes a ligature of f i, and `locl` in the
  language system `TRK ` gives i a glyph of its own.
* LayoutFeaturesHanKana.ttf, which this script builds: `locl` of `hani` in the language system `ZHS ` gives Han U+6F22
  a glyph of its own, and `ccmp` of `kana` gives Hiragana U+304B one, which `kern` of `kana` widens by 100 units. Han and kana are one script run in Japanese text,
  with the script `hani` (issue #204), so U+304B keeps its glyph there. A run whose language differs from the text
  next to it is a script run of its own, whatever that language is.
* NormalizationHebrewMark.ttf, which generate_normalization_reference.py builds: its `mark` feature for `hebr` places
  dagesh on bet. HarfBuzz composes bet and dagesh to U+FB31 only in a buffer that has no `mark` feature, so `-mark`
  decides it for each piece of the text.

A caller of HarfBuzz shapes a buffer for each piece of text whose features or language differ, and gives the buffer the
text around it as context. Each case lists the features and the language of the options, and text runs that each set
features or a language for a range of graphemes. The features of a grapheme are those of the options, then those of its
run; the last entry for a tag counts. The language of a grapheme is that of its run, else that of the options. The
script cuts the text where the features or the language change, cuts each piece into script runs as the library does
(`script_runs` of harfbuzz_reference.py, with the language of the piece), shapes each, and writes the glyph IDs left to
right, with their advances in font units. Every case that sets features or a language has a control case without them,
so a test sees that the setting changes the glyphs.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os
import unicodedata

import uharfbuzz as hb

import harfbuzz_reference as ref

FONT = "TextShaper.ttf"
REFERENCE = os.path.join(ref.FONTS, "LayoutFeatures.harfbuzz.json")

# The BCP 47 tag that HarfBuzz takes for each OpenType language system tag of the cases.
LANGUAGES = {"TRK ": "tr", "ZHS ": "zh-Hans", "JAN ": "ja"}

HAN_KANA_FONT = "LayoutFeaturesHanKana.ttf"
HAN_KANA_FEATURES = """
languagesystem DFLT dflt;
languagesystem hani dflt;
languagesystem hani ZHS;
languagesystem kana dflt;
languagesystem kana JAN;
feature locl { script hani; language ZHS exclude_dflt; sub u6F22 by u6F22.zhs; } locl;
feature ccmp { script kana; sub u304B by u304B.kana; } ccmp;
feature kern { script kana; pos u304B.kana 100; } kern;
"""

HEBREW_MARK_FONT = "NormalizationHebrewMark.ttf"

# (name, text, options, runs). Options and each run may have "features", a list of "+tag" or "-tag", and "language",
# an OpenType language system tag. A run has "start" and "end" in graphemes, as TextRun counts them.
CASES = [
    ("LigaturesControl", "fi fi fi", {}, []),
    ("LigatureOffInSpan", "fi fi fi", {}, [{"start": 3, "end": 5, "features": ["-liga"]}]),
    ("LigatureOffInPartOfLigature", "fi fi fi", {}, [{"start": 1, "end": 2, "features": ["-liga"]}]),
    ("LigatureOffOnOptions", "fi fi fi", {"features": ["-liga"]}, []),
    ("LigatureOnInSpanOverOptions", "fi fi fi", {"features": ["-liga"]}, [{"start": 3, "end": 5, "features": ["+liga"]}]),
    ("LanguageControl", "ii fi", {}, []),
    ("LanguageTurkish", "ii fi", {"language": "TRK "}, []),
    ("LanguageTurkishInSpan", "ii fi ii", {}, [{"start": 6, "end": 8, "language": "TRK "}]),
    ("HanKanaControl", "漢かな", {}, [], HAN_KANA_FONT),
    ("HanChineseBeforeKanaJapanese", "漢かな", {},
     [{"start": 0, "end": 1, "language": "ZHS "}, {"start": 1, "end": 3, "language": "JAN "}], HAN_KANA_FONT),
    ("KanaChineseBeforeHanJapanese", "かな漢", {},
     [{"start": 0, "end": 2, "language": "ZHS "}, {"start": 2, "end": 3, "language": "JAN "}], HAN_KANA_FONT),
    ("HebrewMarksControl", "\u05D1\u05BC\u05D1\u05BC", {}, [], HEBREW_MARK_FONT),
    ("HebrewMarkOffOnOptions", "\u05D1\u05BC\u05D1\u05BC", {"features": ["-mark"]}, [], HEBREW_MARK_FONT),
    ("HebrewMarkOffInFirstSpan", "\u05D1\u05BC\u05D1\u05BC", {},
     [{"start": 0, "end": 1, "features": ["-mark"]}], HEBREW_MARK_FONT),
    ("HebrewMarkOffInSecondSpan", "\u05D1\u05BC\u05D1\u05BC", {},
     [{"start": 1, "end": 2, "features": ["-mark"]}], HEBREW_MARK_FONT),
]


def settings(options, run):
    """Gives the features of a grapheme as HarfBuzz takes them, and its language system tag."""
    merged = {}
    for entry in options.get("features", []) + (run or {}).get("features", []):
        merged[entry[1:]] = entry[0] == "+"
    language = (run or {}).get("language") or options.get("language")
    return merged, language


def shape_piece(font, text, start, end, features, language):
    """Shapes text[start:end] in a buffer for each of its script runs, with the rest of the text as its context, and
    gives the glyph ID and advance of each glyph of each run left to right, with the direction of the run."""
    pieces = []
    for run_start, run_end, script in ref.script_runs(text[start:end], language.strip() if language else None):
        buffer = hb.Buffer()
        buffer.add_codepoints([ord(c) for c in text], start + run_start, run_end - run_start)
        if language is not None:
            buffer.language = LANGUAGES[language]
        if script is not None:
            buffer.script = script
        buffer.guess_segment_properties()
        hb.shape(font, buffer, features)
        glyphs = [[info.codepoint, position.x_advance] for info, position in zip(buffer.glyph_infos, buffer.glyph_positions)]
        pieces.append((glyphs, buffer.direction))
    return pieces


def graphemes(text):
    """Gives the index of the grapheme of each character, as TextRun counts them. The texts have no grapheme of more
    than one character but a base and its marks."""
    owners = []
    grapheme = -1
    for character in text:
        if not unicodedata.category(character).startswith("M"):
            grapheme += 1
        owners.append(grapheme)
    return owners


def shape_case(font, text, options, runs):
    """Cuts the text where the settings change and shapes each piece. The text runs in one direction."""
    owner_of_grapheme = {}
    for run in runs:
        for g in range(run["start"], run["end"]):
            owner_of_grapheme[g] = run
    owners = [owner_of_grapheme.get(g) for g in graphemes(text)]
    pieces = []
    start = 0
    while start < len(text):
        current = settings(options, owners[start])
        end = start + 1
        while end < len(text) and settings(options, owners[end]) == current:
            end += 1
        pieces += shape_piece(font, text, start, end, *current)
        start = end
    directions = {direction for _, direction in pieces}
    assert len(directions) == 1, "a case runs in one direction"
    if directions == {"rtl"}:
        pieces.reverse()
    return [glyph for glyphs, _ in pieces for glyph in glyphs]


def main():
    ref.build_font(HAN_KANA_FONT, [0x304B, 0x306A, 0x6F22], HAN_KANA_FEATURES, extra_glyphs=["u304B.kana", "u6F22.zhs"])
    fonts = {}
    rows = []
    for name, text, options, runs, *font_name in CASES:
        font_name = font_name[0] if font_name else FONT
        if font_name not in fonts:
            fonts[font_name] = ref.load_font(os.path.join(ref.FONTS, font_name))
        font = fonts[font_name]
        row = {"name": name, "font": font_name, "text": text}
        if options:
            row["options"] = options
        if runs:
            row["runs"] = runs
        glyphs = shape_case(font, text, options, runs)
        row["glyphs"] = [glyph for glyph, _ in glyphs]
        row["advances"] = [advance for _, advance in glyphs]
        rows.append(row)
    ref.write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
