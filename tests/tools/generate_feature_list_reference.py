#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Writes FeatureList.harfbuzz.json, the reference for `FontMetrics.GetFeatures` (issue #256).

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz):

    python tests/tools/generate_feature_list_reference.py

The script builds two fonts in tests/PinataLabs.Typography.Tests/Fonts:

* FeatureList.ttf has `ss01` and `cv01` with FeatureParams in two languages (US English and French), a `ss02` and
  a `ss03` without names, and language systems in `latn` and `cyrl`. It has `ss01` in GSUB and GPOS, and a GPOS-only
  `kern`, and a required feature in the `cyrl` language system `SRB `.
* FeatureListHostile.ttf is the same font with FeatureParams offsets that a hostile font could have. It patches
  the bytes of the GSUB and GPOS tables, because fontTools writes only valid offsets: `ss01` points past the end of
  the table, `cv01` points at a table that is cut off by the end, and `ss02` has version 1. HarfBuzz sanitizes the
  tables and drops them, so the HarfBuzz cases of this font are those of FeatureList.ttf.

* FeatureListEdges.ttf is a font whose FeatureParams a hostile or sloppy font could have, patched in the bytes. `cv01`
  has 65535 parameter labels, most of them beyond the name table; `cv02` has labels from name ID 0; `cv03` and `ss04` have
  name IDs below 256, which are not feature names; and `ss01` is listed twice, with a different name in the record of
  the `latn` script and the record of the `cyrl` script. Its expectations are in FontMetricsFeatureTests, not in the
  reference.

The reference holds, for these fonts and the two fonts of the tests that have FeatureParams (SourceSansPro-Regular.otf
has `ss01` to `ss07`, and SourceSans3VF-Upright.otf has `cv01` to `cv11`):

* The features of the font that fontTools reads, with the names of their FeatureParams in each language that the
  font has names in.
* For each script, language and table, the feature tags that HarfBuzz gives with
  `hb_ot_layout_language_get_feature_tags`. uharfbuzz has no `hb_ot_layout_table_select_script` and no
  `hb_ot_layout_script_select_language`, so the script and the language index are chosen here as those functions
  do: the first script tag that the table has, else `DFLT`, `dflt` and `latn`; and the language with the tag, else
  the `dflt` language, else the default language system (index 0xFFFF).

The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import json
import os
import struct

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.ttLib import TTFont

import harfbuzz_reference as common

FONTS = common.FONTS
REFERENCE = os.path.join(FONTS, "FeatureList.harfbuzz.json")
FONT = "FeatureList.ttf"
HOSTILE_FONT = "FeatureListHostile.ttf"
EDGE_FONT = "FeatureListEdges.ttf"

FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem latn TRK;
languagesystem cyrl dflt;
languagesystem cyrl SRB;

feature ss01 {
    featureNames {
        name "Alternate a";
        name 3 1 0x40C "a alternatif";
    };
    sub a by a.alt;
} ss01;

feature cv01 {
    cvParameters {
        FeatUILabelNameID {
            name "Round a";
            name 3 1 0x40C "a rond";
        };
        FeatUITooltipTextNameID {
            name "A round form of a";
            name 3 1 0x40C "Une forme ronde de a";
        };
        SampleTextNameID {
            name "aaa";
        };
        ParamUILabelNameID {
            name "Fill";
            name 3 1 0x40C "Remplissage";
        };
        ParamUILabelNameID {
            name "Stroke";
        };
        Character 0x61;
        Character 0x1F600;
    };
    sub a by a.cv;
} cv01;

feature ss02 {
    featureNames {
        name "Second set";
    };
    script cyrl;
    sub a by a.alt;
} ss02;

feature ss03 {
    script cyrl;
    sub a by a.cv;
} ss03;

feature liga {
    script latn;
    sub a a by a.alt;
    language TRK;
    sub a a by a.cv;
    script cyrl;
    language SRB exclude_dflt;
    sub a a by a.alt;
} liga;

feature locl {
    script latn;
    language TRK exclude_dflt;
    sub a by a.cv;
} locl;

feature ss01 {
    pos a 10;
} ss01;

feature kern {
    script latn;
    pos a a -20;
} kern;
"""

LANGUAGES = ["TRK ", "SRB ", "ZZZ "]
SCRIPTS = [("Latin", ["latn"]), ("Cyrillic", ["cyrl"]), ("Greek", ["grek"]), ("Arabic", ["arab"])]
FALLBACK = ["DFLT", "dflt", "latn"]
NO_LANGUAGE_INDEX = 0xFFFF

# The fonts of the tests that the reference covers: the generated ones, then fonts with FeatureParams of other kinds.
REFERENCE_FONTS = [
    FONT,
    HOSTILE_FONT,
    "SourceSansPro-Regular.otf",
    os.path.join("SourceSans3", "SourceSans3VF-Upright.otf"),
    "DfltLangSysRecord.ttf",
    "RequiredFeature.ttf",
]

# The languages of the names in the reference: French, and German which no font has, to show the fallback.
NAME_LANGUAGES = {"en-US": 0x409, "fr-FR": 0x40C, "de-DE": 0x407}


def build():
    common.build_font(FONT, [], FEATURES, extra_glyphs=["a", "a.alt", "a.cv"])
    path = os.path.join(FONTS, FONT)
    with open(path, "rb") as file:
        data = bytearray(file.read())

    for table in (b"GSUB", b"GPOS"):
        table_offset, table_length = table_range(data, table)
        feature_list = table_offset + struct.unpack_from(">H", data, table_offset + 6)[0]
        count = struct.unpack_from(">H", data, feature_list)[0]
        for i in range(count):
            tag, offset = struct.unpack_from(">4sH", data, feature_list + 2 + 6 * i)
            feature = feature_list + offset
            params = struct.unpack_from(">H", data, feature)[0]
            if tag == b"ss01":
                # Past the end of the table. feaLib gives the GPOS ss01 the same names as the GSUB one.
                struct.pack_into(">H", data, feature, 0xFFF0)
            elif tag == b"cv01":
                # The table starts 6 bytes before the end of the GSUB table, and needs 14.
                struct.pack_into(">H", data, feature, table_offset + table_length - 6 - feature)
            elif tag == b"ss02":
                # An unknown version.
                struct.pack_into(">H", data, feature + params, 1)

    with open(os.path.join(FONTS, HOSTILE_FONT), "wb") as file:
        file.write(data)


EDGE_FEATURES = """
languagesystem DFLT dflt;
languagesystem latn dflt;
languagesystem cyrl dflt;

feature ss01 {
    featureNames {
        name "Latin set";
    };
    script latn;
    sub a by a.alt;
} ss01;

feature ss01 {
    featureNames {
        name "Cyrillic set";
    };
    script cyrl;
    sub a by a.cv;
} ss01;

feature ss04 {
    featureNames {
        name "Fourth set";
    };
    sub a by a.alt;
} ss04;

feature cv01 {
    cvParameters {
        FeatUILabelNameID {
            name "Round a";
        };
        ParamUILabelNameID {
            name "Fill";
        };
        ParamUILabelNameID {
            name "Stroke";
        };
        Character 0x61;
    };
    sub a by a.cv;
} cv01;

feature cv02 {
    cvParameters {
        FeatUILabelNameID {
            name "Second variant";
        };
        ParamUILabelNameID {
            name "Unused";
        };
        Character 0x61;
    };
    sub a by a.alt;
} cv02;

feature cv03 {
    cvParameters {
        FeatUILabelNameID {
            name "Third variant";
        };
        Character 0x61;
    };
    sub a by a.cv;
} cv03;
"""


def build_edges():
    path = common.build_font(EDGE_FONT, [], EDGE_FEATURES, extra_glyphs=["a", "a.alt", "a.cv"])
    font = TTFont(path)
    # feaLib gives the two ss01 records the same names. The records are in the order of their lookups.
    records = [r for r in font["GSUB"].table.FeatureList.FeatureRecord if r.FeatureTag == "ss01"]
    assert len(records) == 2
    font["name"].setName("First record", 300, 3, 1, 0x409)
    font["name"].setName("Second record", 301, 3, 1, 0x409)
    for record, name_id in zip(records, (300, 301)):
        record.Feature.FeatureParams.UINameID = name_id
    font.save(path)

    with open(path, "rb") as file:
        data = bytearray(file.read())
    table_offset, _ = table_range(data, b"GSUB")
    feature_list = table_offset + struct.unpack_from(">H", data, table_offset + 6)[0]
    for i in range(struct.unpack_from(">H", data, feature_list)[0]):
        tag, offset = struct.unpack_from(">4sH", data, feature_list + 2 + 6 * i)
        feature = feature_list + offset
        params = feature + struct.unpack_from(">H", data, feature)[0]
        if tag == b"ss04":
            struct.pack_into(">H", data, params + 2, 1)  # The family name.
        elif tag == b"cv01":
            struct.pack_into(">H", data, params + 8, 0xFFFF)  # labelCount, with most of the labels beyond the names.
        elif tag == b"cv02":
            struct.pack_into(">HH", data, params + 8, 3, 0)  # Three labels from name ID 0.
        elif tag == b"cv03":
            struct.pack_into(">HH", data, params + 4, 2, 3)  # A tooltip and a sample text that are not names.
            struct.pack_into(">HH", data, params + 8, 1, 5)  # One label, with the name ID 5.
    with open(path, "wb") as file:
        file.write(data)


def table_range(data, tag):
    tables = struct.unpack_from(">H", data, 4)[0]
    for i in range(tables):
        name, _, offset, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        if name == tag:
            return offset, length
    raise KeyError(tag)


def name_of(font, name_id, lcid):
    """Gives the name in the language, else US English, else the first record, else None. 0 is no name."""
    if not name_id:
        return None
    records = [r for r in font["name"].names if r.nameID == name_id]
    for wanted in (lcid, 0x409):
        for record in records:
            if record.platformID == 3 and record.langID == wanted:
                return record.toUnicode()
    return records[0].toUnicode() if records else None


def names(font, name_id):
    return {culture: name_of(font, name_id, lcid) for culture, lcid in NAME_LANGUAGES.items()}


def read_features(path):
    """Gives the features of the font from fontTools, one for each tag, sorted by tag."""
    font = TTFont(path, lazy=True)
    found = {}
    for table in ("GSUB", "GPOS"):
        if table not in font:
            continue
        for record in font[table].table.FeatureList.FeatureRecord:
            tag = record.FeatureTag
            entry = found.setdefault(tag, {"tag": tag, "inGsub": False, "inGpos": False, "params": None})
            entry["inGsub" if table == "GSUB" else "inGpos"] = True
            params = record.Feature.FeatureParams
            if entry["params"] is None and params is not None:
                entry["params"] = params
    rows = []
    for tag in sorted(found):
        entry = found[tag]
        params = entry["params"]
        row = {"tag": tag, "inGsub": entry["inGsub"], "inGpos": entry["inGpos"]}
        if params is not None and hasattr(params, "FeatUILabelNameID"):
            row["uiName"] = names(font, params.FeatUILabelNameID)
            row["tooltip"] = names(font, params.FeatUITooltipTextNameID)
            row["sampleText"] = names(font, params.SampleTextNameID)
            row["labels"] = [names(font, params.FirstParamUILabelNameID + i) for i in range(params.NumNamedParameters)]
        elif params is not None and hasattr(params, "UINameID"):
            row["uiName"] = names(font, params.UINameID)
        rows.append(row)
    return rows


def select_script(script_tags, tags):
    for tag in script_tags + FALLBACK:
        if tag in tags:
            return tags.index(tag)
    return None


def harfbuzz_features(face, table, script_tags, language):
    """The tags that HarfBuzz lists for the language system that the shapers choose, or None without a script."""
    tags = face.get_table_script_tags(table)
    script = select_script(script_tags, tags)
    if script is None:
        return None
    languages = face.get_script_language_tags(table, script)
    if language in languages:
        index = languages.index(language)
    elif "dflt" in languages:
        index = languages.index("dflt")
    else:
        index = NO_LANGUAGE_INDEX
    return face.get_language_feature_tags(table, script, index)


def cases(path):
    with open(path, "rb") as file:
        face = hb.Face(file.read())
    languages = {None}
    languages.update(LANGUAGES)
    for table in ("GSUB", "GPOS"):
        if table not in face.table_tags:
            continue
        for script in range(len(face.get_table_script_tags(table))):
            languages.update(face.get_script_language_tags(table, script))
    result = []
    for name, script_tags in SCRIPTS:
        for language in sorted(languages, key=lambda l: (l is not None, l or "")):
            union = set()
            for table in ("GSUB", "GPOS"):
                if table in face.table_tags:
                    union.update(harfbuzz_features(face, table, script_tags, language) or [])
            case = {"script": name, "features": sorted(union)}
            if language is not None:
                case["language"] = language
            result.append(case)
    return result


def main():
    build()
    build_edges()
    fonts = []
    for relative in REFERENCE_FONTS:
        path = os.path.join(FONTS, relative)
        if relative == HOSTILE_FONT:
            # fontTools cannot read the bad tables, and the library must give the tags without any name.
            features = [{k: row[k] for k in ("tag", "inGsub", "inGpos")} for row in read_features(os.path.join(FONTS, FONT))]
        else:
            features = read_features(path)
        # HarfBuzz does not sanitize the bad tables, so it lists nothing of the GSUB table of the hostile font. The
        # hostile font differs from FeatureList.ttf only in its FeatureParams, so it has the same cases.
        fonts.append({
            "font": relative.replace(os.sep, "/"),
            "features": features,
            "cases": cases(os.path.join(FONTS, FONT) if relative == HOSTILE_FONT else path),
        })
    with open(REFERENCE, "w", encoding="utf-8", newline="\n") as file:
        file.write("{\n")
        file.write('  "harfbuzz": %s,\n' % json.dumps(hb.version_string()))
        file.write('  "fonts": [\n')
        file.write(",\n".join("    " + json.dumps(font, separators=(",", ":"), ensure_ascii=False) for font in fonts))
        file.write("\n  ]\n}\n")
    print(os.path.relpath(REFERENCE, common.ROOT))


if __name__ == "__main__":
    main()
