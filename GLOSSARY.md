# PinataLabs.Typography

A .NET library that loads font files, shapes and lays out text, and hands glyph outlines to a renderer.

## Variable fonts

**Variable font**:
A font whose `fvar` table defines one or more variation axes, so one file holds a continuous range of designs.
_Avoid_: VF, OpenType variations font

**Variation axis**:
One dimension along which a variable font's design varies, named by a four-byte tag such as `wght` or `wdth`, with a minimum, a default and a maximum value.
_Avoid_: Axis of variation, design axis

**User coordinate**:
A position on a variation axis in the axis's own units, as the font declares them in `fvar`, for example 650 on `wght`.
_Avoid_: Design coordinate, axis value

**Normalised coordinate**:
A position on a variation axis mapped to the range -1 to 1, with 0 at the axis default, after the `avar` mapping. All variation data in the font is keyed by normalised coordinates.
_Avoid_: Normalized value, internal coordinate

**Default instance**:
The design a variable font draws when every normalised coordinate is 0. It is what a variable font renders as when no variation is asked for.
_Avoid_: Base instance, master

**Variation instance**:
One fixed set of normalised coordinates applied to a variable font, giving one concrete design with its own outlines and metrics.
_Avoid_: Instance font, variable instance, location

**Named instance**:
A variation instance that the font itself lists in `fvar`, with a name such as "Semibold".
_Avoid_: Predefined instance, preset

## Font matching

**Typographic family name**:
The family name in `name` ID 16, or in ID 1 when the font has no ID 16. It groups every weight, width and slope of a design into one family, for example "Teko".
_Avoid_: Legacy family name (that is ID 1, which can hold a weight, as in "Teko Light")

**Font style**:
A request for a weight, a width and a slope, with the ranges and meanings of the CSS `font-weight`, `font-stretch` and `font-style` properties.
_Avoid_: Style flags, bold and italic flags

**Style range**:
The font styles that one face can draw. A static face covers one style. A variable face covers the range of its `wght`, `wdth`, `ital` and `slnt` axes.
_Avoid_: Available styles

**Font matching**:
Picking the face of a family for a font style with the CSS Fonts Level 4 algorithm, which narrows by width, then slope, then weight. When the face is variable, the request also sets its axes.
_Avoid_: Style lookup, font fallback (that picks another family for a missing glyph)

## Shaping

**Glyph normalization**:
The step before GSUB that maps the characters of a run to the glyphs that the font has. It decomposes a character that the font lacks into its canonical parts, sorts each run of combining marks, and composes a base and a mark into the precomposed character when the font has it.
_Avoid_: Unicode normalization (NFC and NFD do not look at the font), normalising (that word is for normalised coordinates)

**Space fallback**:
Drawing a space that the font lacks, such as U+00A0 or U+2003, with the glyph of U+0020 and the width of the missing space. The character of the glyph stays, so line breaking does not change.
_Avoid_: Font fallback (that replaces a missing glyph with the glyph of another font)

**Fallback mark placement**:
Placing a mark on its base from the boxes of the two glyphs, in a font that has no GPOS table to attach it. The mark takes no advance, and its combining class gives the side of the base.
_Avoid_: Mark attachment (that is the GPOS lookup with anchors)

**Shaping context**:
The inputs that decide how one text run is shaped: the resolved features, the run's language, the script, the layout mode, whether fallback fonts exist, and the colour font support. It does not hold render settings such as DPI or hinting.
_Avoid_: Shaping options (that is the public type that `TextShaper` takes), text options (that is the public type that also holds render settings)

**Shape plan**:
The fixed steps for shaping one run with one font: the shaper kind, the GSUB and GPOS stages with their features, the features the shaper turns off, how marks lose their advance, and whether kern, mark positioning and fallback mark placement apply. It is made from the font, the script, the direction, the upright flag and the shaping context, and its steps do not change after that. The font keeps it for later runs that need the same plan, and one call at a time uses it.
_Avoid_: Shaper (that is the script-specific code that makes a plan), feature list

**Text shaper**:
The internal step that turns text, its runs with their shaping contexts, its bidi runs and a list of fallback fonts into positioned glyphs. Text layout, the public `TextShaper` and soft-hyphen shaping all call it. They differ only in what they pass.
_Avoid_: `TextShaper` (that is the public entry point, one of the three callers), font run shaper

**Line ordering**:
Putting the runs of one line in visual order from their bidi levels, with UAX #9 rules L1 and L2, in code-point positions. `BidiParagraph` and text layout each map their own units (UTF-16 code units, glyphs) to code points and back.
_Avoid_: Reordering, visual runs (that is the output of `BidiParagraph.GetVisualRuns`)

## Font subsetting

**Font subset**:
A font program that keeps the outlines of some of the glyphs of a font and leaves every glyph at its glyph ID. It has the glyph count of the font, so a PDF that picks glyphs by ID reads it as it read the font.
_Avoid_: Reduced font, stripped font (a stripped font is one with tables removed)

**Kept glyph**:
A glyph of a font subset that has its outline and its advance: a glyph that the caller asked for, glyph 0, or a glyph that a kept glyph needs.
_Avoid_: Retained glyph, used glyph

**Dropped glyph**:
A glyph that a font subset does not keep. It stays at its glyph ID and has no outline: a lone `endchar` in CFF, and no data in `glyf`.
_Avoid_: Removed glyph, deleted glyph (the glyph is still there, and empty)

**Glyph closure**:
The kept glyphs that follow from the glyphs that the caller asked for: the base and the accent of a CFF `seac` glyph, and the components of a composite TrueType glyph at any depth. For CFF it also names the subroutines that the kept charstrings call.
_Avoid_: Dependencies, component set
