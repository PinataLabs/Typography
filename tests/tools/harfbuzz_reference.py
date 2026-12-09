# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Helpers that the HarfBuzz reference generators of this folder share: build a font of empty glyphs, split text into
script runs as the library does, shape a line with HarfBuzz, and write a reference file.

A generator imports it with `import harfbuzz_reference`. Python finds it because it is in the folder of the script.
"""

import bisect
import json
import os
import re
import unicodedata

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.ttLib.tables._g_l_y_f import Glyph

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
FONTS = os.path.join(ROOT, "tests", "PinataLabs.Typography.Tests", "Fonts")
SCRIPTS = os.path.join(ROOT, "src", "PinataLabs.Typography.UnicodeTrieGenerator", "Rules", "Scripts.txt")

# The scripts that do not start a script run. Scripts.txt has no range for Unknown.
SCRIPTS_OF_NO_RUN = ("Common", "Inherited", "Unknown")

# The scripts that are one run in Japanese text, and those of them that make a paragraph Japanese.
JAPANESE_SCRIPTS = {"Han", "Hiragana", "Katakana"}
KANA_SCRIPTS = {"Hiragana", "Katakana"}

_script_ranges = None


def build_font(file_name, code_points, features=None, extra_glyphs=(), units_per_em=1000, advances=None):
    """Saves a TrueType font of empty glyphs, 600 units wide, one for each code point, and gives its path.

    `features` is feature code for the GSUB table, and `extra_glyphs` are glyph names that no code point maps to.
    `units_per_em` is the size of the em, and `advances` maps a code point to a width other than 600."""
    names = [".notdef"] + ["u%04X" % c for c in code_points] + list(extra_glyphs)
    widths = {"u%04X" % c: w for c, w in (advances or {}).items()}
    builder = FontBuilder(units_per_em, isTTF=True)
    builder.setupGlyphOrder(names)
    builder.setupCharacterMap({c: "u%04X" % c for c in code_points})
    builder.setupGlyf({name: Glyph() for name in names})
    builder.setupHorizontalMetrics({name: (widths.get(name, 600), 0) for name in names})
    builder.setupHorizontalHeader(ascent=units_per_em * 4 // 5, descent=-(units_per_em // 5))
    builder.setupNameTable({"familyName": os.path.splitext(file_name)[0], "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=units_per_em * 4 // 5, sTypoDescender=-(units_per_em // 5),
                     usWinAscent=units_per_em * 4 // 5, usWinDescent=units_per_em // 5)
    builder.setupPost(keepGlyphNames=False)
    if features:
        addOpenTypeFeaturesFromString(builder.font, features)
    path = os.path.join(FONTS, file_name)
    builder.font.save(path)
    return path


def script_of(code_point):
    """Gives the Script property of the code point, from the Scripts.txt that the library is built from."""
    global _script_ranges
    if _script_ranges is None:
        ranges = []
        with open(SCRIPTS, encoding="utf-8") as file:
            for line in file:
                match = re.match(r"([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(\w+)", line)
                if match:
                    ranges.append((int(match.group(1), 16), int(match.group(2) or match.group(1), 16), match.group(3)))
        ranges.sort()
        _script_ranges = ([r[0] for r in ranges], ranges)
    starts, ranges = _script_ranges
    i = bisect.bisect_right(starts, code_point) - 1
    return ranges[i][2] if i >= 0 and code_point <= ranges[i][1] else "Unknown"


def script_runs(text, language=None):
    """Splits the text into the script runs that the library shapes, as (start, end, script) triples in logical order.

    This mirrors `ShapingRunEnumerator.GetScriptRunEnd`, which `GlyphNormalizer` uses too. A character of the scripts
    Common, Inherited or Unknown joins the run before it, or the first run at the start of the text. Any other
    character of another script than its run starts a run, also a combining mark.

    Japanese text is the exception (issue #204). Han, Hiragana and Katakana are one run in Japanese text: when
    `language`, an OpenType language tag such as "JAN", is Japanese, or when there is no language and the paragraph of
    the character has Hiragana or Katakana. A paragraph ends after each character of bidi class B. A run of Han and
    kana has the script "Hani", which is given; any other run has None, for HarfBuzz to guess its script."""
    paragraphs = []
    paragraph = 0
    for character in text:
        paragraphs.append(paragraph)
        if unicodedata.bidirectional(character) == "B":
            paragraph += 1
    kana_paragraphs = {paragraphs[i] for i, c in enumerate(text) if script_of(ord(c)) in KANA_SCRIPTS}

    def key(i, script):
        japanese = language == "JAN" or (language is None and paragraphs[i] in kana_paragraphs)
        return "Japanese" if japanese and script in JAPANESE_SCRIPTS else script

    runs = []
    start = 0
    run_key = None
    scripts = set()
    for i, character in enumerate(text):
        current = script_of(ord(character))
        if current in SCRIPTS_OF_NO_RUN:
            continue
        current_key = key(i, current)
        if run_key is not None and current_key != run_key:
            runs.append((start, i, _run_script(scripts)))
            start = i
            scripts = set()
        run_key = current_key
        scripts.add(current)
    runs.append((start, len(text), _run_script(scripts)))
    return runs


def _run_script(scripts):
    return "Hani" if "Han" in scripts and scripts & KANA_SCRIPTS else None


def load_font(path):
    with open(path, "rb") as file:
        return hb.Font(hb.Face(file.read()))


def shape_line(font, text):
    """Gives the glyph ID and place of each glyph, in font units from the start of the line, and the advance."""
    buffer = hb.Buffer()
    buffer.add_str(text)
    buffer.guess_segment_properties()
    hb.shape(font, buffer)
    glyphs = []
    x = 0
    for info, position in zip(buffer.glyph_infos, buffer.glyph_positions):
        glyphs.append([info.codepoint, x + position.x_offset, position.y_offset])
        x += position.x_advance
    return glyphs, x


def write_reference(path, rows, **header):
    """Writes the HarfBuzz version, the `header` entries and one JSON row for each line of `rows`."""
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write("{\n")
        file.write('  "harfbuzz": %s,\n' % json.dumps(hb.version_string()))
        for key, value in header.items():
            file.write('  "%s": %s,\n' % (key, json.dumps(value)))
        file.write('  "rows": [\n')
        file.write(",\n".join("    " + json.dumps(row, separators=(",", ":")) for row in rows))
        file.write("\n  ]\n}\n")
    print(os.path.relpath(path, ROOT), len(rows), "rows")


def write_unique_rows(path, texts, hb_font, **header):
    """Shapes each distinct text of `texts`, which are lists of code points, and writes the reference."""
    rows = [[text, shape_line(hb_font, text)[0]] for text in dict.fromkeys("".join(map(chr, text)) for text in texts)]
    write_reference(path, rows, **header)
