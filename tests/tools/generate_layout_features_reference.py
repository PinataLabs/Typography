#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes LayoutFeatures.harfbuzz.json, the glyphs that HarfBuzz gives for a line whose text runs turn features on or
off or set the language system, as a caller of HarfBuzz shapes it.

Usage (from the repository root, uharfbuzz):

    python tests/tools/generate_layout_features_reference.py

The font is TextShaper.ttf, which generate_text_shaper_reference.py builds: `liga` makes a ligature of f i, and `locl`
in the language system `TRK ` gives i a glyph of its own.

A caller of HarfBuzz shapes a buffer for each piece of text whose features or language differ, and gives the buffer the
text around it as context. Each case lists the features and the language of the options, and text runs that each set
features or a language for a range of graphemes. The features of a grapheme are those of the options, then those of its
run; the last entry for a tag counts. The language of a grapheme is that of its run, else that of the options. The
script cuts the text where the features or the language change, shapes each piece, and writes the glyph IDs left to
right. Every case that sets features or a language has a control case without them, so a test sees that the setting
changes the glyphs.

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import os

import uharfbuzz as hb

import harfbuzz_reference as ref

FONT = "TextShaper.ttf"
REFERENCE = os.path.join(ref.FONTS, "LayoutFeatures.harfbuzz.json")

# The BCP 47 tag that HarfBuzz takes for each OpenType language system tag of the cases.
LANGUAGES = {"TRK ": "tr"}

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
]


def settings(options, run):
    """Gives the features of a grapheme as HarfBuzz takes them, and its language system tag."""
    merged = {}
    for entry in options.get("features", []) + (run or {}).get("features", []):
        merged[entry[1:]] = entry[0] == "+"
    language = (run or {}).get("language") or options.get("language")
    return merged, language


def shape_piece(font, text, start, end, features, language):
    """Shapes text[start:end] with the rest of the text as its context, and gives the glyph IDs left to right."""
    buffer = hb.Buffer()
    buffer.add_codepoints([ord(c) for c in text], start, end - start)
    if language is not None:
        buffer.language = LANGUAGES[language]
    buffer.guess_segment_properties()
    hb.shape(font, buffer, features)
    return [info.codepoint for info in buffer.glyph_infos]


def shape_case(font, text, options, runs):
    """Cuts the text where the settings change and shapes each piece. The texts are one character per grapheme."""
    owners = [None] * len(text)
    for run in runs:
        for i in range(run["start"], run["end"]):
            owners[i] = run
    glyphs = []
    start = 0
    while start < len(text):
        current = settings(options, owners[start])
        end = start + 1
        while end < len(text) and settings(options, owners[end]) == current:
            end += 1
        glyphs += shape_piece(font, text, start, end, *current)
        start = end
    return glyphs


def main():
    with open(os.path.join(ref.FONTS, FONT), "rb") as file:
        font = hb.Font(hb.Face(file.read()))
    rows = []
    for name, text, options, runs in CASES:
        row = {"name": name, "font": FONT, "text": text}
        if options:
            row["options"] = options
        if runs:
            row["runs"] = runs
        row["glyphs"] = shape_case(font, text, options, runs)
        rows.append(row)
    ref.write_reference(REFERENCE, rows)


if __name__ == "__main__":
    main()
