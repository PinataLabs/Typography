#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Builds ColrPaint.ttf and writes ColrPaint.harfbuzz.json, which records what HarfBuzz paints for each glyph of a font
whose COLR version 1 table has every paint format.

Usage (from the repository root, fontTools 4.68 or later and uharfbuzz 0.57.0):

    python tests/tools/generate_colr_paint_reference.py

The font has a base glyph for each case: every paint format of the chapter, each extend mode of the gradients, each
composite mode, a color line with stops out of order and outside 0 to 1, a color line of one stop, and a linear gradient
whose third point is not at right angles. It also has glyphs that name each other with PaintColrGlyph, one that shares layers
with another through a PaintColrLayers that starts inside the LayerList, clip boxes of format 1 and 2, and a glyph that has
both a version 0 and a version 1 record. The font has two palettes, the second of which inverts the colors of the first.
Each glyph also records its `extents`, the box that HarfBuzz gives for it: the clip box,
or the box of the paint graph for a glyph that has none, which the `noclip_` glyphs are for. The Var formats of the first glyphs carry the variation index base
0xFFFFFFFF, which is no deltas. The glyphs after `hairline` have real index bases into a COLR ItemVariationStore (and a
DeltaSetIndexMap that is not the identity), the font has the axes VARA and VARB, and the file records every glyph at the default instance
and at the two INSTANCES, which `uharfbuzz` sets with `set_variations`.

The reference is what `ColrPaintTraversal` is meant to emit (decision 1 of ADR 0002), not the raw calls of HarfBuzz.
HarfBuzz hands a client push and pop calls for transforms, and the unnormalised color line and three points of a linear
gradient. The recording below, which stands where the library stands, does what the ADR gives to the library:

* It keeps the stack of transforms, and gives each clip and gradient the matrix that maps its coordinates to the space
  of the glyph, as (xx, yx, xy, yy, dx, dy).
* A linear gradient gets two points, from `hb_paint_reduce_linear_anchors` of HarfBuzz: the color line is at right angles
  to the line from p0 to p2, and p1 is projected onto it. When p2 is p0, the points are p0 and p1. A gradient along no
  line, which is p1 on the line from p0 to p2 or p1 at p0, is dropped.
* The stops of a color line are sorted by offset, which keeps the order of the font for equal offsets. The first
  offset becomes 0 and the last 1, and the points, the circles or the angles move to match. A color line of one stop is a
  solid fill, and a color line of no stop paints nothing.
* An angle of a sweep gradient is in degrees, as HarfBuzz gives it in radians.
* A clip box whose minimum is past its maximum clips everything out, and the library has no inverted box, so it is the box of
  zeros. The extents of the glyph keep the inverted box, as HarfBuzz gives it.

An event is a list that starts with its kind: clipGlyph, clipBox, popClip, solid, linear, radial, sweep, pushGroup and
popGroup. A color is [is_foreground, red, green, blue, alpha] in 8 bits, with the alpha of the palette entry and of the paint
multiplied, as HarfBuzz gives it. A stop is [offset, color]. `ColrPaintReferenceTests` reads the reference.
The output is deterministic for one HarfBuzz version. The reference records the version that wrote it.
"""

import json
import math
import os

os.environ["SOURCE_DATE_EPOCH"] = "0"

import uharfbuzz as hb
from fontTools.colorLib.builder import buildCOLR, buildCPAL, populateCOLRv0
from fontTools.fontBuilder import FontBuilder
from fontTools.varLib import builder as vb
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib.tables import otTables as ot
from fontTools.ttLib.tables.TupleVariation import TupleVariation

from harfbuzz_reference import FONTS, ROOT

FONT = "ColrPaint.ttf"
REFERENCE = os.path.join(FONTS, "ColrPaint.harfbuzz.json")
P = ot.PaintFormat
NO_DELTAS = 0xFFFFFFFF

# red, green at half alpha, blue, yellow, black at a quarter alpha, white.
PALETTE = [(1.0, 0.0, 0.0, 1.0), (0.0, 1.0, 0.0, 0.5), (0.0, 0.0, 1.0, 1.0), (1.0, 1.0, 0.0, 1.0), (0.0, 0.0, 0.0, 0.25),
           (1.0, 1.0, 1.0, 1.0)]
# The second palette inverts the colors of the first and keeps the alphas, so a test can tell which palette painted. HarfBuzz
# paints palette 0, and the reference holds that palette only.
PALETTE_INVERTED = [(1.0 - r, 1.0 - g, 1.0 - b, a) for r, g, b, a in PALETTE]
FOREGROUND = 0xFFFF
# Two axes, and the instances that HarfBuzz paints. The axis A runs from 0 at its default to 1000, and the axis B from -500 to 500
# around its default 0. The regions of the ItemVariationStore are A up, B down, and both, so that the instance with A at 500 and B
# at -250 (the scalars 0.5, 0.5 and 0.25) has deltas that are not whole numbers, and rounds the way HarfBuzz rounds a clip box.
AXES = [("VARA", 0, 0, 1000, "Axis A"), ("VARB", -500, 0, 500, "Axis B")]
INSTANCES = [{"VARA": 1000}, {"VARA": 500, "VARB": -250}]
REGIONS = [{"VARA": (0.0, 1.0, 1.0)}, {"VARB": (-1.0, -1.0, 0.0)}, {"VARA": (0.0, 1.0, 1.0), "VARB": (-1.0, -1.0, 0.0)}]
GHOST_GLYPH = 60000
CLIP_BOX = (-100, -100, 1100, 1100)
EXTENDS = {"pad": ot.ExtendMode.PAD, "repeat": ot.ExtendMode.REPEAT, "reflect": ot.ExtendMode.REFLECT}


# The deltas of the COLR ItemVariationStore. A Var paint takes `var=True` for no deltas, or a list of rows, one for each of its
# variable fields in field order, which `deltas` puts in the store. A row is the delta of the field for each of the REGIONS,
# in the unit of the field: 1/16384 for an F2Dot14, 1/65536 for a Fixed, and a font unit for the rest.
STORE_ROWS = []


def deltas(*rows):
    """Adds rows to the store and gives the varIndexBase of the first."""
    base = len(STORE_ROWS)
    STORE_ROWS.extend(tuple(row) if row else (0,) * len(REGIONS) for row in rows)
    return base


def var_index(var, fields):
    """Gives the varIndexBase of a Var paint that has `fields` variable fields."""
    if var is True:
        return NO_DELTAS
    if len(var) != fields:
        raise SystemExit("A paint has %d variable fields, and %d rows of deltas." % (fields, len(var)))
    return deltas(*var)


def solid(index, alpha=1.0, var=False):
    paint = {"Format": P.PaintVarSolid if var else P.PaintSolid, "PaletteIndex": index, "Alpha": alpha}
    return {**paint, "VarIndexBase": var_index(var, 1)} if var else paint


def layers(*paints):
    return {"Format": P.PaintColrLayers, "Layers": list(paints)}


def glyph(name, paint):
    return {"Format": P.PaintGlyph, "Glyph": name, "Paint": paint}


def stop(offset, index, alpha=1.0, var=False):
    entry = {"StopOffset": offset, "PaletteIndex": index, "Alpha": alpha}
    return {**entry, "VarIndexBase": var_index(var, 2)} if var else entry


def color_line(extend, stops, var=False):
    """A stop that has a fourth item, its two rows of deltas for the offset and the alpha, takes them in a VarColorLine."""
    return {"Extend": EXTENDS[extend], "ColorStop": [stop(*s[:3], var=s[3] if len(s) > 3 else var) for s in stops]}


# The stops of the color lines: red to half green, three stops from red to blue, out of order and outside 0 to 1, one stop.
TWO_STOPS = [(0.0, 0), (1.0, 1, 0.5)]
THREE_STOPS = [(0.0, 0), (0.5, 3, 0.75), (1.0, 2)]
UNSORTED_STOPS = [(1.5, 2), (-0.5, 0), (0.5, 3, 0.5), (0.5, FOREGROUND, 0.25)]
ONE_STOP = [(0.25, 2, 0.5)]
NO_STOPS = []
SAME_STOPS = [(0.5, 0), (0.5, 2)]


def linear(stops, extend="pad", var=False, points=(100, 100, 900, 100, 100, 500)):
    x0, y0, x1, y1, x2, y2 = points
    return {"Format": P.PaintVarLinearGradient if var else P.PaintLinearGradient, "ColorLine": color_line(extend, stops, bool(var)),
            "x0": x0, "y0": y0, "x1": x1, "y1": y1, "x2": x2, "y2": y2, **({"VarIndexBase": var_index(var, 6)} if var else {})}


def radial(stops, extend="pad", var=False):
    return {"Format": P.PaintVarRadialGradient if var else P.PaintRadialGradient, "ColorLine": color_line(extend, stops, bool(var)),
            "x0": 400, "y0": 450, "r0": 50, "x1": 600, "y1": 550, "r1": 400, **({"VarIndexBase": var_index(var, 6)} if var else {})}


def sweep(stops, extend="pad", var=False):
    return {"Format": P.PaintVarSweepGradient if var else P.PaintSweepGradient, "ColorLine": color_line(extend, stops, bool(var)),
            "centerX": 500, "centerY": 500, "startAngle": 45.0, "endAngle": 270.0, **({"VarIndexBase": var_index(var, 4)} if var else {})}


def transform(fields, name, var, paint):
    kind = ("PaintVar" if var else "Paint") + name
    return {"Format": getattr(P, kind), **fields, **({"VarIndexBase": var_index(var, len(fields))} if var else {}), "Paint": paint}


def affine(var):
    fields = {"xx": 1.25, "yx": 0.25, "xy": -0.5, "yy": 0.75, "dx": 40, "dy": -30}
    return {"Format": P.PaintVarTransform if var else P.PaintTransform,
            "Transform": {**fields, **({"VarIndexBase": var_index(var, 6)} if var else {})}}


def transform_cases(leaf):
    """Gives the glyph of each transform paint, in its static and its Var form, above the same child."""
    cases = {}
    for var in (False, True):
        tag = "var_" if var else ""
        cases[tag + "transform"] = {**affine(var), "Paint": leaf}
        cases[tag + "translate"] = transform({"dx": 120, "dy": -80}, "Translate", var, leaf)
        cases[tag + "scale"] = transform({"scaleX": 0.5, "scaleY": 1.5}, "Scale", var, leaf)
        cases[tag + "scale_center"] = transform({"scaleX": 0.5, "scaleY": 1.5, "centerX": 300, "centerY": 400}, "ScaleAroundCenter", var, leaf)
        cases[tag + "scale_uniform"] = transform({"scale": 0.75}, "ScaleUniform", var, leaf)
        cases[tag + "scale_uniform_center"] = transform({"scale": 0.75, "centerX": 300, "centerY": 400}, "ScaleUniformAroundCenter", var, leaf)
        cases[tag + "rotate"] = transform({"angle": 30.0}, "Rotate", var, leaf)
        cases[tag + "rotate_center"] = transform({"angle": -45.0, "centerX": 300, "centerY": 400}, "RotateAroundCenter", var, leaf)
        cases[tag + "skew"] = transform({"xSkewAngle": 10.0, "ySkewAngle": -20.0}, "Skew", var, leaf)
        cases[tag + "skew_center"] = transform({"xSkewAngle": -15.0, "ySkewAngle": 5.0, "centerX": 300, "centerY": 400}, "SkewAroundCenter", var, leaf)
    return cases


def composite_cases(source_shift=None):
    """Gives a glyph for each composite mode. With a shift (dx, dy), the source is moved by it, so that the source and the
    backdrop have different extents and a mode that picks the wrong one of them, or the wrong union or intersection, shows."""
    modes = {mode.name.lower(): mode for mode in ot.CompositeMode}
    source = glyph("box", solid(0, 0.75))
    if source_shift:
        source = transform({"dx": source_shift[0], "dy": source_shift[1]}, "Translate", False, source)
    return {"composite_" + name: {"Format": P.PaintComposite, "SourcePaint": source, "CompositeMode": mode,
                                  "BackdropPaint": glyph("tri", linear(TWO_STOPS))} for name, mode in modes.items()}


def build_cases():
    """Gives the paint of each color glyph, and the glyphs that have a clip box of format 2, as a map from name."""
    box = glyph("box", solid(0))
    cases = {
        "solid": box,
        "bare_solid": solid(0),
        "bare_layers": layers(solid(0), solid(1, 0.5), solid(2, 0.25)),
        "solid_alpha": glyph("box", solid(1, 0.5)),
        "solid_foreground": glyph("box", solid(FOREGROUND, 0.75)),
        "var_solid": glyph("box", solid(2, 0.5, var=True)),
        "glyph_nested": glyph("box", glyph("tri", solid(3))),
        "layers": layers(glyph("box", solid(0)), glyph("tri", solid(1)), glyph("bar", solid(2, 0.5))),
        "layers_shared": layers(glyph("box", solid(0)), glyph("tri", solid(1)), glyph("bar", solid(3))),
        "layers_two": layers(glyph("box", solid(0)), glyph("tri", solid(1))),
    }
    for extend in EXTENDS:
        cases["linear_" + extend] = glyph("box", linear(THREE_STOPS, extend))
        cases["radial_" + extend] = glyph("box", radial(THREE_STOPS, extend))
        cases["sweep_" + extend] = glyph("box", sweep(THREE_STOPS, extend))
    cases["linear_skewed"] = glyph("box", linear(TWO_STOPS, points=(100, 100, 900, 300, 300, 500)))
    cases["linear_unsorted"] = glyph("box", linear(UNSORTED_STOPS, "reflect"))
    cases["radial_unsorted"] = glyph("box", radial(UNSORTED_STOPS, "repeat"))
    cases["sweep_unsorted"] = glyph("box", sweep(UNSORTED_STOPS, "pad"))
    cases["linear_one_stop"] = glyph("box", linear(ONE_STOP))
    cases["linear_no_stops"] = glyph("box", linear(NO_STOPS))
    cases["linear_same_offsets"] = glyph("box", linear(SAME_STOPS))
    cases["var_linear"] = glyph("box", linear(THREE_STOPS, var=True))
    cases["var_radial"] = glyph("box", radial(THREE_STOPS, var=True))
    cases["var_sweep"] = glyph("box", sweep(THREE_STOPS, var=True))
    cases.update(transform_cases(box))
    cases["transform_chain"] = transform({"dx": 200, "dy": 100}, "Translate", False,
                                         transform({"angle": 30.0}, "Rotate", False,
                                                    transform({"scaleX": 0.5, "scaleY": 1.5}, "Scale", False, glyph("box", linear(TWO_STOPS)))))
    cases.update(composite_cases())
    cases["colr_glyph"] = {"Format": P.PaintColrGlyph, "Glyph": "solid"}
    cases["colr_glyph_clipped"] = transform({"scale": 0.5}, "ScaleUniform", False, {"Format": P.PaintColrGlyph, "Glyph": "clip_one"})
    cases["colr_glyph_layers"] = layers({"Format": P.PaintColrGlyph, "Glyph": "layers_two"}, glyph("bar", solid(5, 0.5)))
    cases["clip_one"] = box
    cases["clip_two"] = box
    cases["both_versions"] = glyph("tri", solid(2))

    # The third point of a linear gradient: at the first point it gives no direction, and on the line from the first point to
    # the second it gives a gradient along no line. These cases follow the others, so that the glyph IDs of the others stay.
    cases["linear_p2_is_p0"] = glyph("box", linear(TWO_STOPS, points=(100, 100, 900, 300, 100, 100)))
    cases["linear_p1_is_p0"] = glyph("box", linear(TWO_STOPS, points=(100, 100, 100, 100, 100, 500)))
    cases["linear_p1_on_p0p2"] = glyph("box", linear(TWO_STOPS, points=(100, 100, 300, 100, 900, 100)))

    # Glyphs without a clip box, for the bounds that `ColrPaintBoundsTests` compares. Each has its fills under a PaintGlyph, so
    # HarfBuzz knows the extent of its graph (it paints nothing for a bare fill outside any clip). They follow the others, so that the glyph IDs of the others stay.
    for name, paint in {**transform_cases(box), **composite_cases((300, 200))}.items():
        cases["noclip_" + name] = paint
    cases["noclip_colr_glyph"] = {"Format": P.PaintColrGlyph, "Glyph": "solid"}
    cases["noclip_colr_glyph_clipped"] = transform({"scale": 0.5}, "ScaleUniform", False, {"Format": P.PaintColrGlyph, "Glyph": "clip_one"})
    cases["noclip_colr_glyph_layers"] = layers({"Format": P.PaintColrGlyph, "Glyph": "layers_two"}, glyph("bar", solid(5, 0.5)))
    cases["noclip_layers_moved"] = layers(transform({"dx": -300, "dy": 50}, "Translate", False, glyph("tri", solid(1))),
                                          transform({"angle": 90.0}, "Rotate", False, glyph("bar", solid(2))))
    cases["noclip_radial"] = glyph("box", radial(THREE_STOPS))

    # Clips of glyphs that have no outline, or an outline of no area. The base glyphs here have no outline either, and .notdef
    # has one, so a box that is taken from .notdef for an empty glyph shows. `solid` is a glyph without an outline.
    cases["noclip_empty_clip"] = glyph("solid", solid(0))
    cases["noclip_empty_clip_beside"] = layers(glyph("box", solid(0)), glyph("solid", solid(1)))
    cases["noclip_hairline_clip"] = glyph("hairline", solid(0))
    cases["noclip_hairline_clip_beside"] = layers(glyph("box", solid(0)), glyph("hairline", solid(1)))
    cases["noclip_bare_solid"] = solid(0)
    return cases


def build_var_cases():
    """Gives the glyphs that have deltas, as a map from name, and the clip boxes of format 2 with real deltas that they need.
    Each Var format has a glyph here that has a real varIndexBase, and the font has more of them than the glyphs of the other
    cases, so these glyphs follow all of them and the glyph IDs of the others stay."""
    box = glyph("box", solid(0))
    cases = {}
    clips = {}

    # The alpha of a solid, 0.25 up at A and 0.125 down at B (F2Dot14 units).
    cases["varied_solid"] = glyph("box", solid(2, 0.5, var=[(4096, -2048, 1000)]))

    # A linear gradient whose points, third point and stops all have deltas. The stops are (offset, color, alpha, rows).
    cases["varied_linear"] = glyph("box", linear(
        [(0.0, 0, 1.0, [None, (-4096, 0, 2048)]), (0.5, 3, 0.75, [(3277, -1638, 0), (-2048, 0, 0)]), (1.0, 2, 1.0, [(-1638, 0, 819), None])],
        var=[(100, 0, 20), (0, 60, 0), (-200, 40, 0), (150, 0, 80), (0, 30, 0), (-100, 0, 0)]))
    # The deltas move a stop past its neighbour, so the color line sorts differently from the default instance.
    cases["varied_linear_reorder"] = glyph("box", linear(
        [(0.0, 0, 1.0, [None, None]), (0.4, 3, 1.0, [(6554, 0, 0), None]), (0.6, 2, 1.0, [None, None]), (1.0, 1, 1.0, [None, None])],
        "reflect", var=[None] * 6))
    cases["varied_radial"] = glyph("box", radial(
        [(0.0, 0, 1.0, [(1638, 0, 0), None]), (0.5, 3, 0.75, [None, (-2048, 0, 0)]), (1.0, 2, 1.0, [None, None])], "repeat",
        var=[(50, 0, 10), (0, -30, 0), (20, -10, 5), (-100, 0, 0), (60, 0, -20), (-100, 50, 0)]))
    cases["varied_sweep"] = glyph("box", sweep(
        [(0.0, 0, 1.0, [None, None]), (0.5, 3, 0.75, [(-1638, 0, 0), (1024, 0, 0)]), (1.0, 2, 1.0, [None, None])], "reflect",
        var=[(30, 0, 0), (0, -20, 0), (1024, -512, 0), (-2048, 0, 1024)]))

    # The Var transforms, each over a child that is a fill under a clip. A Fixed delta is in 1/65536, so 65536 is one font unit
    # of translation and 16384 is a quarter of a scale.
    leaf = glyph("box", linear(TWO_STOPS))
    cases["varied_transform"] = {**affine(var=[(16384, 0, -8192), (0, 8192, 0), (-8192, 0, 4096), (0, -16384, 0), (20 * 65536, 0, 4 * 65536), (-10 * 65536, 5 * 65536, 0)]), "Paint": leaf}
    cases["varied_translate"] = transform({"dx": 120, "dy": -80}, "Translate", [(20, -10, 5), (-30, 0, 10)], leaf)
    cases["varied_scale"] = transform({"scaleX": 0.5, "scaleY": 1.5}, "Scale", [(-4096, 0, 2048), (2048, 1024, 0)], leaf)
    cases["varied_scale_center"] = transform({"scaleX": 0.5, "scaleY": 1.5, "centerX": 300, "centerY": 400}, "ScaleAroundCenter",
                                             [(-4096, 0, 2048), (2048, 1024, 0), (50, 0, 0), (0, -50, 25)], leaf)
    cases["varied_scale_uniform"] = transform({"scale": 0.75}, "ScaleUniform", [(4096, -2048, 1024)], leaf)
    cases["varied_scale_uniform_center"] = transform({"scale": 0.75, "centerX": 300, "centerY": 400}, "ScaleUniformAroundCenter",
                                                     [(-4096, 1024, 0), (50, 0, 20), (0, -60, 0)], leaf)
    cases["varied_rotate"] = transform({"angle": 30.0}, "Rotate", [(2731, -1365, 683)], leaf)
    cases["varied_rotate_center"] = transform({"angle": -45.0, "centerX": 300, "centerY": 400}, "RotateAroundCenter",
                                              [(2731, -1365, 683), (40, 0, 0), (0, 30, -10)], leaf)
    cases["varied_skew"] = transform({"xSkewAngle": 10.0, "ySkewAngle": -20.0}, "Skew", [(1000, 0, -500), (-1500, 700, 0)], leaf)
    cases["varied_skew_center"] = transform({"xSkewAngle": -15.0, "ySkewAngle": 5.0, "centerX": 300, "centerY": 400}, "SkewAroundCenter",
                                            [(1000, 0, -500), (-1500, 700, 0), (30, 0, 0), (0, -30, 15)], leaf)

    # The clip boxes of format 2 with deltas, over the same fill. With A at 500 and B at -250 the deltas are not whole numbers.
    cases["varied_clip"] = box
    clips["varied_clip"] = (-100, -100, 1100, 1100, deltas((40, 0, 11), (-20, 15, 0), (100, 0, 21), (-60, 0, 31)))

    # The outline that clips changes with the instance, and so do the bounds of a glyph that has no clip box.
    cases["noclip_varied_outline"] = glyph("vbox", solid(0))
    cases["noclip_varied_translate"] = transform({"dx": 120, "dy": -80}, "Translate", [(20, -10, 5), (-30, 0, 10)], glyph("box", solid(1)))
    cases["noclip_varied_outline_scaled"] = transform({"scale": 0.75, "centerX": 300, "centerY": 400}, "ScaleUniformAroundCenter",
                                                      [(-4096, 1024, 0), (50, 0, 20), (0, -60, 0)], glyph("vbox", solid(2)))
    cases["noclip_varied_layers"] = layers(glyph("vbox", solid(0)), transform({"angle": 30.0}, "Rotate", [(2731, -1365, 683)], glyph("tri", solid(1))))
    return cases, clips


def build_late_cases():
    """Gives the glyphs that follow the glyphs with deltas, so that the glyph IDs of the others stay, and their clip boxes.
    They have no deltas."""
    # A clip box of format 1 whose minimum x is past its maximum x.
    return {"inverted_clip": solid(0)}, {"inverted_clip": (900, -100, 100, 1100)}


# A glyph with a clip box of its own, in format 1 and in format 2.
CLIP_BOXES = {"clip_one": (0, 0, 800, 900), "clip_two": (10, 20, 700, 800, NO_DELTAS)}
BOTH_VERSIONS_V0 = [("box", 0), ("bar", 1)]

# HarfBuzz paints a glyph only when it knows the extent of the graph. A graph whose fills are all under a PaintGlyph has
# one, and a bare fill has none, so these glyphs have no clip box and the other glyphs have the box of CLIP_BOX.
NO_CLIP_BOX = {"solid", "solid_alpha", "solid_foreground", "glyph_nested", "layers", "layers_shared", "layers_two"}


def draw_shapes(names):
    glyphs = {}
    shapes = {
        "box": [(100, 100), (100, 900), (900, 900), (900, 100)],
        "tri": [(100, 100), (500, 900), (900, 100)],
        "bar": [(0, 400), (0, 600), (1000, 600), (1000, 400)],
        # .notdef has an outline, unlike the glyphs of the cases, and `hairline` has one of no width.
        ".notdef": [(-200, -200), (-200, 1300), (1300, 1300), (1300, -200)],
        "hairline": [(100, 100), (100, 900)],
        # The outline that gvar varies.
        "vbox": [(100, 100), (100, 900), (900, 900), (900, 100)],
    }
    for name in names:
        pen = TTGlyphPen(None)
        if name in shapes:
            points = shapes[name]
            pen.moveTo(points[0])
            for point in points[1:]:
                pen.lineTo(point)
            pen.closePath()
        glyphs[name] = pen.glyph()
    return glyphs


def build_store():
    """Gives the ItemVariationStore and the DeltaSetIndexMap of the COLR table. The map is not the identity: it sends the index
    i to the row that is i from the end of the store, so a reader that skips the map reads the wrong rows."""
    count = len(STORE_ROWS)
    data = vb.buildVarData(list(range(len(REGIONS))), [list(row) for row in reversed(STORE_ROWS)], optimize=False)
    store = vb.buildVarStore(vb.buildVarRegionList(REGIONS, [axis[0] for axis in AXES]), [data])
    index_map = ot.DeltaSetIndexMap()
    index_map.mapping = [count - 1 - i for i in range(count)]
    return store, index_map


def vary_outline(builder):
    """Gives the glyph `vbox` deltas for each of the three regions, and the other glyphs none."""
    shifts = {
        (("VARA", (0.0, 1.0, 1.0)),): [(-50, -30), (-50, 70), (100, 60), (100, -40)],
        (("VARB", (-1.0, -1.0, 0.0)),): [(10, 0), (0, -20), (-30, 0), (0, 40)],
        (("VARA", (0.0, 1.0, 1.0)), ("VARB", (-1.0, -1.0, 0.0))): [(20, 20), (0, 0), (-20, 10), (0, -10)],
    }
    tuples = [TupleVariation(dict(support), points + [(0, 0)] * 4) for support, points in shifts.items()]
    builder.setupGvar({"vbox": tuples})


def main():
    cases = build_cases()
    var_cases, var_clips = build_var_cases()
    late_cases, late_clips = build_late_cases()
    all_cases = {**cases, **var_cases, **late_cases}
    names = [".notdef", "box", "tri", "bar"] + list(cases) + ["hairline", "vbox"] + list(var_cases) + list(late_cases)
    builder = FontBuilder(1000, isTTF=True)
    builder.setupGlyphOrder(names)
    # A glyph is at the code point 0xE000 + its ID - 4, which the tests use, so the glyphs after `hairline` and `vbox`, which have no code point, skip two.
    builder.setupCharacterMap({0xE000 + names.index(name) - 4: name for name in all_cases})
    builder.setupGlyf(draw_shapes(names))
    # The left side bearing is the glyph's xMin, as HarfBuzz takes the x of its extents from it.
    builder.setupHorizontalMetrics({name: (1000, 0 if name == "bar" else -200 if name == ".notdef" else 100 if name in ("box", "hairline", "tri", "vbox") else 0) for name in names})
    builder.setupHorizontalHeader(ascent=800, descent=-200)
    builder.setupNameTable({"familyName": "ColrPaint", "styleName": "Regular"})
    builder.setupOS2(sTypoAscender=800, sTypoDescender=-200, usWinAscent=800, usWinDescent=200)
    builder.setupPost(keepGlyphNames=False)
    builder.setupFvar(AXES, [])
    vary_outline(builder)
    font = builder.font
    glyph_map = font.getReverseGlyphMap()

    own_clips = {**CLIP_BOXES, **var_clips, **late_clips}
    clip_boxes = {name: own_clips.get(name, CLIP_BOX) for name in all_cases if name not in NO_CLIP_BOX and not name.startswith("noclip_")}
    # A base glyph record for a glyph ID that the font has no glyph for, which the bounds of a glyph must not give a box.
    # The reverse glyph map is the one that the table is compiled with, so the ghost goes in it.
    glyph_map["ghost"] = GHOST_GLYPH
    store, index_map = build_store()
    colr = buildCOLR({**all_cases, "ghost": glyph("box", solid(0))}, version=1, glyphMap=glyph_map, clipBoxes=clip_boxes,
                     varStore=store, varIndexMap=index_map)
    populateCOLRv0(colr.table, {"both_versions": BOTH_VERSIONS_V0}, glyph_map)
    font["COLR"] = colr
    check_formats(colr.table)
    font["CPAL"] = buildCPAL([PALETTE, PALETTE_INVERTED])
    path = os.path.join(FONTS, FONT)
    font.save(path)

    with open(path, "rb") as file:
        face = hb.Face(file.read())
    default = hb.Font(face)
    default_rows = {str(glyph_map[name]): row_of(default, name, glyph_map) for name in all_cases}
    instances = []
    for variations in INSTANCES:
        instance = hb.Font(face)
        instance.set_variations(variations)
        instances.append({"variations": variations, "rows": {str(glyph_map[name]): row_of(instance, name, glyph_map) for name in all_cases}})
    check_instances(default_rows, instances, var_cases)

    with open(REFERENCE, "w", encoding="utf-8", newline="\n") as file:
        file.write("{\n")
        file.write('  "harfbuzz": %s,\n' % json.dumps(hb.version_string()))
        file.write('  "palette": %s,\n' % json.dumps([[round(c * 255) for c in color] for color in PALETTE], separators=(",", ":")))
        file.write('  "glyphs": {\n%s\n  },\n' % format_rows(default_rows))
        file.write('  "instances": [\n%s\n  ]\n}\n' % ",\n".join(
            '    {"variations": %s, "glyphs": {\n%s\n    }}' % (json.dumps(instance["variations"], separators=(",", ":")), format_rows(instance["rows"]))
            for instance in instances))
    print(os.path.relpath(path, ROOT), os.path.relpath(REFERENCE, ROOT), len(default_rows), "glyphs", len(STORE_ROWS), "rows of deltas")


def row_of(font, name, glyph_map):
    gid = glyph_map[name]
    return {"name": name, "extents": extents(font, gid), "events": record(font, gid)}


def format_rows(rows):
    return ",\n".join('    "%s": {"name": "%s", "extents": %s, "events": [\n%s\n    ]}' % (
        gid, row["name"], json.dumps(row["extents"]), ",\n".join("      " + json.dumps(event, separators=(",", ":")) for event in row["events"]))
        for gid, row in rows.items())


def check_instances(default_rows, instances, var_cases):
    """Fails when a glyph that has deltas paints as it does at the default instance, which would test nothing."""
    for gid, row in default_rows.items():
        if row["name"] not in var_cases:
            continue
        for instance in instances:
            other = instance["rows"][gid]
            if other["events"] == row["events"] and other["extents"] == row["extents"]:
                raise SystemExit("%s paints at %s as it does at the default instance." % (row["name"], instance["variations"]))


def extents(font, gid):
    """Gives the box that `hb_font_get_glyph_extents` has for a glyph as [xMin, yMin, xMax, yMax] in font units, or None."""
    box = font.get_glyph_extents(gid)
    if box is None:
        return None
    return [box.x_bearing, box.y_bearing + box.height, box.x_bearing + box.width, box.y_bearing]


def check_formats(colr):
    """Fails when a paint format of the chapter is in no glyph."""
    formats = set()
    for record in colr.BaseGlyphList.BaseGlyphPaintRecord:
        record.Paint.traverse(colr, lambda paint: formats.add(int(paint.Format)))
    missing = set(range(1, 33)) - formats
    if missing:
        raise SystemExit("No glyph has the paint formats %s." % sorted(missing))


IDENTITY = (1.0, 0.0, 0.0, 1.0, 0.0, 0.0)


def multiply(a, b):
    """Gives the transform that applies a, and then b, where each is (xx, yx, xy, yy, dx, dy)."""
    return (a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3],
            a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3],
            a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5])


def color_of(color, is_foreground):
    return [bool(is_foreground), color.red, color.green, color.blue, color.alpha]


def record(font, gid):
    """Paints the glyph with HarfBuzz, and gives the events that the library emits for it."""
    events = []
    stack = [IDENTITY]
    funcs = hb.PaintFuncs()

    def push_transform(xx, yx, xy, yy, dx, dy, data):
        stack.append(multiply((xx, yx, xy, yy, dx, dy), stack[-1]))

    def pop_transform(data):
        stack.pop()

    def push_clip_glyph(glyph, data):
        events.append(["clipGlyph", glyph, list(stack[-1])])

    def push_clip_rectangle(x_min, y_min, x_max, y_max, data):
        if x_min > x_max or y_min > y_max:
            x_min = y_min = x_max = y_max = 0.0
        events.append(["clipBox", x_min, y_min, x_max, y_max, list(stack[-1])])

    def pop_clip(data):
        events.append(["popClip"])

    def paint_color(color, is_foreground, data):
        events.append(["solid", color_of(color, is_foreground)])

    def stops_of(line):
        """Normalises the color line, and gives the stops and the offsets of its first and last stop, or None."""
        stops = sorted(enumerate(line.color_stops), key=lambda s: (s[1].offset, s[0]))
        stops = [s for _, s in stops]
        if not stops:
            return None
        if len(stops) == 1:
            events.append(["solid", color_of(stops[0].color, stops[0].is_foreground)])
            return None
        first, last = stops[0].offset, stops[-1].offset
        if first == last:
            # The color jumps at one offset, and the line gets a width that an F2Dot14 offset cannot have.
            last = first + 1 / 16384
            offsets = [0.0] + [1.0] * (len(stops) - 1)
        else:
            offsets = [(s.offset - first) / (last - first) for s in stops]
        normal = [[offset, color_of(s.color, s.is_foreground)] for offset, s in zip(offsets, stops)]
        return normal, first, last

    def linear_gradient(line, x0, y0, x1, y1, x2, y2, data):
        # HarfBuzz hands the client the three points as the font has them, and hb_paint_reduce_linear_anchors, which its own
        # cairo and raster painters call, reduces them to two. The same function is here, with its rules for P2 at P0, where
        # the axis runs from P0 to P1, and for P1 on the line from P0 to P2, where it runs along no line.
        q2 = (x2 - x0, y2 - y0)
        s = q2[0] ** 2 + q2[1] ** 2
        q1 = (x1 - x0, y1 - y0)
        if s < 1e-6:
            x1p, y1p = x1, y1
        elif q1[0] * q2[1] == q1[1] * q2[0]:
            x1p, y1p = x0, y0
        else:
            k = (q2[0] * q1[0] + q2[1] * q1[1]) / s
            x1p, y1p = x1 - k * q2[0], y1 - k * q2[1]
        if (x1p, y1p) == (x0, y0):
            return
        normalised = stops_of(line)
        if normalised is None:
            return
        stops, first, last = normalised
        direction = (x1p - x0, y1p - y0)
        events.append(["linear", x0 + direction[0] * first, y0 + direction[1] * first, x0 + direction[0] * last,
                       y0 + direction[1] * last, int(line.extend), stops, list(stack[-1])])

    def radial_gradient(line, x0, y0, r0, x1, y1, r1, data):
        normalised = stops_of(line)
        if normalised is None:
            return
        stops, first, last = normalised
        lerp = lambda a, b, t: a + (b - a) * t
        events.append(["radial", lerp(x0, x1, first), lerp(y0, y1, first), lerp(r0, r1, first), lerp(x0, x1, last),
                       lerp(y0, y1, last), lerp(r0, r1, last), int(line.extend), stops, list(stack[-1])])

    def sweep_gradient(line, x0, y0, start, end, data):
        normalised = stops_of(line)
        if normalised is None:
            return
        stops, first, last = normalised
        start, end = math.degrees(start), math.degrees(end)
        events.append(["sweep", x0, y0, start + (end - start) * first, start + (end - start) * last, int(line.extend), stops,
                       list(stack[-1])])

    funcs.set_push_transform_func(push_transform)
    funcs.set_pop_transform_func(pop_transform)
    funcs.set_push_clip_glyph_func(push_clip_glyph)
    funcs.set_push_clip_rectangle_func(push_clip_rectangle)
    funcs.set_pop_clip_func(pop_clip)
    funcs.set_color_func(paint_color)
    funcs.set_linear_gradient_func(linear_gradient)
    funcs.set_radial_gradient_func(radial_gradient)
    funcs.set_sweep_gradient_func(sweep_gradient)
    funcs.set_push_group_func(lambda data: events.append(["pushGroup"]))
    funcs.set_pop_group_func(lambda mode, data: events.append(["popGroup", int(mode)]))
    font.paint_glyph(gid, funcs, None, 0, hb.Color(0, 0, 0, 255))
    return events


if __name__ == "__main__":
    main()
