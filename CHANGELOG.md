# Changelog

All notable changes to PinataLabs.Typography are recorded in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

PinataLabs.Typography is a fork of an Apache-2.0 project, taken at commit `32bef429`.
See `NOTICE` for the original project and its copyright.
The entries below describe the changes from that commit.

## Public API changes

The public API is recorded in `src/PinataLabs.Typography/PublicAPI.Shipped.txt` and
`src/PinataLabs.Typography.Unicode/PublicAPI.Shipped.txt`, one for each package.
`Microsoft.CodeAnalysis.PublicApiAnalyzers` checks them, and the build fails when the
public surface does not match the PublicAPI files.

An additive or breaking public API change needs all of these:

1. A proposal that the maintainer approves.
2. A commit of its own.
3. A matching change to `PublicAPI.Unshipped.txt` in the project that declares the API.
4. An entry in this file.

## Unicode version

`PinataLabs.Typography.Unicode` reports the Unicode version of its data in `UnicodeInfo.Version`.
A release whose Unicode version differs from the release before it says so in its entry, in the
form "The Unicode data is version 18.0.0, up from 17.0.0", because a caller can pin its own
Unicode conformance suites to that version.

## [Unreleased]

## [1.1.3] - 2027-01-02

### Changed

- `TextShaper.Shape` and layout shape text faster and with less memory (#384).

## [1.1.2] - 2026-12-28

### Fixed

- Automatic fractions follow the language of the text run. A `TextRun` whose `Language` differs from `TextOptions.Language`
  formed a fraction, or not, by the features that the font has for the language of the options (#357).
- Layout puts a ZWNJ or ZWJ where `BidiParagraph.GetVisualRuns` puts it. Between two bidi levels, a joiner now goes with
  the letter after it when that letter joins backward, and with the character before it otherwise. Layout kept it at the
  level of the character before it, or at the paragraph level at the end of a line or before a tab (#358).
- The caret and the selection of a letter with a ZWNJ or ZWJ after it cover that letter only. Where the bidi level changed
  after the joiner, as in `a بب` + ZWJ in a left-to-right paragraph, those of the last letter covered the whole word
  (#358).
- A ZWJ between two bidi levels joins the Arabic letter after it, as in HarfBuzz 15.0.0. After a space, a bracket or a
  ZWNJ, as in `(` + ZWJ + `س` in a left-to-right paragraph, the letter took its isolated form (#358).

## [1.1.1] - 2026-12-14

### Changed

- Hinted TrueType text renders faster when the same glyphs are drawn again. Each laid-out glyph hinted its outline again,
  so every layout ran the hinting interpreter for every glyph. The hinted outline is now kept on the font's glyph and
  shared by its layouts, keyed by size, offset, rotation and hinting mode, so the output does not change. Drawing the same
  hinted text a second time runs no hinting (#352).

### Fixed

- With hinting on, a GPOS anchor of format 2 placed marks and cursive glyphs at a contour point of the glyph that the
  code point maps to in `cmap`, which after a substitution is another glyph. HarfBuzz 15.0.0 uses the design x and y of
  a format 2 anchor at every size, and so does the library now. Turning hinting on no longer moves marks (#353).
- A hinted TrueType glyph could take another outline depending on the glyphs hinted before it. The interpreter kept the
  control value and storage writes of one glyph program for the next glyph, so on a font such as Sumana the same text
  drew differently after other text. As in FreeType 2.13.2, each glyph program now starts from the values that `prep`
  left, and its writes last only for that glyph (#355).

## [1.1.0] - 2026-12-13

### Added

- **`IPaintGlyphRenderer`, `PaintColor`, `ColorStop`, `GradientExtend`, `ColorCompositeMode`, `GlyphType.ColrPaint`,
  `ColorFontSupport.ColrV1` and `GlyphRendererParameters.ColorPaletteIndex`.** They draw the COLR version 1 paint graphs
  of color fonts (ADR 0002). A renderer that implements `IPaintGlyphRenderer` gets, for a glyph of the type `ColrPaint`,
  device-space clip paths, solid, linear, radial and sweep fills, and groups with a composite mode. The library owns the
  transform stack and resolves the palette of `TextOptions.ColorPalette`, the third point of a linear gradient and the
  color line, so the renderer sees no palette index. `ColorPaletteIndex` is the resolved palette of a painted glyph, so a
  renderer can key a cache of painted glyphs by it. The values of `ColorCompositeMode` and `GradientExtend` are those of
  the COLR table. `GlyphType.ColrPaint` follows `Hyphen` and has the value 4 (#293, part of #261).
- **`TextOptions.Hyphens`, the `Hyphens` enum and `GlyphType.Hyphen`.** They follow CSS Text 3 `hyphens`.
  `Hyphens.Manual`, the default, shows a hyphen at the end of a line that breaks after a soft hyphen (U+00AD), and
  `Hyphens.None` shows none, as 1.0.x did. The hyphen is a glyph of the font of the word: U+2010, or U+002D when the
  font lacks U+2010. A font with neither shows no hyphen. Its glyph has the `GlyphType` `Hyphen`, so a renderer or a
  caller that extracts the text can tell it from the characters of the text (#255).
- **`Hyphens.Auto`, `HyphenationPatterns` and `TextOptions.HyphenationPatterns`.** `Auto` is CSS `hyphens: auto`: a
  line can also break inside a word, with a hyphen at its end, where the hyphenation patterns of the language of the
  word allow. `HyphenationPatterns.Load` reads TeX patterns that the caller supplies, such as the files of the
  hyph-utf8 project, with `LeftMin` and `RightMin` as language data (default 2 and 3), and `Hyphenate` returns the
  places where a word may break, by Liang's algorithm. `TextOptions.HyphenationPatterns` maps the tag of an OpenType
  language system to its patterns, and the language of a word is that of its text run or else `TextOptions.Language`.
  Text with a language that has no patterns breaks at its soft hyphens only. A word with a soft hyphen breaks only at
  its soft hyphens. The hyphen of an `Auto` break has the text index of the last letter of the word before it, and
  no break is taken inside a ligature or at no glyph. A letter with its combining marks counts once toward `LeftMin`
  and `RightMin`, and a decomposed word breaks where the composed one does. No patterns ship with the package, because
  their licences differ (#255).

- **`GlyphBounds.StringIndex` and `GlyphBounds.GraphemeIndex`.** Each entry that `TryMeasureCharacterAdvances`,
  `TryMeasureCharacterSizes` and `TryMeasureCharacterBounds` give now says where its glyph is in the text, so a caller
  can map a glyph back to the text when a character repeats. `StringIndex` is the UTF-16 index of the first character
  of the glyph's cluster, as `ShapedGlyph.Cluster` gives it: a mark, each layer of a color glyph, and each glyph of a
  ligature or a decomposition take the index of the first character of their cluster. `GraphemeIndex` counts grapheme
  clusters, as `TextRun.Start` does. Glyphs from fallback fonts and in bidi text keep the index of their characters in
  the text, whatever their visual order. A new constructor takes both indices; the shipped one remains (#254).
- **`TextMeasurer.GetLineMetrics` and `LineMetrics`.** They give one entry for each line of the laid-out text, in the
  order of the text: its range in the text as a UTF-16 `StringIndex` and `StringLength` and as a `GraphemeIndex` and
  `GraphemeCount`, the `Ascender` from the top of the line box to the baseline, the `Descender` from the baseline to
  the bottom, the `LineHeight` with `LineSpacing` applied, the top-left `Start` of the line box and its `Extent` along
  the line. The ranges cover the text with no gap, so a line holds the whitespace and the line break that end it. Text
  that no line lays out, such as a lone variation selector, gives one line of its whole range, at `Origin` and with no
  size.
  Positions are in the space of `TryMeasureCharacterBounds`. Hit testing, carets and selection follow in #262 (#254).
- **`TextOptions.Features`, `TextOptions.Language`, `TextRun.Features` and `TextRun.Language`.** Layout can turn an
  OpenType feature off, such as `liga`, as well as on, and can set the OpenType language system, such as `TRK ` for the
  Turkish forms of `locl`. A text run sets them for a range of graphemes: its features merge with those of the options
  by tag, and the last entry for a tag counts. The text is shaped in separate pieces where the features or the language
  change, as a caller of HarfBuzz shapes a buffer for each, so a ligature does not form across that boundary. A `kern`
  entry in `Features` overrides `KerningMode`; a `kern` tag in `FeatureTags` does not, as in 1.0.1.
  `FeatureTags` still turns features on (#253).
- The `cmap` table of format 13, which maps each range of code points to one glyph, as last resort fonts such as Adobe
  Blank and Last Resort do. Such a font gave `.notdef` for every character (#252).
- **`WordBreakEnumerator` and `SentenceBreakEnumerator`.** They find the word and sentence boundaries of UAX #29 in a
  `ReadOnlySpan<char>`, with `foreach` and no allocation, as `LineBreakEnumerator` finds line breaks. Each gives a
  `WordSegment` or `SentenceSegment` with `Start` and `Length` in UTF-16 code units, so `text.Slice(Start, Length)` is
  the segment. The segments cover the text with no gap. `WordSegment.Kind` is a `WordBreakKind`: `Letter`, `Number`,
  `Kana`, `Ideographic` or `None`, which covers spaces and punctuation, as the ICU word rule status does, so a caller
  can skip what is not a word. The rules are those of Unicode 18.0.0, and `WordBreakTest.txt` and
  `SentenceBreakTest.txt` pass in full. The data is two new tries, which add 11.6 KB to each assembly of the package
  after compression. `UnicodeInfo.Version` does not change (#257).
- **`TextOptions.ColorPalette`.** It chooses the CPAL palette that colors the layers of a COLR version 0 glyph:
  `ColorPalette.Default` (palette 0), `Light` and `Dark` (the first palette that the CPAL version 1 type flags mark
  for that background), or `ColorPalette.FromIndex(n)`. An index past the last palette, and a `Light` or `Dark` that
  no palette satisfies, give palette 0. The color is chosen when the glyph is rendered, so the cached glyph metrics
  do not depend on the palette. `GlyphMetrics.GlyphColor` still holds the color of palette 0. COLR version 1 is not
  part of this change (#259, #261).
- **`FontMetrics.GetColorPalettes(culture)` and `GetColorPaletteEntryNames(culture)`.** They list the palettes of a
  font with their index, name, `ColorPaletteTypes` flags and colors, and the name of each palette entry, from the
  CPAL version 1 name IDs. Names resolve as the name table does for any culture. A font with no CPAL table gives
  empty lists. The palette count, flags and name IDs match HarfBuzz `hb_ot_color_palette_*`.
- **`FontMetrics.GetFeatures` and `OpenTypeFeature`.** `GetFeatures()` and `GetFeatures(CultureInfo?)` list the features
  of the GSUB and GPOS tables of a font, one entry for each tag, sorted by tag. `GetFeatures(ScriptClass script,
  Tag? language = null, CultureInfo? culture = null)` lists the optional features of the language system that the
  shapers choose for a script and a language, as `hb_ot_layout_language_get_feature_tags` does; the required feature is
  left out. Each `OpenTypeFeature` has `Tag`, `InGsub` and `InGpos`, and for the `ssXX` and `cvXX` features the names
  of their FeatureParams: `UiName`, and for `cvXX` `Tooltip`, `SampleText` and `ParameterLabels`. Names come from the
  `name` table: the record for the culture, else US English, else the first Windows record, else the first record. A
  FeatureParams table that is not within the font table, a name ID below 256, or a first label ID of 0 gives no names.
  The loader reads FeatureParams, which it dropped before (#256).
- **`TextMeasurer.Layout` and `LaidOutText`.** `Layout(text, options)` lays the text out once and returns a
  `LaidOutText`, the immutable result. Its properties give the measurements that the static methods of `TextMeasurer`
  give: `Advance`, `Size`, `Bounds`, `Lines` (as `GetLineMetrics`), `CharacterAdvances`, `CharacterSizes` and
  `CharacterBounds`, and `TextLength` gives the length of the text. Each is worked out on first use, so a caller pays
  only for what it reads. The result keeps its own copy of the text and of the options, so it does not change when the
  caller changes the `TextOptions` or `TextRun` objects afterward, and many threads can read it at once. It keeps the
  fonts of its text loaded. The static methods of `TextMeasurer` now call `Layout` and read one property. They run in the
  time they ran in before, within the noise of the benchmark, and allocate under 1% more (the copy of the options)
  (#262, #297; ADR 0003).
- **`TextRenderer.RenderText(LaidOutText)`, `TextRenderer.RenderTextTo(IGlyphRenderer, LaidOutText)` and
  `IGlyphRendererExtensions.Render(IGlyphRenderer, LaidOutText)`.** They draw a laid-out text without laying it out
  again, with the options that it was laid out with: its `Origin`, `Dpi`, `HintingMode` and `ColorFontSupport`. A caller
  that draws what it has measured pays for one layout instead of two (#297).
- **`LaidOutText.GetCaretPosition` and `CaretPosition`.** `GetCaretPosition(stringIndex, trailing)` gives the place of a
  text caret as a segment, `Start` to `End`, with the `LineIndex` of its line and `IsRightToLeft` for the direction of
  its grapheme. The segment spans the line box across a horizontal line, and runs across the column in a vertical one.
  The index is a UTF-16 index, and the caret stops at grapheme boundaries, so an index inside a grapheme moves back to
  its start, as in DirectWrite's `HitTestTextPosition`. The leading edge of a grapheme is the edge where reading begins,
  so it is the right edge in right-to-left text. At the boundary of two runs of different directions the position after
  one grapheme and the position before the next are two places, and the caller picks one. Inside a ligature a caret
  stops where the GDEF ligature carets of the font put it, and divides the advance evenly when the font has none. An
  index of `TextLength` is the trailing edge of the last grapheme, and an index outside the text throws
  `ArgumentOutOfRangeException`. For text that ends in a hard line break the index of `TextLength` is on the empty line
  after the break, where an editor types, at the start edge of its paragraph and with a `LineIndex` equal to the length
  of `Lines`. A character that the font deletes has no width and sits at the edge of the grapheme before it, and the
  hyphen that a break adds is no part of the letter before it (#299, part C of #262; ADR 0003).
- **`LaidOutText.HitTest` and `TextHit`.** `HitTest(point)` finds the grapheme nearest to a point, as DirectWrite's
  `HitTestPoint` does, and gives its UTF-16 `StringIndex`, `IsTrailing` for the half of the grapheme that the point is on,
  `IsInside` and the `LineIndex`. `StringIndex` and `IsTrailing` go straight into `GetCaretPosition`, and the caret is
  within half a grapheme of a point inside the text. The line is the one whose box holds the point across the line, or the
  nearest one, so a point above the first line or below the last picks that line. Along the line the point picks the
  grapheme whose box holds it, or the first or last grapheme in visual order, and a component of a ligature is hit on its
  own, with the caret positions of `GetCaretPosition` as its edges. `IsInside` is false when the point had to move to a
  line or a grapheme. A point past the end of a line that ends in a hard line break hits the break, before it. A point
  below the last line of text that ends in a hard line break is on the empty line after it, as `GetCaretPosition` places
  the caret there, and hits `TextLength` with a `LineIndex` equal to the length of `Lines`. A point past the end of a mixed
  direction line that ends in a hard break hits the break when it is past the end that the paragraph reads to, an infinite
  coordinate picks the nearest end of the text, and a coordinate that is not a number picks the start of the first line.
  White space that a soft line break leaves at the end of a line keeps its advance after the content of the line, so a
  point over it hits the space, the caret after it is past it, and a selection highlights it, while `LineMetrics.Extent`
  still counts the content alone. It works along columns in the vertical layout modes (#300, part D of #262; ADR 0003).
- **`LaidOutText.GetSelectionRectangles`.** `GetSelectionRectangles(stringIndex, length)` gives the rectangles that
  highlight a range of the text, as DirectWrite's `HitTestTextRange` does. Each rectangle spans the line box across a
  horizontal line, and the column across a vertical one, and covers the selected graphemes along the line. The selection
  splits at line breaks, and wherever the selected text is not contiguous on the screen, so a range that runs from Latin
  into a Hebrew word gives two rectangles on one line, and the letters between them are not highlighted. A grapheme inside
  a ligature takes its edges from the caret positions, so a range that covers half of a ligature covers half of its glyph.
  Each end of the range moves out to the boundary of its grapheme, so a grapheme that the range touches is selected
  whole. A line break has no width and adds no rectangle. A `length` of 0 gives an empty array, and a range outside the
  text throws `ArgumentOutOfRangeException`. The rectangles come back in the order of the first character that each
  covers (#301, part E of #262; ADR 0003).
- **The Arabic `stch` feature.** A glyph that `stch` substitutes, such as that of U+0891 PIASTRE MARK ABOVE or U+070F
  SYRIAC ABBREVIATION MARK, stretches over the glyphs after it, as in HarfBuzz. The glyphs that the font marks as fixed
  are placed once, and the glyphs that it marks as repeating are repeated to fill the width, in `TextShaper.Shape` and in
  layout (#276).
- **The `kern` table formats 1 and 3, and cross-stream kerning.** Format 1 (Apple's state table) and format 3 (class
  index) kern as in HarfBuzz 15.0.0, in OpenType and Apple `kern` tables alike. A cross-stream subtable moves the
  second glyph of a pair across the line, and the glyphs after it keep that offset, as in HarfBuzz. A font whose
  `kern` table has a cross-stream subtable gets no fallback mark placement (#334).

### Changed

- **A COLR version 1 glyph is one glyph of the type `GlyphType.ColrPaint`, and `TextOptions.ColorFontSupport` defaults to
  `MicrosoftColrFormat | ColrV1`.** A glyph that has a record in the `BaseGlyphList` of a COLR version 1 table had the
  outline of its base glyph, or its version 0 layers when it had them. It now has one `ColrPaint` glyph with the advance of
  the base glyph, so `TextMeasurer.TryMeasureCharacterBounds` gives one entry where it gave one entry for each version 0
  layer, and a `switch` over `GlyphType` in caller code gets a value to handle. A renderer that implements
  `IPaintGlyphRenderer` gets the paint graph. Any other renderer gets the version 0 layers of the glyph when the font gives
  it a version 0 record, as `ColrLayer` glyphs, and the outline of the glyph otherwise, as a `Standard` glyph. Set
  `ColorFontSupport` to `MicrosoftColrFormat` alone to ignore the version 1 records, as 1.0.x did. The bounds of a
  `ColrPaint` glyph are its clip box, or the box of what its paint graph draws when it has no clip box, so
  `TextMeasurer.MeasureBounds` and `TryMeasureCharacterBounds` give that box and not the box of the base glyph outline;
  the outline gives the bounds when the font gives none (#293, #294). The fallback draws the version 0 layers only when
  `ColorFontSupport` has `MicrosoftColrFormat`. Glyph 0 stays a `Fallback` glyph, so font fallback still looks for a
  character that the font lacks. A paint graph with no root paint that the library can read draws as the fallback does.
  The paints and clip boxes of a variable instance take their deltas, as the next entry says.
- **The paints and clip boxes of a COLR version 1 glyph in a variable font instance take the deltas of the instance.** The
  14 `Var` paint formats (and the `VarColorLine` stops of their gradients) and the clip boxes of format 2 add the deltas of
  the COLR `ItemVariationStore` at the normalized coordinates of the instance, through the `DeltaSetIndexMap` when the table
  has one. A `varIndexBase` of 0xFFFFFFFF means no deltas, and the default instance has none. The renderer gets the varied
  colors, gradient geometry, transforms and clip boxes, and the bounds that `TextMeasurer` and `BeginGlyph` give use the
  instance too: the clip box with its deltas, and for a glyph without one the varied outlines of its `PaintGlyph` clips with
  the varied transforms, so the fills, the clips and the bounds agree. A clip box with deltas grows to whole font units (the
  minimums round down and the maximums up), as HarfBuzz 15.0.0 gives it. A store that is missing or malformed leaves a table
  with no deltas. A map that is missing or malformed is ignored, and the variation indexes go to the store directly. Before, these paints drew at the default instance, and the clip boxes were not varied. Output changes
  only for a variable font with COLR version 1 deltas (#295).
- **`GlyphRendererParameters.Equals` and `GetHashCode` include `ColorPaletteIndex`.** Two keys that differ only in the
  palette are now unequal, which is the key of a cache of painted glyphs (#293).
- **`TextMeasurer.CountLines` counts blank lines.** It returns the number of lines of the layout, so it equals
  `GetLineMetrics(text, options).Length`. Before, it counted only the lines that hold a glyph, so `"a\n\nb"` gave 2 where
  the layout has 3 lines, and a text of only line breaks, such as `"\n\n"`, gave 0 where the layout has 2. A text whose
  characters lay out as nothing, such as a lone variation selector, now has 1 line, as `GetLineMetrics` gives it, and
  an empty text still has none (#287, #297).
- **A line that breaks after a soft hyphen (U+00AD) now ends with a hyphen.** Before, the soft hyphen was never drawn,
  as `faq.md` said. The hyphen is shaped with the script, direction, features and language of its word, so a
  right-to-left word takes it at its left end, and vertical text takes the vertical glyph. It counts toward the length
  of the line, so a line still fits `WrappingLength` with its hyphen, and a line that would not fit with it breaks at
  an earlier opportunity. `TextMeasurer` includes it: in `TryMeasureCharacterAdvances`, `TryMeasureCharacterSizes`
  and `TryMeasureCharacterBounds` the entry of that soft hyphen, which had no size, now gives the code point and the
  size of the hyphen, and keeps the `StringIndex` and `GraphemeIndex` of the soft hyphen. `TextRenderer` draws it with `GlyphRendererParameters.GlyphType` set to `GlyphType.Hyphen`, so a
  renderer that draws only `GlyphType.Standard` glyphs skips it until it handles the new value. A soft hyphen where
  no line breaks, or at the end of the text, still draws nothing. Set `TextOptions.Hyphens` to `Hyphens.None` for the
  layout of 1.0.x (#255).

- **`GlyphBounds` holds two more fields, `GraphemeIndex` and `StringIndex`.** `GlyphBounds` does not override `Equals`,
  so two values that differ only in their index are no longer equal. `ToString()` includes both indices. A value made
  with the shipped two-argument constructor, or `default(GlyphBounds)`, has indices of 0. The first glyph of a text has
  indices of 0 too, so a value made without an index cannot be told from the first glyph. The struct grows from 20 to 28 bytes. Existing callers compile and run unchanged (#254).
- A font with more than one `cmap` subtable reads them in the order that HarfBuzz picks its one subtable: (3,0), (3,10),
  (0,6), (0,4), (3,1), the other Unicode encodings, then Macintosh. A subtable at (3,10) or (0,6) is no longer behind a
  (3,1) subtable of the same font, so the format 13 subtable of a last resort font wins as it does in HarfBuzz. #284
  changes the library to read only that one subtable (#252).
- **A font reads one `cmap` subtable, as HarfBuzz does, with one difference.** The library picks the first subtable the
  font has in the order (3,0), (3,10), (0,6), (0,4), (3,1), (0,3), (0,2), (0,1), (0,0), (1,0), and reads no other. A
  character that subtable lacks gives `.notdef`, even when another subtable maps it, so font fallback goes on to the
  next font. For a (3,0) symbol subtable, a code point of U+0000 to U+00FF that the subtable lacks is looked up again at
  U+F000 plus the code point, so a symbol font that maps its characters in the Private Use Area shows ASCII text. For a
  Macintosh (1,0) subtable, the code point is converted to Mac Roman first, so é and € find their glyphs. Before, a
  character the first subtable lacked was looked up in the next one. The list of characters a font supports now holds
  only characters that map to a glyph. The difference from HarfBuzz: the library does not read subtable formats 2, 6,
  8 and 10, so a font whose preferred subtable has one of those formats gets a lower-ranked subtable where HarfBuzz
  reads the preferred one. Reading formats 6 and 10 is tracked in #279 (#284).
- **The CPAL type, palette label and entry label arrays are read, and checked against the table.** An array whose
  offset leaves the table is treated as absent. Color records that leave the table give every palette no color. An
  entry whose record a palette does not have takes the color of the same entry in palette 0, in `GetColorPalettes`
  and when rendering, so a hostile font cannot make the loader read or index past its data.
- **`TextJustification.InterCharacter` opens gaps only between grapheme clusters, and not between joined letters.**
  CSS Text 3 `text-justify` puts justification gaps there. A mark stays on its base, the glyphs of one grapheme cluster
  stay together, and the joined letters of a cursive script stay joined. Two letters next to each other in the text join
  when the Arabic shaper or the Universal shaper gives the first a form that joins the letter after it and the second a
  form that joins the letter before it, and the caller turns neither form off. A run that is shaped in reverse, such as
  Arabic under LRO, joins its letters in reverse, and the gaps follow the joins that it draws. A letter joins only the
  next letter, so a bracket, a ZWJ, or a Latin letter beside it in visual order still takes a gap. A lam-alef ligature
  takes a gap after it, and so does a mark that the ligature skips. A ZWJ or ZWNJ takes no padding, so a line that
  starts with one has no indent. Before, every glyph but ZWJ and ZWNJ took padding, so justified Arabic broke apart into
  separate letters and marks moved off their bases. A line whose letters all join has no gap to pad, so it stays
  shorter than `WrappingLength`; the layout does not insert kashida. The layout reads the forms that the shaper chooses,
  not the glyphs that the font draws: in a font with no lookup for a joining form, the letters draw apart but take no
  gap (#258, #263).
- A font's `rand` feature is on by default, as in HarfBuzz. It picks each alternate with the pseudo-random generator of
  HarfBuzz, which starts again for each run, so the same text gives the same glyphs. It took the first alternate, and
  only when the caller turned it on. A caller that turns `rand` on gets the first alternate, and a caller that turns it
  off keeps the default glyph (#282).
- A character whose Script_Extensions contain the script of the run stays in the run, in the shaper and in
  `TextItemizer`, as UAX #24 says and as HarfBuzz shapes such text. Tamil text with U+1133C GRANTHA SIGN NUKTA is one
  Tamil run, so its vowel signs reorder. A run whose first character with a script has Script_Extensions takes the
  script of the next character with a script when its Script_Extensions contain it. A character of Common or Inherited
  joins any run, as before (#323).

- **A font with no `glyf`, `CFF ` or `CFF2` table, or with no `name`, `post`, `hhea` or `hmtx` table, loads.**
  `FontCollection.Add` and `AddCollection` threw `InvalidFontFileException` for a font without outlines (since #136),
  and a font without a `name` table threw `InvalidFontTableException`. HarfBuzz shapes such fonts, and so does the
  library now: the font has no outlines, no names, a line height of 0 without `hhea`, and an advance of half an em for
  each glyph without `hmtx`. A font with a `true` header (Apple TrueType) is read by its tables. `SystemFonts` still
  leaves out each face without outlines, so font fallback does not pick a font that draws nothing, and in a `.ttc` it
  keeps the faces that have outlines. `FontProgram` and the subsetter still reject a font without outlines
  (#269, #271).
- **The default shaper applies automatic fractions around U+2044 FRACTION SLASH, and U+002F no longer starts a
  fraction.** As in HarfBuzz, digits before U+2044 take `numr`, digits after it take `dnom`, and the whole run takes
  `frac`, when the font has `frac`, or both `numr` and `dnom`, in GSUB or GPOS. Before, a solidus (U+002F) between digits started a
  fraction too. A `frac`, `numr` or `dnom` feature that the caller turns on applies to every glyph, as in HarfBuzz,
  where it applied only around a slash (#275).
- **A legacy Arabic symbol font maps Arabic text through its private use area.** As in HarfBuzz, the remap of a cmap
  (3,0) symbol subtable depends on the font page, the high byte of `fsSelection` in an OS/2 table of version 0. Page 0
  keeps the U+F000 remap of U+0000 to U+00FF, page 0xB2 maps through the Simplified Arabic encoding, page 0xB3 through
  the Traditional Arabic one, and any other page has no remap. Fonts whose subtable is not a symbol one are not affected
  (#272).
- **A GDEF table that fails a check of HarfBuzz is dropped as a whole.** Any subtable of GDEF that runs past the table,
  such as a ligature caret list, a caret value, a device table, a mark glyph set or the item variation store, makes the
  font shape as one without GDEF, as HarfBuzz 15.0.0 does. Before, only the damaged subtable was empty. GDEF version 1.4
  (minor version 4 and up) reads the 32-bit offsets of its subtables (#326).
- **A GSUB or GPOS table with a list, lookup or subtable that runs past the table is dropped as a whole**, as in
  HarfBuzz. The font threw `EndOfStreamException` while it loaded. A null class definition offset in a context, chained
  context or pair adjustment subtable is a class definition that puts every glyph in class 0, and an anchor of a format
  that is not known is at 0,0. A cursive attachment whose anchor runs past the table attaches nothing (#273).
- **The `kern` table is checked and applied as HarfBuzz does.** A `kern` table with a subtable whose header, length or
  data runs past the table is dropped as a whole. Before, the subtables before it kerned, and a pair count past the end
  threw `EndOfStreamException`. Each subtable splits its own value between the two glyphs of a pair, so two subtables
  of -1 move the glyphs as HarfBuzz does, and a subtable with the override bit adds its value like any other. A pair
  that includes glyph 0 is kerned (#334).
- **The cmap subtable is picked by its platform and encoding before its format.** As in HarfBuzz, a (0,3) subtable of
  format 2 or a (3,10) subtable of format 8, which the library does not read, hides a subtable of a lower rank, so the
  font maps no character. Before, the library skipped it and mapped through the lower subtable (#334).
- **GSUB and GPOS read Coverage and ClassDef formats 3 and 4, and a table of an unknown format is empty.** These are
  the 24-bit forms of formats 1 and 2, which HarfBuzz 15.0.0 reads. A null Coverage offset is an empty coverage. An
  anchor of a mark-to-base, mark-to-ligature or mark-to-mark lookup that runs past the table attaches nothing, and the
  table is kept, as in HarfBuzz. Before, these threw `InvalidFontFileException`, or dropped the table (#336).
- **GDEF reads Coverage and ClassDef formats 3 and 4.** Its glyph classes, mark attachment classes, ligature caret
  coverage and mark glyph sets of the 24-bit formats are read and checked against the table, as in HarfBuzz 15.0.0. A
  24-bit count that runs past the table drops all of GDEF, as for formats 1 and 2. Before, these tables were empty
  (#338).
- **A damaged cmap table is dropped as a whole, as in HarfBuzz 15.0.0.** When the header, an encoding record, or any
  subtable, of any rank, does not fit within the table, no character has a glyph. This includes a format 14 subtable
  whose records or UVS tables run past it. Before, the library dropped only a damaged format 6 or 10 subtable, threw
  while loading for other damage, or read past the table. As in HarfBuzz, formats 0 and 4 ignore their length fields, a
  record with a null offset is skipped, and a subtable of a format that the library does not read is checked only for
  its format (#341, #343).
- **Variation sequences are looked up after the shaper preprocesses the text, as in HarfBuzz.** Each character first
  gets its own glyph, and a base and its variation selector are then resolved through cmap format 14. A non-default
  mapping now applies when the base has no glyph of its own. The Hangul shaper takes a syllable apart by its own glyph
  before the lookup. U+E0100 to U+E01EF are treated as variation selectors in normalization, as in HarfBuzz. In a
  cluster with a variation selector, no character is decomposed and no two-part vowel sign is split, but marks are
  still sorted and composed up to the selector, as in HarfBuzz (#340).

### Fixed

- A `ColorFontSupport` that has `MicrosoftColrFormat` and another flag turned color off. `GetCachedGlyphMetrics` compared
  the value with `==`, so a second flag, such as the new `ColrV1`, would have drawn a COLR version 0 glyph as its outline.
  It tests the flag with `HasFlag` (#293).
- A font with a GDEF ligature caret list could fail to load with `EndOfStreamException`. The loader took the offset of each
  `LigGlyph` table from the start of the GDEF table, and the offset is from the start of the list, which is never at the
  start of the table. It read a caret count from other bytes of the table, and the font failed to load when that count ran
  past the end of the file. The list is now read when a caller asks for the carets of a ligature glyph, and an offset
  outside the table gives that glyph no carets (#298).
- A COLR version 0 base glyph record that names layer records past the end of the table has no layers. It threw
  `ArgumentOutOfRangeException` when the glyph was laid out. The records are found by binary search, as the COLR
  chapter requires them sorted by glyph ID. A font whose records are not sorted is sorted when the table loads (#292).
- A context or chained context lookup with a NULL rule set offset, or with a coverage index or class past its rule
  sets, matches nothing at that glyph, as in HarfBuzz. A NULL offset of format 1 was read as a rule set at the start
  of the subtable, and the others threw `NullReferenceException` or `IndexOutOfRangeException` (#252).
- A GSUB or GPOS script list that names a script twice keeps the first record of the script. It threw
  `ArgumentException`, so the font did not shape. HarfBuzz shapes such a font too, but binary-searches the list, so it
  picks the first of two records and another one of a longer list. The library does not copy that (#252).
- Shaping Malayalam ya, virama, ra and the e vowel sign threw `ArgumentOutOfRangeException`. When a pre-base form did not
  form, the final reorder read the glyph after the end of the syllable. It now stops at the end of the syllable, as in
  HarfBuzz (#281).
- Kannada ra, virama and ZWJ is shaped as ra, ZWJ and virama, as in HarfBuzz, for compatibility with legacy Kannada text
  (#282).
- The Universal Shaping Engine moves a repha towards the end of its syllable, before the first post-base glyph or halant,
  as in HarfBuzz. It moved the repha to just after the first base, so Sinhala ra, virama, ZWJ, ya and some Brahmi
  ligatures came out in the wrong order (#282).
- Justified lines aligned by their end, or centered, ran past the wrapping length. Justification widened the glyphs but
  not the line, and alignment used the line's width before justification. That covered right-to-left text with
  `TextAlignment.Start`, left-to-right text with `End`, and all text with `Center`. The line's width, and the extent in
  its `LineMetrics`, are now the justified width (#288).
- Laying out a long line took time that grew with the square of its length, because line breaking searched the glyphs
  for each code point. A line of 64k characters took several seconds. Each glyph is now found by an index of the glyphs
  by offset (#286).
- A font whose GDEF glyph class definition, attachment point list, mark attachment class definition or mark glyph sets
  have an offset or a count past the end of the table loads. It threw `EndOfStreamException`, or read the bytes of
  another table, and the font failed to load. The font shapes as one without GDEF, as the Changed entry for #326 says. A class
  definition or a coverage of a format that is not known is empty, as in HarfBuzz (#309).
- A COLR version 1 glyph that has no clip box and fills outside any clip paints nothing, as in HarfBuzz. The fill had no
  bounds (#310).
- A COLR version 1 clip box whose minimum is past its maximum clips everything, and the bounds of the glyph are the box as
  the font gives it, as in HarfBuzz. The bounds were a box of no area at the pen origin (#318).
- A hit test reported a point far above or below the text as inside the first or last line when the text was at a large
  origin, such as a y of 2e7, where a float steps by more than 1 (#318).
- A default ignorable character, such as U+FEFF, that the shaper removes merges its cluster into the glyphs before it,
  or into the next glyph when it is first, as in HarfBuzz. Its cluster was lost (#282).
- A cursive attachment applies at the glyph that enters and attaches it to the glyph before it, as in HarfBuzz. A context
  lookup that applied a cursive lookup to the second glyph of a pair did not attach the pair (#282).
- Myanmar reverses a sequence of left matras, as in HarfBuzz, so the e vowel sign and U+1084 come out in HarfBuzz's
  order. A visarga followed by a tone mark is one syllable, and no dotted circle is inserted (#282).
- `FontCollection.Get` and `TryGet` find a family by the legacy family name (name ID 1) of its faces again, such as
  `Calibri Light` or `Arial Narrow`, which documents store. Since #123 they matched the typographic family name only.
  The family that a legacy name finds has the faces that carry that name, and is named by it. A typographic family
  name wins when a name is both, and `Families` lists the typographic families only (#322).
- A font whose GDEF table has the minor version 1, or a minor version above 3, loads. It threw
  `InvalidFontFileException`. A GDEF table whose major version is not 1, or that is too short for the header of its
  version, is not read, and the font shapes as one without GDEF, as in HarfBuzz. A major version 2 table was read as
  version 1.2 (#324).
- When the Thai sara am is split and its nikhahit moves before the marks, the clusters it passes merge, as in HarfBuzz
  (#270).
- A mark after the second glyph of a multiple substitution attaches to the ligature before it, as in HarfBuzz. A mark
  to ligature lookup accepts a glyph that a multiple substitution made only when it is the first of its sequence or the
  subtable covers it. An Arabic mark after such a glyph was left unpositioned (#277).
- A mark takes the offset of its base across the line when it attaches, and only the offset along the line later, as
  in HarfBuzz. A base that moved across the line after its mark attached, such as a Khmer coeng ligature, moved the mark
  with it (#278).
- Feature variations of GSUB and GPOS minor version 1 read their lookup variation records, so a custom axis picks the
  alternates that HarfBuzz picks (#274).
- The cmap formats 6 and 10 are read. A font with only such a subtable had no glyphs mapped (#279).
- The `kern` table format 2 (class kerning) is read, and so is the Apple `kern` header. Each subtable is found by its
  length (#280).
- A ZWJ emoji sequence with U+FE0F forms its ligature, as in HarfBuzz. The lookup of a variation sequence paired a
  character with the one two places after it, and after a match it dropped every later character of the grapheme
  (#331).
- The Arabic fallback forms the private use area ligatures of HarfBuzz, such as U+F201 for lam lam heh in a legacy
  Traditional Arabic font. Its ligatures now come from the tables of HarfBuzz 15.0.0, in HarfBuzz's order (#333).
- The Hangul, Indic, Khmer and universal shapers apply automatic fractions around U+2044, as HarfBuzz does for every
  shaper (#335).
- A character and a variation selector that the cmap format 14 subtable does not list for it keep the selector as a
  hidden glyph of zero advance, as in HarfBuzz. Before, the selector was dropped. The last character of each default
  range now matches, and a default range is checked before the non-default mappings, so a character in both gets its
  default glyph (#337).
- A cmap format 14 subtable with a duplicated selector record or mapping no longer throws while the font loads. Its
  records are binary-searched as HarfBuzz searches them (#341).
- A cmap format 4 segment that uses `idRangeOffset` now adds its `idDelta` to the glyph from the glyph ID array, as the
  OpenType spec and HarfBuzz do. Before, a font whose segments used both mapped characters to the wrong glyphs. A glyph
  array entry of 0, or a glyph that is 0 after the delta, now means the character is not mapped. The segment is found by
  the same binary search as in HarfBuzz, so a font with unsorted or overlapping segments maps each character as
  HarfBuzz does (#344).

## [1.0.1] - 2026-12-10

### Added

- **`TextItemizer.Itemize(..., string? language)`.** Two overloads take the BCP 47 language of the text. Han, Hiragana
  and Katakana form one run in Japanese text, as the shaper has done since #204: when the primary subtag is `ja`, or
  when no language is given and the paragraph has kana. A run that contains Han reports the script `Han`, so a caller
  that shapes each run with its script gets a Japanese font's `kern` or `calt` between a kanji and a kana. Chinese text
  and other languages itemize as before. The shaper and the itemizer share the rule (#248).
- **`BidiParagraph.IsRemovedByX9(index)`.** It says whether rule X9 of UAX #9 removes the character at an index from the
  ordering: the embedding and override controls LRE, RLE, LRO, RLO and PDF, and every character of class BN, U+200C
  and U+200D included. `Levels` gives a level for each of these characters, as before. A caller that checks the
  results against `BidiTest.txt` or `BidiCharacterTest.txt`, which mark these characters `x`, no longer has to apply
  rule X9 itself (#215).
- **`BidiParagraph.GetTextDirection(text)`.** It gives the direction of the first strong character of the whole text,
  past each paragraph separator, as rule HL1 allows. `ResolveAll(text, GetTextDirection(text))` resolves every
  paragraph of one line of text at one level, so a line break inside a line no longer splits it into two directions
  (#218).

### Changed

- **Upright right-to-left text in a vertical line reads top to bottom.** In `VerticalLeftRight` and `VerticalRightLeft`,
  Hebrew and Arabic go down the column in logical order and shape as a HarfBuzz top-to-bottom buffer, as CSS
  `text-orientation: upright` treats upright text as strong left to right. `TextOptions.TextDirection` has no effect
  there, brackets are not mirrored, and `TextAlignment.Start` is the top of the column. In `VerticalMixedLeftRight`, an
  upright run inside right-to-left text keeps its logical order, and sideways runs are unchanged. Arabic and Syriac in
  upright text take the default shaper, as in HarfBuzz, so their letters do not join. Before, such a run went from the
  bottom of the column to its top (#226).
- **Han, Hiragana and Katakana are one shaping run in Japanese text.** A Japanese font's `kern` or `calt` between a
  kanji and a kana applies again, as before #194. Text is Japanese when its language is Japanese, or when it has no
  language and its paragraph has kana. A run with Han takes the OpenType script `hani`. Chinese text keeps its runs.
  Browsers split a kanji from a kana, so this goes further than they do. `TextItemizer` is unchanged (#204, #248).
- **An upright glyph in vertical text puts half its advance width on the middle of the column.** The layout centred
  the box of the glyph in the column instead. HarfBuzz uses half the advance width, so a glyph whose ink is not
  centred in its advance, such as U+3001, now sits where the font designer put it: in the upper right of the em for
  U+3001. `GlyphMetrics` holds this vertical origin once, and mark attachment uses the same one (#222).
- **`PinataLabs.Typography.Unicode.dll` is under a quarter of the size.** The assembly stores its 13 Unicode
  property tries, the Indic, Universal and Khmer shaping state machines, the Adobe Glyph List, the PDF standard
  encodings and the canonical decompositions and compositions compressed with deflate, and decompresses each one the
  first time it is used. On net10.0 the assembly is 226 KB, down from 1,001 KB. The first Unicode property lookup in
  a process takes about 4 ms more, most of it to start zlib. The data is the same as before.
- **`new CodePoint(char)` accepts a lone surrogate.** It threw `ArgumentOutOfRangeException` for U+D800..U+DFFF, but
  `new CodePoint(int)` and `new CodePoint(uint)` accepted the same value. All three now accept it. A lone surrogate has
  the Unicode default properties: line break class `SG`, bidi class `L`, script `Unknown` and general category
  `Surrogate` (#214).
- **A fallback font replaces a whole grapheme cluster.** When a grapheme cluster has a missing glyph, it takes the
  first fallback font that has a glyph for each of its characters, as HarfBuzz does when its caller picks one font for
  each grapheme cluster. So U+2764 U+FE0F U+200D U+1F525 forms the emoji font's ligature, a Devanagari conjunct no
  longer splits across two fonts, and a mark after a missing base takes the base's font. When no fallback font has
  every character of the cluster, each missing character takes the first fallback font that has it, as before (#216).

### Fixed

- A COLR v0 color glyph advances by its own advance, and stands on its own vertical origin, as in HarfBuzz. It took the
  widest advance of its layers, and each layer had its own vertical origin, so a color glyph whose layers are wider
  than it moved the text after it and its marks. The `RightSideBearing` and `BottomSideBearing` of a layer's
  `GlyphMetrics` are now measured against the advance of the glyph (#247).
- A font whose context lookups name each other many times shapes in bounded time. Each nested lookup takes one
  operation from the budget of the run, `max(4096 × length, 65536)` as in HarfBuzz 15.0.0. When the budget is spent,
  the run fails as it does past the nesting limit, and no later GSUB or GPOS lookup applies to it. Before, a chain of
  context lookups that each named the next one twice stayed under the nesting limit and ran for an unbounded time. The
  budget the library had for the top-level lookup loops, which HarfBuzz does not have, is removed (#209).
- A run against the direction of its script shapes in the native direction, as in HarfBuzz 15.0.0, whose
  `hb_ensure_native_direction` reverses the grapheme clusters of such a run before GSUB and GPOS. Examples are Latin forced
  right to left with RLO, or Hebrew points after a Latin base, which take the direction of the base. Lookups now match
  the glyphs HarfBuzz matches, and the layout gives the glyphs in HarfBuzz's order. Each glyph keeps the script of its run
  when the normalizer sorts the marks, so a mark of the Inherited script stays in the run (#246).
- A lookup applies again at the glyph where HarfBuzz goes on after it: past the input of a context or chain context
  lookup, at the second glyph of a pair (past it when the second value record has a format), and after the glyphs that
  a multiple substitution put in. The loop stepped one glyph, so a context rule matched again inside its own input, and a
  multiple substitution could run on its own output until the length limit (#206).
- GPOS and the `kern` table move every layer of a COLR v0 color glyph. They matched the metrics by glyph id, and a
  color glyph's metrics are its layers, so kerning and mark attachment never reached it (#199).
- A ligature id is kept in three bits and a mark's ligature component in four, as in HarfBuzz. An eighth ligature, or
  a mark on component 16 or higher, now attaches as in HarfBuzz (#199).
- A combining mark of another script than its base is a script run of its own in normalization too, as in a caller of
  HarfBuzz that itemizes text by script. The normalizer kept it with its base, composed across it and sorted it with the
  marks of the base (#212).
- A GPOS value record adds only the advance along the line to a glyph, as in HarfBuzz. It also added the other
  advance, which moved the marks on the glyph (#242).
- In vertical text a cursive offset allows for the vertical origin of each glyph, so a chain of glyphs with different
  origins no longer drifts (#237).
- A long run of marks on one base shapes in time linear in its length. Each mark searched back past every mark
  before it for its base, and added up the advances between them one glyph at a time. 16000 U+0951 after U+0915 took
  9.4 s and takes 0.27 s, and 16000 U+0301 after `a` in Open Sans took 12.7 s and takes 0.13 s (#238).
- Finding the syllables of Indic, Khmer and USE text is linear in its length again. The longest-match scan of #240
  read a long run of joiners again after each short match, so U+0915 and 64000 ZWJ took 5.8 s. It takes 1.2 s, with
  the same syllables.
- In vertical mixed text, a glyph in an upright cluster is positioned as upright everywhere: `vert` and `vrt2`, its
  starting advance, cursive attachment and the legacy `kern` table. A mark or other glyph that is sideways by its own
  code point was treated as horizontal there, unlike the layout and HarfBuzz (#233).
- A cursive attachment chain in vertical text runs down the column. It ran up the column (#233).
- The Indic syllable grammar matches HarfBuzz 15.0.0. A syllable modifier such as U+00B2 is a cluster of its own with
  no dotted circle, U+1CF5, U+1CF6, U+0CF1 and U+0CF2 start a consonant syllable, and the forced rakar sequence ZWJ
  virama ZWJ ra after a vowel sign is a broken cluster. U+09FC, U+0C80 and U+0D04 are placeholders, U+0A51 is a
  below-base vowel sign and U+0AFB and U+0B55 are nuktas. Characters outside the Indic blocks that HarfBuzz reads
  are not Indic. The syllable scan starts the next syllable right after the longest match, as HarfBuzz does, so no
  character falls between two syllables (#234).
- A Devanagari or other Indic syllable with more than four dependent signs, three joiners before a sign, three
  cantillation marks or four consonants joined by virama stays one cluster, as in HarfBuzz. The syllable grammar
  limited each of these, so the rest of the syllable became a broken cluster with an inserted dotted circle (#231).
- A font without a `vmtx` table centres each upright glyph between the ascender and the descender of the font, as
  HarfBuzz does. The vertical origin was at the ascender (#227).
- A variable font with a `VVAR` vertical origin map moves the `VORG` origin of each glyph by its delta (#227).
- In vertical mixed text, a mark kept from the text font on a base that a fallback font draws takes the orientation of
  that base, and a mark of a font without GPOS on an upright base sits as in `VerticalLeftRight`. A mark took the
  orientation of its own code point, so it was turned sideways or moved back by its advance (#228).
- A CFF or CFF2 font with a `VORG` table takes the vertical origin of each glyph from it, as HarfBuzz does. The origin
  came from the `vmtx` top side bearing and the top of the outline, so glyphs and marks in vertical text could sit off
  from where HarfBuzz puts them (#223).
- In vertical mixed text, a combining mark on an upright base is upright too. The layout took the orientation of the
  mark from its own code point and turned it sideways, while shaping gives the whole cluster the orientation of its
  first glyph.
- A fallback font no longer draws a letter twice when a ligature of the text font took the start of a grapheme cluster
  that starts a HarfBuzz cluster at U+200C ZERO WIDTH NON-JOINER (#225).
- Marks attached by a GPOS mark-to-base, mark-to-ligature or mark-to-mark lookup in vertical text are placed as
  HarfBuzz places them. The advance height of the glyphs between the mark and its base moved the mark up instead of
  down, one em off when the base is one em high. In an upright run, the mark also did not move by the difference
  between its vertical origin and the base's (#217).
- `BidiParagraph.Resolve` and `ResolveAll` no longer throw `NullReferenceException` for empty text in a Debug build
  (#211).

## [1.0.0] - 2026-12-08

### Added

- **`GlyphNameEncodings`, the PDF standard encodings in `PinataLabs.Typography.Unicode`.** `GetGlyphName(encoding,
  code)` gives the glyph name that a character code selects in a `SimpleFontEncoding`: `Standard`, `WinAnsi`,
  `MacRoman` and `MacExpert` of ISO 32000-1 Annex D, and the built-in encodings of `Symbol` and `ZapfDingbats`.
  `TryGetCode(encoding, glyphName, out code)` is the other way, and gives the lowest code when more than one has the
  name. The tables follow the notes of Annex D: in `WinAnsi` every unused code above 0x20 is `bullet` and 0xA0 and
  0xAD are `space` and `hyphen`, and in `MacRoman` 0xCA is `space`. `MacRoman` also keeps the 15 symbols of Mac OS
  Roman that Annex D leaves out, such as `notequal`, because PDF readers resolve them. Every name has text in
  `AdobeGlyphList`, except the ZapfDingbats names (`a1` and so on), which `TryGetZapfDingbatsUnicode` reads. (#158)
- **`AdobeGlyphList`, the Adobe Glyph List in `PinataLabs.Typography.Unicode`.** `TryGetUnicode(glyphName, out text)`
  maps a glyph name to text as the Adobe Glyph List Specification says: the part after the first period is dropped,
  the name is split at underscores into components, and each component is a name of the list (4,281 names, several of
  them with more than one code point), `uni` and groups of four uppercase hexadecimal digits, or `u` and four to six
  digits. Lowercase digits and surrogates do not map. It returns `false` when a component has no text, where the
  specification maps it to the empty string, so that a caller can fall back to another source.
  `TryGetZapfDingbatsUnicode` also reads the ITC Zapf Dingbats list of `a1` to `a206`. `GetGlyphName(codePoint)` is
  the other way, for writing `/Differences`: the name that the Adobe Glyph List for New Fonts (aglfn.txt) gives the
  code point, else `uniXXXX`, `uXXXXX` or `uXXXXXX`. The lists are generated by `tests/tools/generate_glyph_names.py`
  into sorted tables, with no dictionary built at start-up. (#158)
- **Line breaking is public.** `LineBreakEnumerator` and `LineBreak` of `PinataLabs.Typography.Unicode` were internal, and
  are now public: `new LineBreakEnumerator(text)` gives each break opportunity of UAX #14 in order as a `LineBreak`, with
  `Required` set for a mandatory break. The positions are indexes of code points, as `TextLayout` reads them. The new
  `LineBreakTailoring` flags change the class of the characters they name, and of no others. `SouthEastAsianAsIdeographs`
  treats the letters of class SA (Thai, Lao, Khmer, Myanmar) as ideographs, so a break is allowed between them, and the SA
  marks stay combining marks. A Thai or Lao vowel that follows its consonant (U+0E30, U+0E32, U+0E33, U+0E45, U+0EB0,
  U+0EB2, U+0EB3, U+0EBD) is a combining mark too, and no break follows a Thai or Lao vowel that is written before its
  consonant (U+0E40 to U+0E44, U+0EC0 to U+0EC4), so a syllable is not broken inside. `HangulAsAlphabetic` treats Hangul
  syllables, conjoining jamo and compatibility jamo (U+3131 to U+318E, U+FFA0 to U+FFDC) as letters, so Korean breaks at its
  spaces. `LineBreakTailoring.None`, the default, is the algorithm as published, which passes `LineBreakTest.txt`.
  `LineBreakAlgorithm.IsBreakAllowedBetween(before, after, tailoring)` answers whether a line may break where `before`
  ends and `after` begins, for a layout engine that holds text in runs. It runs the enumerator over the two spans as one
  text, so every rule that reaches across the boundary applies, and it gives the answer of the enumerator at that
  position for every boundary of every case of `LineBreakTest.txt`. A window of 32 code units each side is enough unless
  a row of spaces, digits, marks or regional indicators longer than that runs across the boundary. (#153)
- **The `PinataLabs.Typography.Unicode` package.** The Unicode algorithms and character properties that were in the
  `PinataLabs.Typography.Unicode` namespace of `PinataLabs.Typography` are now a package of their own, with no font code,
  for the same target frameworks. A caller that needs character properties, code point and grapheme enumeration and no
  fonts can depend on it alone. Its bidi, line-break and script algorithms also back the layout of
  `PinataLabs.Typography`. The namespace is the same, so source code needs no change.
  `UnicodeInfo.Version` is the new public member: it reports the Unicode version of the property data, which is
  18.0.0. The generator reads it from the rule files and fails when their headers name different versions. `UnicodeData.txt` has no header, so the generator cannot check that file. (#151)
- **Font descriptor metrics and embedding permissions.** `FontMetrics.DescriptorMetrics` gives the values that a PDF
  `/FontDescriptor` is written from, in design units: `Ascent`, `Descent`, `CapHeight`, `XHeight`, `ItalicAngle`,
  `BoundingBox` and `Flags`. Each value has a `MetricSource` that names the table field that gave it, or the fallback:
  `Os2TypoAscender`, `Os2WinAscent`, `HheaAscender`, `HeadYMax`, `Os2CapHeight`, `CapitalHBounds`, `FallbackAscent` and
  so on. `FontDescriptorFlags` has the bit positions of ISO 32000-1, Table 123, and holds what the tables state: fixed
  pitch, serif, script, italic, and symbolic or non-symbolic from a (3, 0) `cmap` subtable. The library never sets all
  caps, small caps or force bold. `FontMetrics.EmbeddingPermissions` gives the `OS/2` `fsType` as a
  `FontEmbeddingUsage` (installable, restricted, preview and print, editable; the least restrictive bit set applies),
  `NoSubsetting` (bit 8) and `BitmapEmbeddingOnly` (bit 9), and `IsStated` is `false` for a font with no `OS/2` table.
  The ascent and descent follow the rules of `HorizontalMetrics`, and the order of every value is in
  `docs/specs/003-font-descriptor.md`. The values of the 208 faces of the test fonts match fontTools. (#157)
- **The bidi algorithm is public.** `BidiParagraph.Resolve(text, direction)` resolves a paragraph of UTF-16 text left to
  right, right to left or from its first strong character (rules P2 and P3). `BidiParagraph.ResolveAll(text,
  direction)` splits text into paragraphs after each paragraph separator (rule P1: LF, CR, CR LF as one, U+0085,
  U+2029 and U+001C to U+001E) and resolves each on its own, with its own level under `Auto`. `Resolve` throws
  `ArgumentException` for text of more than one paragraph; a separator at its end is part of the paragraph. `Start`
  and `Length` give the code units of a paragraph in the text, and `ParagraphLevel` and `Levels` the embedding level of
  the paragraph and of each of its code units. `GetVisualRuns(lineStart, lineLength)` applies rule L1 to
  one line of the paragraph and returns its `BidiLevelRun` values (`Start`, `Length`, `Level`, `IsRightToLeft`) in visual order (rule
  L2), so a caller that breaks the lines applies L1 where its lines end. U+200C and U+200D stay in a run, because they
  decide how the letters on either side join. A joiner is in the run of the character before it, unless the level
  changes at the joiner and the character after it joins to the one before it (Arabic joining type R, D or C): then it
  is in the run after it, so `a ZWJ ب` gives the Arabic run its joiner. A joiner at the start of a line, or after a
  removed character that is not a joiner, goes with the run after it, and one with no letter after it is a run of its
  own. Runs never overlap. Every other character that rule X9 removes is in no run and ends the run before it. A line
  that starts or ends between the two code units of a surrogate pair throws `ArgumentOutOfRangeException`. `Levels`
  and `GetVisualRuns` give a removed character the level of the character before it after rule L1, as `TextLayout`
  does. `TextLayout` runs the same engine. The API passes all of `BidiTest.txt` and `BidiCharacterTest.txt` of
  Unicode 18.0.0, levels and visual order. (#152, #189)
- **`CodePoint.GetScriptClass` is public.** It gives the Script property of `Scripts.txt` for a code point, and
  `Unknown` for a code point that no script owns. A test compares it with `Scripts.txt` of Unicode 18.0.0 for every
  code point. Script_Extensions is not read. (#154)
- **`ScriptClassExtensions.GetIso15924Code`.** It gives the four-letter ISO 15924 code of a `ScriptClass`, such as
  `Latn`, `Arab`, `Hebr`, `Zyyy` for Common, `Zinh` for Inherited and `Zzzz` for Unknown. The generator reads the codes
  from the `sc` lines of `PropertyValueAliases.txt`, so they follow the Unicode version of the data. (#154)
- **`OpenTypeScriptTags.GetTags`.** It gives the OpenType script tags that the library searches a font for, for a
  `ScriptClass`, in the order it tries them: `dev3`, `dev2` and `deva` for Devanagari. These are the tags of HarfBuzz
  15.0.0, which the library already used internally. (#154)
- **`TextItemizer` cuts text into runs of one script and one direction.** `Itemize(text, direction)` gives the
  `ItemizedRun` values (`Start`, `Length`, `Script`, `Level`, `IsRightToLeft`) of each paragraph of a text in visual
  order, each paragraph as one line and the paragraphs in the order of the text, and
  `Itemize(paragraph, lineStart, lineLength)` those of one line of a `BidiParagraph`. Each run of the bidi algorithm is
  cut at every change of script. Common and Inherited characters, and characters that no script owns (Unknown, such as
  a private-use icon), take the script of the text before them, or of the first letter after them when nothing comes
  before. This differs from the PdfPinata itemizer, which makes a run of its own of each such character and so cuts
  a word at an icon; text that has only Unknown characters is one Unknown run. A closing paired bracket takes the script of its opening bracket,
  so `a (б) c` is Latin, Cyrillic and Latin. A script run that sits in a right to left bidi run is drawn in that
  direction, so the piece written first comes last. Script_Extensions is not read. (#154, #189)
- **Font subsetter for CFF fonts.** `FontSubsetter.Subset(font, glyphIds, options)` cuts an OpenType font with a `CFF ` table,
  or a bare CFF font as a PDF embeds it in `/FontFile3`, down to the glyphs that a document uses, and keeps every glyph at its
  glyph ID, as a PDF with `/CIDToGIDMap /Identity` needs. A kept glyph keeps its charstring byte for byte, and so its outline and
  its advance. A dropped glyph stays in the font as a lone `endchar`. Glyph 0 is always kept. The subset also keeps what the
  glyphs need: the base and the accent of a `seac` glyph, and the global and the local subroutines that the kept charstrings
  call, in the Font DICT of each glyph. The subsetter finds them by running each kept glyph with the engine that draws it,
  so the subroutine bias, the nesting limit of 10 and the arithmetic ahead of a `callsubr` are the engine's. A subroutine
  that no kept glyph calls keeps its place in its INDEX with a lone `return` for a body, so no charstring and no bias changes.
  The table is laid out again from the Top DICT, with each offset in a DICT in 5 bytes, so the offsets resolve in one
  pass. The charset, the encoding, the FDSelect and the String INDEX stay as they were, so glyph names, SIDs and CIDs stay.
  An sfnt file keeps `FontSubsetOptions.DefaultTables`, which are the tables that a PDF reader and PDF/A validators read, with
  the checksum of each table and the `head` adjustment set again, and `FontSubsetOptions.Tables` chooses other tables.
  `FontSubsetOptions.ProgramOptions` applies the `MaxRetainedBytes` of `FontProgramOptions` to the subsetter, which counts what
  `FontProgram.RetainedByteCount` counts and the array that it returns, and throws `FontProgramTooLargeException` before
  an allocation that would pass it. The input can be untrusted: malformed data, and a kept glyph whose charstring is
  malformed, throw `InvalidFontFileException`, and nothing else. A glyph ID that the font does not have throws
  `ArgumentOutOfRangeException`. A subset keeps one INDEX entry for each glyph and each subroutine, and `cmap`, `hmtx` and `name`
  as they were. The subsets of the CFF test fonts, one of them CID-keyed with 257 Font DICTs and one with 24,869 glyphs,
  load with `FontProgram`, and every kept glyph draws as it did. A TrueType font throws `InvalidFontFileException` for now. (#155)
- **Font subsetter.** `FontSubsetter.Subset(font, glyphIds, options)` cuts a font program down to the glyphs that a document
  uses, and keeps every glyph at its glyph ID, as a PDF with `/CIDToGIDMap /Identity` needs. It reads an OpenType font with
  a `CFF ` table, a bare CFF font as a PDF embeds it in `/FontFile3`, and a TrueType font with `glyf` and `loca`. A kept glyph keeps
  its data byte for byte, and so its outline and its advance. A dropped glyph stays in the font and is empty: a lone `endchar` in CFF,
  and no data in `glyf`, so two equal offsets in `loca`. Glyph 0 is always kept. The subset also keeps what the glyphs need: the base
  and the accent of a CFF `seac` glyph, the components of a composite TrueType glyph at any depth, with a cycle of composites ended
  by the glyphs that are already kept, and the global and the local subroutines that the kept CFF charstrings call, in the Font DICT
  of each glyph. The subsetter finds the subroutines by running each kept glyph with the engine that draws it, so the subroutine
  bias, the nesting limit of 10 and the arithmetic ahead of a `callsubr` are the engine's. A subroutine that no kept glyph calls
  keeps its place in its INDEX with a lone `return` for a body, so no charstring and no bias changes. A CFF table is laid out again
  from the Top DICT, with each offset in a DICT in 5 bytes, so the offsets resolve in one pass. Font DICTs that name the same Private
  DICT or the same local Subrs INDEX share one copy of it, so a font of 256 Font DICTs does not grow 256 times. Its charset, encoding,
  FDSelect and String INDEX stay as they were, so glyph names, SIDs and CIDs stay. A TrueType font keeps the format of its `loca`, and each kept
  glyph starts on a 2-byte boundary for short offsets and a 4-byte boundary for long ones. Kept glyphs whose `loca` entries share
  the bytes of `glyf` cannot share them in a subset, so a font whose kept glyphs need more bytes than `glyf` has throws
  `InvalidFontFileException`, and so does a CFF font whose distinct Private DICTs and local Subrs INDEXes are longer together than
  the table, because their windows overlap. An sfnt file keeps `FontSubsetOptions.DefaultTables`, which are the tables that a PDF reader and PDF/A
  validators read, with the outline tables of its own format only, the checksum of each table and the `head` adjustment set again,
  and `FontSubsetOptions.Tables` chooses other tables. `FontSubsetOptions.ProgramOptions`
  applies the `MaxRetainedBytes` of `FontProgramOptions` to the subsetter, which counts what `FontProgram.RetainedByteCount`
  counts and the array that it returns, and throws `FontProgramTooLargeException` before an allocation that would pass it. The input
  can be untrusted: malformed data, and a kept glyph whose charstring or components are malformed, throw `InvalidFontFileException`,
  and nothing else. A glyph ID that the font does not have throws `ArgumentOutOfRangeException`. A subset keeps one entry in each
  INDEX or `loca` for each glyph and each subroutine, and `cmap`, `hmtx` and `name` as they were, which is most of what is left of a
  font of 24,869 glyphs. The subsets of the CFF and TrueType test fonts, among them CID-keyed fonts with 257 Font DICTs and with 24,869
  glyphs, and TrueType fonts with composites, load with `FontProgram` and with fontTools, and every kept glyph draws as it did. (#155)
- **`TextShaper.Shape`.** `TextShaper.Shape(Font font, ReadOnlySpan<char> text, ShapingOptions? options = null)` shapes one
  run of text and returns its `ShapedGlyph[]` in visual order. It does not measure, render or break lines. Each glyph has its
  `GlyphId`, its `Cluster`, its `XAdvance`, and its `XOffset` and `YOffset`. The cluster is the UTF-16 index of the first
  character that the glyph stands for. The advance and the offsets are whole font design units, as HarfBuzz returns them:
  GPOS values are whole units, and the deltas of a variation instance round as HarfBuzz rounds them. Divide them by
  `Font.FontMetrics.UnitsPerEm` for a fraction of the em. `ShapingOptions` has the `Script`, the OpenType `Language` tag,
  the `Direction`, and the `Features` that a caller turns on or off with `ShapingFeature`. The call takes the steps that
  `TextRenderer` and `TextMeasurer` take for a text run, so both give the same glyphs.
  The clusters follow HarfBuzz at its default cluster level. A ligature is one glyph at the cluster of its first character, and the
  glyph after it is further by the characters of the ligature. A mark, a zero width joiner, an emoji modifier, a tag character,
  the second regional indicator of a pair, and an emoji after a joiner share the cluster of the character before them.
  A decomposition keeps the cluster of its character, and a reordering gives the glyphs it joins the lowest cluster among
  them, as HarfBuzz merges them. The glyphs of a run from right to left start with the last character, so its clusters fall.
  The glyph IDs, clusters, advances and offsets match HarfBuzz for runs of marks, and for words, in the Latin, Greek,
  Cyrillic, Hebrew, Arabic, Indic, Khmer, Myanmar, Balinese and Hangul faces of the tests, and for the variable test fonts at
  three weights. A feature that the caller turns off counts as absent, and a
  language looks up its own language system, as in HarfBuzz: this decides whether a Hebrew letter composes with its point,
  whether an Arabic font without joining forms falls back to the presentation forms, and whether the `kern` table applies.
  An advance or an offset is not limited to 16 bits, so a font of 16384 units to the em has advances above 32767 and
  offsets beyond it. `Direction` of `Auto` takes the direction of the script for a run with no strong character, a
  direction that is no `TextDirection` throws `ArgumentOutOfRangeException`, and `Features` cannot be `null`. (#156)
- **GPOS deltas of a variation instance.** The library reads the Item Variation Store of a GDEF 1.3 table, and the
  `VariationIndex` device tables that GPOS value records and format 3 anchors point to. A variation instance adds the
  delta of each one to the kerning, the placement and the mark anchors, so they follow the weight and the other axes.
  The sums round as HarfBuzz rounds them, with halves up: the delta of a value record rounds on its own, an anchor
  keeps its fractional coordinates until the mark anchor is taken from the base anchor, and a cursive chain rounds
  the anchor of each glyph for its advance and the difference of the anchors once for its offset. The face of a
  variable font and a font that does not vary have no delta, and the `Device` tables that hold deltas for sizes
  stay ignored. A GDEF store that is missing or malformed counts as absent. The mark anchors of `Teko-Variable.ttf` and
  the kerning and the mark anchors of `SourceSans3VF-Upright.otf` match HarfBuzz at the default instance, at masters
  and at weights between them, and so do the mark-to-mark, mark-to-ligature and cursive anchors and the value records of
  a test font that has a delta in each of them. Teko has no kerning. (#129)
- **GSUB and GPOS FeatureVariations.** An instance uses the feature tables of the first FeatureVariations record whose
  conditions hold for its coordinates, in place of those of the feature list. This covers `rvrn`, and the swap of the
  lookups of any other feature. The library reads the condition formats 1 to 5 of OpenType 1.9: an axis range, a
  value that the GDEF store varies, and AND, OR and NOT of conditions. A condition of another format never holds, and
  an axis that the font does not have is at its default. The face selects with its default coordinates, as HarfBuzz
  does. A FeatureVariations table whose header does not fit counts as absent, and the font keeps the feature tables of its
  feature list. A record whose condition set or feature tables do not fit never matches, and the other records stay.
  A table that shares or overlaps its subtables is read with a fixed amount of work. A variable font built with
  fontTools `addFeatureVariations`, with records on both sides of each boundary, shapes as HarfBuzz shapes it. (#131)
- **Variation axes and named instances.** The library reads the `fvar` and `avar` tables of a variable font.
  `FontMetrics.VariationAxes` lists the axes as `FontVariationAxis`: `Tag`, `MinValue`, `DefaultValue`, `MaxValue`,
  `IsHidden` and `Name(culture)`. `FontMetrics.NamedInstances` lists the instances that `fvar` names as
  `FontNamedInstance`: `Name(culture)` and `Variations`, which has one `FontVariation` for each axis. `FontMetrics.Variations`
  gives the axis values of a face or an instance. All three lists are empty for a static font. `FontVariation` is a tag
  and a value in the user coordinates of the axis. A malformed `fvar` table makes the font load as a static font, and a
  malformed `avar` table, or one for another number of axes, counts as absent. For an `avar` version 2 table the library
  reads the version 1 segment maps. The library normalises a coordinate as the Font Variations Overview says, and
  its F2Dot14 coordinates match fontTools `normalizeLocation` with `avar` for `Teko-Variable.ttf` and
  `SourceSans3VF-Upright.otf` at the minimum, at each named instance and at the maximum. (#125)
- **Variation instances.** The `Font` constructor and `FontFamily.CreateFont` take `params ReadOnlySpan<FontVariation>`
  after the style, and `Font.WithVariations(...)` gives a font of the same family, size and style with other
  variations. `Font.Variations` lists what was asked for. A font ignores a variation whose axis its face lacks, clamps a
  value to the range of the axis, and uses the last value of an axis that repeats. When the face is a variable font,
  the style sets `wght` and `wdth`, an italic or oblique request sets `ital` and `slnt` (an italic request on a font
  with `slnt` and no `ital` axis uses -14), and the size in points sets `opsz`. The explicit variations then win.
  `Font.FontMetrics` is the variation instance, which shares the tables of the face and has its own glyph caches.
  Two fonts whose coordinates normalise to the same F2Dot14 values share one `FontMetrics` while one of them is alive,
  and the instance is collected when both are gone. The face keeps a weak reference to each instance, so a caller that
  creates a font for every draw does not rebuild glyphs, and one that changes the weight every frame does not
  accumulate instances. `FontMetrics.Variations` of an instance gives the values of the request that made it.
  `CreateFont(12)` on Teko is the instance `wght` 400, and `FontStyle.Bold` is `wght` 700. (#125)
- **CFF2 variation instances.** A variation instance of a CFF2 font draws the outlines of its coordinates. A `blend`
  operator adds each delta, scaled by the scalar of its region, to its value, for the regions that the `vsindex` of the
  glyph names, and the bounds of a glyph come from the varied outline. The scalars of an instance are made once, when
  the instance is made. A face draws as before: the outlines, bounds and advances of all 2478 glyphs of
  `SourceSans3VF-Upright.otf` at its default instance match what the library drew before this change. The outlines and
  bounds of 38 glyphs, which blend in the charstring, blend in a subroutine, switch to `vsindex` 1 and do not blend,
  match fontTools `getGlyphSet(location=...)` at the default instance, Regular, Bold, `wght` 900 and two locations
  between them. (#126)
- **TrueType variation outlines.** A variation instance of a TrueType font that has a `gvar` table draws the varied
  outline. The new tuple variation store reader decodes the shared and private point numbers, the packed deltas and the
  intermediate regions of the tuples of a glyph. The deltas move the points of a simple glyph, with interpolation of the points
  that a tuple leaves out, and the offsets of the components of a composite glyph, and they move its four phantom points. A
  component that a composite places by points is placed by the varied points. The bounds of a glyph are those of its varied
  points. The outline moves left by the x of the first phantom point, so that the origin stays at 0, as it does in HarfBuzz and
  FreeType, and a hinted glyph moves by that point as hinting rounds it, unless the font has `HVAR`, as the entry on hinting says. A composite takes the four phantom points of its last
  component that has the USE_MY_METRICS flag, with the deltas of that component, and drops its own. An empty glyph keeps its
  bounds, so a glyph with no deltas keeps its bearings. The phantom points give the advances and side bearings that `HVAR` and
  `VVAR` do not give, as the entry on metrics says. For `Teko-Variable.ttf` at the default instance, the "SemiBold" named
  instance, the maximum and a user location, the outlines and the bounds match fontTools, and the advances of the phantom
  points match HarfBuzz. A glyph whose `gvar` data is malformed draws at the default instance, and so does a glyph that has
  such a component. A `gvar` table that is malformed, or has another number of axes than `fvar`, counts as absent. (#127)
- **Advances and global metrics of variation instances.** A variation instance adds the `HVAR` delta of a glyph to its
  advance width, and the `VVAR` delta to its advance height. When the table maps the left or top side bearing, the
  delta varies it too. A table with no advance mapping uses the glyph ID as its inner index and 0 as its outer
  index. `MVAR` varies the ascender, descender and line gap of `HorizontalMetrics` and `VerticalMetrics`, the subscript
  and superscript sizes and offsets, the strikeout size and position, and the underline position and thickness. `hasc`,
  `hdsc` and `hlgp` vary the `hhea` or typo value that the existing rules choose, as HarfBuzz does, and `hcla` and `hcld`
  vary the win values when the rules fall back to them. The rules look at the values of the font, not at the varied ones.
  A value is rounded once after its delta is added, with a half rounding up as fontTools `otRound` does, and stays in the
  range of its type. A table that is truncated, has another major version, or has a store or mapping that is malformed
  counts as absent, and nothing throws when a glyph is drawn. A font without `fvar` does not load the tables. The right
  side bearing and bottom side bearing mappings are not read, because those bearings follow from the advance, the other
  bearing and the size of the glyph. A CFF2 glyph keeps its origin where the default outline puts it, so without a left
  side bearing mapping its bearing is the left edge of its varied outline, and without a top side bearing mapping its
  bearing is the distance from the vertical origin of the default outline, which is its top plus the `vmtx` bearing, to
  the top of the varied outline. The win ascent and descent are added to their `MVAR` deltas as integers and clamped once,
  so a value above 32767 does not wrap. Advance widths of every glyph that `hmtx` lists match fontTools and HarfBuzz for
  `Teko-Variable.ttf` and `SourceSans3VF-Upright.otf` at the axis minimum, named instances, the axis maximum and between
  them. The global metrics, advance heights and bearings match them for built fonts that have every mapping and an `MVAR`
  record for every metric. (#128)
- **HVAR and VVAR win over the phantom points.** A TrueType font that has `gvar` takes an advance from `HVAR` or `VVAR`
  when the table is there, as HarfBuzz does, and the left or top side bearing when the table maps it, which HarfBuzz does
  not: it takes both bearings from the varied outline. What the table
  leaves out comes from the phantom points of `gvar`: the advance is the distance between two phantom points, and a side
  bearing is the distance from a phantom point to the varied bounds, each rounded once after the deltas are summed. A
  table that is malformed counts as absent, so the phantom points then give the advances. A font with no `gvar` table
  keeps the bearing of `hmtx` where `HVAR` maps none. For `Teko-Variable.ttf`, which has `HVAR` and no side bearing
  mapping, the advances match fontTools and HarfBuzz with `HVAR` at `wght` 300, 600 and 700 and a location between, and
  match HarfBuzz without `HVAR` from the phantom points. The two sources agree for every glyph except six composites of a
  letter and a mark, Edieresis, Odieresis, Ohungarumlaut, Uhungarumlaut, Ydieresis and ydieresis, away from the default
  instance. For those `HVAR` has a delta of its own and `gvar` moves the phantom points of the letter, and the font gives the
  two different deltas. A built font whose `gvar` deltas for the phantom points differ from its `HVAR` and `VVAR` deltas
  checks that the tables win, and that the phantom points give a value when the table, or its mapping of that side
  bearing, is missing or malformed. A mapping of no entries is no mapping: HarfBuzz gives an advance the glyph ID as its
  inner index, as for a table with no advance mapping, and leaves the bearing to the varied outline. `VVAR` goes with
  `vmtx`. In a font without one the advance height stays the advance height that the font gives to every glyph, as in
  HarfBuzz, whatever `VVAR` and the phantom points say, and the top side bearing comes from the phantom points. The
  advance heights of a font without `vmtx`, and the advances of a table with a mapping of no entries, match HarfBuzz at the locations of the
  reference. (#127, #128)
- **Hinting for variation instances.** A variation instance of a TrueType font hints its glyphs, with an interpreter of its own
  and the control values of its own. Its control values are those of the `cvt ` table plus the deltas of the `cvar` table for its
  coordinates, summed and rounded once, as fontTools does. A font that has `fpgm` and `prep` tables and no `cvar` table, or a
  `cvar` table that is malformed, hints an instance with the control values of the face. The interpreter runs the
  `GETVARIATION` instruction, which pushes the F2Dot14 coordinates of the instance, one for each axis, and sets the variation
  bit of `GETINFO`, which a font with axes always has. A font without axes treats `GETVARIATION` as unknown. A hinted glyph of
  `HintedVariable.ttf`, whose instructions use the control values and the coordinates, matches the hinted outline of FreeType
  at five locations. A font that has `HVAR` hints as FreeType does: the deltas of `gvar` leave the first two phantom points
  out, so the outline does not move by the first phantom point and the advance is that of `HVAR`, and with `VVAR` and `vmtx`
  the top of the vertical advance is where `vmtx` puts it. Unhinted, the outline still moves by the first phantom point, as in
  HarfBuzz. The phantom points round to the pixel with a half going up, as in FreeType, and the fourth is the third before it
  rounds less the advance height. `HintedVariableMetricsTables.ttf`, whose `gvar` deltas for the phantom points are not those of its
  `HVAR` and `VVAR`, matches the hinted outlines of FreeType at five locations. (#127, #130)
- **Style range of a variable face.** `FontDescription.StyleRange` of a variable face covers the weights of its `wght`
  axis and the widths of its `wdth` axis. An `ital` axis that reaches 0 adds upright slopes, and one that reaches 1 adds
  italic. A `slnt` axis adds the oblique angles from its negated maximum to its negated minimum. Before, a variable face
  covered the weight and width of its default instance. A part without an axis still comes from the `OS/2` table. (#125)
- **Font weight, width and slope.** `FontWeight` (1 to 1000), `FontWidth` (50 to 200 percent) and `FontSlope`
  (`Normal`, `Italic` or `Oblique(degrees)`, with `FontSlopeKind`) hold the parts of a font style with the ranges of
  the CSS `font-weight`, `font-stretch` and `font-style` properties. `FontWeight` and `FontWidth` have the CSS
  keywords as static properties, such as `FontWeight.Bold` and `FontWidth.Condensed`. The default value of each type
  is its normal value. A constructor clamps a value to the CSS range and rejects `NaN`. (#123)
- **Font matching as in CSS.** `FontFamily.Faces` lists the faces of a family in the order in which they were added,
  and `FontFamily.MatchFace(style)` picks the face that best matches a `FontStyle`, with step 4 of CSS Fonts Level 4
  section 5.2: it narrows the faces by width, then by slope, then by weight. A face that has the asked value matches
  at once. Otherwise a width of 100% or less tries the narrower faces first, and a wider request the wider faces
  first. An italic request tries italic, then oblique (11 degrees and up first), then upright faces. A weight from
  400 to 500 tries the weights up to 500, then the lighter ones, then the heavier ones. A weight below 400 tries the
  lighter weights first, and a weight above 500 the heavier ones first. It always returns a face, so
  `Font.FontMetrics` no longer fails for a family that came from a collection. Of faces that match equally,
  the one that was added first wins. The library does not make a bold or oblique face when the family has none. (#123)
- **`FontStyleRange`.** `FontDescription.StyleRange` gives the weights, widths and slopes that a face covers:
  `MinWeight`, `MaxWeight`, `MinWidth`, `MaxWidth`, `HasNormal`, `HasItalic`, `HasOblique`, `MinObliqueAngle` and
  `MaxObliqueAngle`, with `Contains(style)`. A static face covers one point. The weight is `OS/2.usWeightClass`, with
  1 to 9 of the legacy scale read as hundreds, or 700 or 400 from the `BOLD` bit when the class is 0. The width is
  `usWidthClass` as a percentage, with the table in the OpenType `OS/2` chapter. The slope is italic when
  `fsSelection` has `ITALIC`, and oblique when it has `OBLIQUE` and `OS/2` is version 4 or later, at the negated
  `post.italicAngle` (14 degrees when that is 0). A font without `OS/2` takes bold and italic from `head.macStyle`.
  A renderer that makes a bold or oblique face compares `Font.Style` with `StyleRange`. (#123)
- **`Font.Style`, `WithSize` and `WithStyle`.** `Font.Style` is the style that the font was created with.
  `font.WithSize(size)` and `font.WithStyle(style)` give a font of the same family with another size or style.
  The `Font` constructor and `FontFamily.CreateFont` take the style as an optional parameter, so `CreateFont(12)` is
  regular. (#123)
- **Legacy family name.** `FontDescription.LegacyFontFamily(culture)` gives name ID 1, the family name that groups
  at most four faces. `FontDescription.FontFamily(culture)` now gives the typographic family name (see Changed). (#123)
- **Unicode 18.0.0 scripts and classes.** `ScriptClass` has members for the 16 scripts of Unicode 15.0 to 18.0, with
  their OpenType tags, and they use the universal shaper. `LineBreakClass` gains `AK`, `AP`, `AS`, `HH`, `VF` and `VI`,
  `IndicSyllabicCategory` gains `ReorderingKiller`, and `ArabicJoiningGroup` gains 12 members. (#103)
- **Paint type of font programs.** `FontProgram.PaintType` (`GlyphPaintType.Filled` or `GlyphPaintType.Stroked`)
  and `FontProgram.StrokeWidth` report whether the outlines are filled or stroked, and the stroke width in glyph space
  units. They come from the Type 1 `/PaintType` and `/StrokeWidth` and the CFF Top DICT PaintType and StrokeWidth.
  Only paint type 2 is `Stroked`. TrueType is always `Filled` with width 0. (#83)
- **cmap lookup in font programs.** `FontProgram.TryGetGlyphIdFromCmap(platformId, encodingId, code, out glyphId)`
  maps a code through the named 'cmap' subtable of a TrueType or OpenType CFF program, read in place. It supports
  subtable formats 0, 2, 4, 6, 10, 12 and 13, and uses the first record when several share a platform and encoding.
  It returns `false` for a missing, unsupported or malformed subtable, an unmapped code or glyph 0, and for bare CFF
  and Type 1 programs. (#79)
- **Trimming and Native AOT.** The net8.0 and later assets are marked `IsTrimmable` and `IsAotCompatible`, and the
  trim, AOT and single-file analyzers report no warnings. CI publishes a Native AOT smoke app on Linux that loads
  TrueType, CFF and Type 1 fonts from bytes, writes outlines and measures text. A test fails on any writable static
  field in the library. (#76)
- **Variable font design.** `docs/adr/0001-variable-font-instances.md` proposes the variable font instance API and
  the order of the work. `GLOSSARY.md` defines its terms. (#46)
- **Font program API.** `FontProgram` reads the glyphs of a font by glyph ID, without text layout.
  Use it to draw a font that another format selects and positions, such as a font embedded in a PDF file.
  `FontProgram.Load` takes the font file as `ReadOnlyMemory<byte>` and does not copy it. It accepts
  TrueType fonts and OpenType fonts with a `CFF ` table. `TryWriteOutline` writes the outline of a glyph
  to an `IGlyphOutlineSink` in glyph space, and `FontMatrix` maps glyph space to ems.
  `TryGetGlyphId`, `GetGlyphName` and `TryGetGlyphIdForCid` find glyphs by name and by CID,
  `TryGetBuiltInEncoding` gives the glyph for each of the 256 codes of the encoding that the font carries,
  and `TryGetAdvanceWidth` gives the advance width. A font program holds no state that changes after load,
  so one instance can serve many threads. Malformed data makes `Load` throw `InvalidFontFileException`.
  After load, a malformed glyph makes a method return `false`. (#71, #72)
- **Type 1 font programs.** `FontProgram.Load` reads a Type 1 font as a PFB file, a PFA file, or the stream of
  a PDF `/FontFile`, and `Format` gives `FontProgramFormat.Type1`. It finds the encrypted part itself, so the
  `/Length1`, `/Length2` and `/Length3` of the PDF stream do not need to be correct. Glyph 0 is `.notdef`, and the
  other glyphs follow in the order of the `/CharStrings` dictionary. A font without `.notdef` gets an empty one.
  `TryGetBuiltInEncoding` gives the glyphs of its `/Encoding`, StandardEncoding or its own. A Type 1 program does not
  keep the data that it was loaded from. It keeps a decrypted copy of the part that holds the glyphs, and
  `RetainedByteCount` counts that copy and its arrays, not the data. (#73)
- **Memory bound for font programs.** `FontProgram.RetainedByteCount` gives the bytes that a font program
  keeps reachable: the length of the data that was passed to `Load` when the program keeps it, plus the arrays
  that the program allocated.
  The value is fixed at load, and it does not change when the program is used. A TrueType program allocates no array.
  `FontProgram.Load(data, options)` takes a `FontProgramOptions` with `MaxRetainedBytes`. It checks the limit before
  each allocation and before it parses anything, and it throws `FontProgramTooLargeException`, a subclass of
  `InvalidFontFileException`, instead of retaining more. The exception carries `RetainedByteCount` and `MaxRetainedBytes`.
  Use this to keep one budget for the fonts of a document. (#75)
- **Bare CFF font programs.** `FontProgram.Load` reads a bare CFF font, as a PDF embeds it in a `/FontFile3`
  stream with `/Subtype /Type1C` or `/CIDFontType0C`. Name-keyed and CID-keyed fonts load, and the FontMatrix of
  each Font DICT is folded into the outlines of its glyphs. The format comes from the CFF header, and `Format` is
  `FontProgramFormat.Cff`. Advance widths come from the charstrings. A bare CFF2 font throws
  `InvalidFontFileException`. (#70)
- **Stripped OpenType fonts.** `FontProgram.MissingOptionalTables` and `FontProgram.MalformedOptionalTables`
  name the optional sfnt tables (`name`, `OS/2`, `post`, `cmap`, `hhea`, `hmtx`) that a TrueType or OpenType
  font lacks or that were ignored because they are damaged. Font subsets without these tables, such as the
  subsets in PDF files, load for their outlines. A damaged optional table is treated as absent and never fails
  `Load`. (#77)
- **Limits for untrusted fonts.** The `FontProgram` remarks state the limits on charstring stacks, subroutine
  nesting, operators per glyph, composite depth and components, points per outline, CFF INDEX and DICT data,
  Font DICTs, glyph counts and Type 1 subroutines, and the memory that `Load` and the glyph methods allocate.
  `tests/PinataLabs.Typography.Fuzz` is a SharpFuzz harness over the TrueType, CFF, bare CFF and Type 1
  loaders, and a seeded mutation test in the test suite checks the same rules on each build. (#74)
- **netstandard2.1 target.** The library targets `netstandard2.1` again, so a netstandard2.1
  project such as a Unity package can depend on it. On this target the package depends on
  `System.Runtime.CompilerServices.Unsafe`. The other targets keep no dependencies.
  The public API is the same on every target. (#69)

### Changed

- **`GlyphMetrics.RightSideBearing` and `GlyphMetrics.BottomSideBearing` are `int`, and follow the positioned advance.**
  They were `short` values that the constructor computed once from the advance of the font. They are now the space
  from the ink to the end of `AdvanceWidth` and `AdvanceHeight` as they are, so after GPOS kerning in a layout they
  match the advance, and an advance above 32767 no longer wraps: an empty glyph 40960 units wide had a right side
  bearing of -24576. This is a breaking change: code that assigns either property to a `short` stops compiling, and
  code compiled against an earlier version must be recompiled. (#170)
- **`GlyphMetrics.AdvanceWidth` and `GlyphMetrics.AdvanceHeight` are `int`.** They were `ushort`. A font gives an
  advance from 0 to 65535, and GPOS positioning in a layout can take it below zero or above 65535, which a `ushort`
  held modulo 65536. This is a breaking change: code that assigns either property to a `ushort` stops compiling, and
  code compiled against an earlier version must be recompiled. (#162)
- **`PinataLabs.Typography` depends on `PinataLabs.Typography.Unicode`, at exactly its own version.** It reads internals
  of the Unicode assembly, so the package depends on `[x.y.z]` and the two are released together. The types that moved
  are forwarded, so code compiled against an earlier `PinataLabs.Typography` runs without recompiling. The Unicode data
  is version 18.0.0, as before. (#151)
- **`FontStyle` is a weight, a width and a slope.** The flags enum is now a struct with a `FontWeight`, a `FontWidth`
  and a `FontSlope`. `FontStyle.Regular`, `Bold`, `Italic` and `BoldItalic` are static properties with the same
  names and meanings, so `CreateFont(12, FontStyle.Bold)` still compiles, and `default(FontStyle)` is
  `FontStyle.Regular`. Code that combines styles with `|` or calls `HasFlag` stops compiling, so each place shows up
  for review: use `WithWeight`, `WithWidth` and `WithSlope`. (#123)
- **Variable fonts draw as variation instances.** On a variable face, `Font.FontMetrics` is a variation instance, so
  `FontFamily.CreateFont(12)` on Teko or Source Sans 3 draws their `wght` 400 and no longer their default instance at
  the lightest weight. Ask for `FontWeight.Light` on Teko, or `FontWeight.ExtraLight` on Source Sans 3, to get the
  default instance, which is the face itself. Two instances of one face give different `GlyphRendererParameters`, and
  `GlyphRendererParameters.FontMetrics` is the instance. `Font.Name` is the family name and the subfamily name of the
  named instance that the font draws, such as "Teko SemiBold", and for any other coordinates it is the full name of the
  face. A text layout creates each fallback font with the size, the style and the variations of
  the font of the text. (#125)
- **A font takes the best face by weight, width and slope.** `Font.FontMetrics` is the face that
  `FontFamily.MatchFace(font.Style)` gives. A family with static Regular and Bold faces renders as before. A
  request that no face has now goes to the nearest weight, width or slope in the CSS order, where before it fell back
  to the exact Italic, then Bold, then Regular. A face is bold or light by `usWeightClass` and not by the `BOLD`
  bit of `fsSelection`, so a font whose class and bit disagree is matched by its class. (#123)
- **`GlyphRendererParameters` identifies the font by its metrics.** The new `FontMetrics` property is the metrics
  object that owns the glyph, and two `GlyphRendererParameters` are equal only when they hold the same object.
  Before, `Font` (the full font name in upper case) and `FontStyle` identified the font, so two fonts that had the
  same name and came from different files gave equal parameters, and a renderer that cached outlines by the
  parameters could draw the glyph of the wrong font. `FontMetrics` is the same object that `Font.FontMetrics` and
  `FontFamily.Faces` give, also for a font that is added from a file path. (#123)
- **Families are grouped by the typographic family name.** `FontDescription.FontFamily(culture)`,
  `FontDescription.FontFamilyInvariantCulture`, `FontFamily.Name` and the lookups of `FontCollection` and
  `SystemFonts` now use name ID 16, and fall back to name ID 1 for a font that has no ID 16. A family with more than
  four weights is one family, and `Teko-Variable.ttf` is the family "Teko" where it was "Teko Light". A font that
  has an ID 16 that differs from its ID 1 is no longer found under its ID 1, so `Get("Teko Light")` fails.
  Use `FontDescription.LegacyFontFamily(culture)` for the old name. In a culture, a name in the language of the
  culture beats a name in another language, and in one language ID 16 beats ID 1. Faces are grouped by their
  invariant family name, so faces whose names are in different languages stay in one family, and any of their
  localized names finds the family. (#123)
- **Unicode 18.0.0.** All Unicode data moves from Unicode 14.0.0 to 18.0.0, the version that HarfBuzz 15.0.0 uses:
  scripts, general category, line break, East Asian width, bidi, grapheme break, vertical orientation, Arabic joining,
  Indic categories, emoji and canonical mappings. Line breaking follows the UAX #14 rules of Unicode 18.0.0, including
  the quotation, hyphen, East Asian and Aksara rules added since Unicode 15.1, so lines can break in new places.
  Grapheme clusters follow rule GB9c of UAX #29. A line can break after leading spaces, as UAX #14 allows, so an
  indented first word that does not fit can move to the next line. (#103)
- **The shaper depends on the script tag that the font provides.** A version 3 Indic tag such as `dev3` gives the
  universal shaper. `DFLT` or `latn` gives the default shaper to Indic, Myanmar and universal scripts, as does `mymr`
  for Myanmar and `DFLT` for Syriac, as in HarfBuzz 15.0.0. The normalization, the `kern` table, fallback mark
  placement and GPOS follow the chosen shaper. (#101)
- **Characters are composed and decomposed to the glyphs that a font has.** Before GSUB, text layout maps the
  characters of each run to the glyphs that the font has, as the normalization step of HarfBuzz does. A base and a mark
  give the precomposed glyph when the font has it, so `o` + U+0301 draws ó. A character that the font lacks is drawn
  from its canonical parts when the font has them, so U+0162 draws as T + U+0327. Each run of combining marks is
  sorted in the order that HarfBuzz uses. The Indic, universal and Myanmar shapers decompose first, and the Arabic
  shaper moves modifier marks such as U+0654, as HarfBuzz 15.0.0 does. `TextMeasurer.TryMeasureCharacter*` report the
  glyphs after this step, so `o` + U+0301 gives one entry for U+00F3, and U+0162 gives two entries, T and U+0327. (#95)
- **One TrueType decoder.** Text layout draws TrueType glyphs with the decoder that `FontProgram` uses, and it
  no longer decodes the `glyf` table when it loads a font. A loaded font keeps the bytes of `glyf` and `loca`.
  OpenSans-Regular keeps about 295 KB after load, down from 585 KB. A contour starts at its first on-curve point,
  so an `IGlyphRenderer` gets the same curves in fewer calls. A malformed `glyf` no longer fails the load. A
  malformed glyph draws up to the fault. (#80)
- **`vrtr` in vertical mixed layout.** Glyphs that are rotated in `VerticalMixedLeftRight` and
  `VerticalMixedRightLeft` layouts now get the OpenType `vrtr` feature. The font's `vrtr` glyphs are
  designed to be rotated by the layout engine, so they are still rotated. Fonts without `vrtr` are
  not affected. (#51)

### Fixed

- A GSUB or GPOS lookup matches and attaches only glyphs of the script run that it applies to. HarfBuzz shapes each
  script run in a buffer of its own, so its lookups never see the run before or after. The backtrack, the input and
  the lookahead of a context, chained context or reverse chaining lookup reached into the next run, and so did the
  search of a mark-to-base, mark-to-ligature or mark-to-mark lookup for the glyph that the mark attaches to. A `calt`
  lookup gave Devanagari ka its alternate after Brahmi A, in U+11005 U+0915, and before it, in U+0915 U+11005, and a
  Cyrillic titlo after a Latin `i` took its place on the `i`. HarfBuzz leaves these glyphs as they are, and the
  library now does too. Han, Hiragana and Katakana are scripts of their own, so a lookup no longer matches across
  U+6F22 U+3042 or U+30A2 U+5B57. Japanese text now shapes Han and kana as separate runs, so a font's `kern` or `calt`
  between a kanji and a kana no longer applies, as in HarfBuzz with one buffer for each script run. A character of the
  Common script, such as `!` or U+30FC, joins the run before it. So a lookup still matches `d!` and U+5B57 U+30FC, as
  in HarfBuzz when its caller splits the text into these runs. A caller of `TextShaper.Shape` who wants a lookup to
  match across scripts sets `ShapingOptions.Script`, which makes the text one run. (#194)
- A GSUB or GPOS lookup, the `kern` table and the fallback placement of marks apply only within a run of one
  direction, as HarfBuzz does when its caller splits text by script and then by the direction that the bidi algorithm
  resolves. A digit after a Hebrew letter is a run from left to right inside a run from right to left, so a `calt`
  lookup of alef before digit one, and a pair of bet and digit two, no longer apply in the layout. The digits keep the
  script of their script run, so a lookup of the Hebrew script still applies to them. In vertical mixed text they
  apply only within a run of one orientation, so a `ccmp` lookup of upright U+5B57 before the sideways hyphen-minus no
  longer applies. Every glyph of a grapheme cluster keeps the orientation of the cluster, so a mark keeps that of its
  base, also when a fallback font draws the mark, and the sideways ZWJ of an emoji ZWJ sequence stays in the upright
  run of its emoji, where the sequence still forms its ligature. The grapheme clusters are those of UAX #29, as the
  layout counts them, so an upright emoji after `a` and ZWJ is a run of its own, and a sideways ZWNJ inside an emoji
  ZWJ sequence stays in its upright run. Each glyph takes the orientation of its grapheme cluster before GSUB, and a
  ligature, a reordering or a fallback font leaves it as it is, so a sideways mark after a ligature of two upright
  characters stays in their upright run, also when a fallback font draws the mark. A `c` and an upright copyright sign
  no longer form a ligature in vertical mixed text. (#202)
- The GPOS lookups and the `kern` table of a font apply only within a run of the glyphs that the font draws, as
  HarfBuzz does when its caller shapes the characters of each font in a buffer of their own. A lookup matched the
  glyphs of a fallback font, or of the font of the text, by glyph ID, so a glyph of the other font with the same ID
  took the pair values, the context or the anchors of a glyph that it is not. A default-ignorable glyph of another font
  ends the run too, also one that its font leaves out, and the marks of a cluster whose base another font draws are
  still placed across fonts. A default-ignorable character takes the font of the rest of its grapheme cluster, as a
  caller of HarfBuzz that takes a font for each grapheme cluster does. One that the font of the text lacks, such as
  U+034F after `a`, stays with that font, which hides it, and needs no fallback pass. One in a grapheme cluster that a
  fallback font draws takes that font, also when the font of the text has it, so a fallback emoji font forms its
  ligature of an emoji ZWJ sequence, ZWNJ after a letter of the fallback font goes with the letter, and an acute after
  a tag character attaches to its base. When the fallback font lacks it too, its .notdef is hidden. A
  fallback font with no U+0020 leaves it out, as HarfBuzz does. The ZWJ between
  `a` and an emoji of the fallback font stays with `a`. A control character keeps the font of the text when a fallback
  font draws other characters. (#198)
- A context or chained context lookup applies its nested lookups at the glyphs that its input matched, as HarfBuzz
  does. It found the glyph of each nested lookup by walking the glyphs again from the first. After a nested ligature
  took the second glyph of the input, a nested lookup at that glyph changed the glyph after the input, which can be
  the first glyph of the next script run, or threw `ArgumentOutOfRangeException` at the end of the text. HarfBuzz skips
  a nested lookup whose glyph a ligature took, and the library now does too. The walk also passed a ZWJ or other
  default-ignorable glyph that the input names, so a nested lookup after it changed the glyph after its own. (#194,
  #203)
- A GSUB or GPOS context lookup whose nested lookups name the lookup itself, directly or through other lookups, no
  longer overflows the stack and ends the process. As in HarfBuzz, nested lookups apply at most 64 levels deep. When a
  nested lookup would go deeper, HarfBuzz stops shaping the buffer, and the library applies no further GSUB or GPOS
  lookup to that script run either, so a lookup that names itself twice takes 64 steps and not 2^64. (#205)
- The bidi algorithm splits the text into paragraphs after each paragraph separator, as UAX #9 rule P1 says, and
  resolves each paragraph on its own. LF, CR, U+0085, U+2029 and U+001C to U+001E end a paragraph, and CR LF is one
  separator. It took the whole text as one paragraph, so rules W2 and N1 read across a line feed: in a left-to-right
  paragraph, U+0627 LF `1` gave the `1` level 2, as if the Arabic letter before the line feed made it an Arabic number,
  and it now stays a European number at level 0. With `TextDirection.Auto`, each paragraph takes its level from its own
  first strong character (rules P2 and P3), where every paragraph took the level of the first, and rule L1 resets its
  whitespace to that level. In `TextLayout`, the second line of `"كتب abc\nabc كتب"` now runs left to right, with
  `abc` drawn first, and each line aligns by the direction of its own paragraph: with `TextAlignment.Start`, the
  Arabic line of `"abc\nكتب"` ends at the right edge of the box, where it started at the left with the Latin line.
  Under a fixed `TextDirection` every paragraph has that direction, so the alignment does not change. Each paragraph
  starts a line, so a line is in one paragraph: U+001C to U+001E now break the line, where UAX #14 alone does not.
  ICU 72 gives the same levels. `TextShaper.Shape` does not split a run, so with `TextDirection.Auto` it still takes
  the direction of the first strong character anywhere in the run: a line feed followed by Hebrew runs right to left.
  (#189)
- Text that has no codepoint to lay out, such as text that is only U+FE0F, lays out as empty text: no glyph, no line,
  and the size of empty text. `TextLayout` threw `InvalidOperationException` ("Sequence contains no elements"),
  because a text with no line has no longest line. (#179)
- A paragraph separator, such as a line feed, ends every embedding, override and isolate before it, as UAX #9 BD9
  and X8 say. No isolate initiator matches a PDI after the separator, the text after it is at the paragraph level, and
  the text that rule X5c reads for an FSI with no matching PDI ends at it. An isolate that held a line feed, such as
  U+2066 `a` U+000A U+2069, made `TextLayout` and `BidiParagraph.Resolve` throw
  `InvalidOperationException` ("Internal error"), and an isolate or embedding before a line feed raised the text after
  it. (#179)
- `TextLayout` takes a line break at a codepoint that it does not lay out, a variation selector or a codepoint that a
  ligature leaves with no glyph, at the first codepoint after it that it lays out. A break at such a codepoint, such as
  after a space or a line feed that a variation selector follows, stayed the next break, so it and every break after it
  in the text were lost, mandatory breaks too: `a` U+000A U+FE0F `b` was one line. (#181)
- `TextLayout` wraps a line at a line break opportunity right before the codepoint that overflows it. The line kept
  that codepoint and overflowed the wrapping length when no glyph on it was at or after the opportunity, as after a
  space: with `WordBreaking.Standard`, `aaaa b` was one line in a width that fits `aaaaa`. (#181)
- `TextLayout` keeps a grapheme on one line. A line break opportunity inside a grapheme, such as after a space that
  a combining mark extends, moves to the end of the grapheme: `a` U+0020 U+0301 `bbbb` wrapped after the space, and
  the next line began with the acute on its own. (#181)
- A single substitution keeps the ligature id and the component of a glyph, and a multiple substitution of a glyph that
  has a ligature id keeps them on each of its glyphs, as HarfBuzz 15.0.0 does. So a mark that a ligature skipped still
  attaches to its component of the ligature after a later lookup substitutes it. In `LigatureProperties.ttf`, a single
  substitution of the acute between a and b put it on the last component of their ligature, and a multiple substitution
  of the grave put the first of its glyphs there, where HarfBuzz puts them on the first. (#186)
- In a font without glyph classes, the glyphs that a multiple substitution makes of a ligature are bases, as in
  HarfBuzz 15.0.0, so a lookup that ignores ligatures applies to them. They kept the ligature class. In any font they
  keep the general category Lo of a ligature of components that are not all marks, so fallback mark positioning still
  takes them for no marks. (#186)
- A multiple substitution whose sequence has one glyph is a single substitution, as in HarfBuzz 15.0.0: the glyph keeps
  its ligature id, its component and its class, and is not decomposed. In `LigatureProperties.ttf`, a, circumflex, b
  put the circumflex that such a substitution changed on the last component of the ligature of a and b, where HarfBuzz
  puts it on the first. (#191)
- The Indic shaper takes a ligature that did not multiply for a reph or a pre-base form, as HarfBuzz 15.0.0 does. It
  took a ligature of a glyph of a one-glyph sequence substitution for one that multiplied, so such a reph stayed first.
  It also finds the base again after a pre-base-reordering consonant whose `pref` ligature did not form, as HarfBuzz
  does, so Devanagari ka, virama, ta, i in `LigaturePropertiesIndic.ttf` gives the matra after the virama, where it
  stayed before ka. (#186)
- Fallback mark placement goes on past a default-ignorable glyph and takes no advance from it, as HarfBuzz 15.0.0 does.
  In `TextShaperHangulColr.ttf`, U+AC00 U+FE00 U+302E put the tone mark and its dotted circle at x offset -900,
  where HarfBuzz gives -300, because the 600 wide `.notdef` of the hidden U+FE00 moved them back. U+034F did the same,
  and after a ZWJ the marks went on the ZWJ, not on the syllable. A default-ignorable glyph that a fallback font draws
  stops no placement either: with `MarksWithoutGlyphClassesFallback.ttf`, which lacks U+034F, and the fallback
  `MarksWithoutGlyphClasses.ttf`, a, grave, U+034F, acute left both accents unplaced. (#184)
- Fallback mark placement places a cluster whose base and marks come from different fonts. Each font places its own
  marks around the base and on the marks before them, whatever font draws those, and converts between the units of
  the two fonts. Such a cluster kept its marks unplaced: with `MarksWithoutGlyphClassesBase.ttf`, which has f and the
  grave, and the fallback `MarksWithoutGlyphClassesFallback.ttf`, f, grave, acute drew both accents at the start of f
  on the baseline, where each font alone places them over f, the acute on the grave. (#191)
- The dotted circle that the Indic, Khmer, Myanmar and Universal shapers insert in a broken cluster has no glyph
  class, as in HarfBuzz 15.0.0, which inserts it after it gives each glyph its class. It took the class of U+25CC, a
  base. So a lookup that ignores base glyphs skipped it, and in a font without GDEF its ligature with a sign was the
  ligature of a base and a mark, which takes no ligature class, where HarfBuzz makes a ligature. A ligature gives the
  circle a class, and in a font with glyph classes so does any substitution. Its Unicode properties stay those of
  U+25CC: HarfBuzz gives it none, the general category Cc, which no check after the insertion tells from So. (#191)
- A mark that a ligature skips, and that has no component, goes on the last component of the glyph before it, as in
  HarfBuzz 15.0.0. It went on the first, which differs when that glyph is itself a ligature: in
  `LigaturePropertiesNested.ttf`, where a and b ligate and then a_b and c, a, b, acute, c put the acute on the
  component of a, where HarfBuzz puts it on the component of b. (#191)
- A fallback font that keeps whole a Khmer vowel sign, such as U+17BE, that the font of the text split draws the whole
  sign once, also when the font drew the first part. The second part of the split sign has the code point of the
  sign, so the glyph of the whole sign took the place of that part alone, and the first part was drawn twice. With
  `FontFallbackPartsPre.ttf`, which has U+17C1 and lacks U+17BE, and the fallback `FontFallbackPartsWhole.ttf`, ka,
  U+17BE drew U+17C1, ka and the whole sign. (#191)
- A glyph gives a ligature as many components as in HarfBuzz 15.0.0: those of a ligature, none for a glyph after the
  first that a multiple substitution made, and one for any other glyph, whatever characters it holds. The library
  counted the characters. In `LigaturePropertiesComponents.ttf`, where e and the acute ligate into eacute, the ligature
  of a base and a mark, and eacute and f then ligate, e, acute, grave, f put the grave on the second component of
  eacute_f, where HarfBuzz puts it on the first. Fallback mark placement splits a ligature into that many parts, so in
  `LigaturePropertiesComponentsFallback.ttf` it split eacute_f into three, and the ligature of the two glyphs that a
  multiple substitution made of a into two, where HarfBuzz splits them into two and one. A ligature keeps the number
  in four bits, as in HarfBuzz, so a ligature of sixteen components has none, and fallback mark placement does not
  split it: in `LigaturePropertiesComponentsFallback.ttf`, which ligates sixteen f into f16, sixteen f, grave put the
  grave over the last sixteenth of f16, at x 580, where HarfBuzz puts it over the middle, at x 300. (#191)
- Mark-to-ligature takes the number of components of a ligature from the font, as HarfBuzz 15.0.0 does, not from the
  number of characters that the ligature holds. A mark of another ligature goes on the last component. In
  `LigaturePropertiesComponents.ttf`, which gives a12, the ligature of the two glyphs that a multiple substitution made
  of a, three components, a, grave put the grave on the second, where HarfBuzz puts it on the third. A glyph that the
  font calls a ligature and that no substitution made, as in `GposLookupType5Format1.ttf`, put a mark on its first
  component. (#191)
- A ligature moves the marks after its last component to itself up to a glyph of no component, as HarfBuzz 15.0.0
  does. It took such a glyph for a mark on the first component and moved it too. In
  `LigaturePropertiesComponents.ttf`, which substitutes the ligature x_y by p1 and the mark p2 and then ligates z and
  p1, z, x, y put p2 on the second component of z_p1, where HarfBuzz puts it on the last. (#191, #196)
- A mark of a fallback font goes on the component of a ligature that the font of the text gave its place. With
  `MarksWithoutGlyphClassesLigature.ttf`, which ligates a and b, skipping marks, and lacks the acute, and the fallback
  `MarksWithoutGlyphClassesFallback.ttf`, a, acute, b put the acute on the last component of a_b, where the font alone
  puts the `.notdef` of the acute on the first. Each font numbers its ligatures from one, so the ligatures of a fallback
  font now take ids that those of the font do not have, and a mark of one font cannot take a ligature of the other
  for its own. (#191)
- A fallback font with GPOS attaches a mark where it alone does. A glyph that a fallback font drew in horizontal text
  kept its vertical advance in its bounds, which GPOS took for an advance across the line between a base and its mark,
  so the mark went down by an em. With `MarksWithoutGlyphClassesGposAcute.ttf` and the fallback
  `MarksWithoutGlyphClassesGpos.ttf`, which attaches the grave to f at y 700, f, grave put the grave at y -300. (#191)
- The marks of a cluster whose base and marks come from different fonts are placed once every font has positioned its
  own glyphs, and each stacks on the marks before it where they are. Each font placed its own marks and stacked them on
  where it would have placed the marks of the other font. So a mark of a font without GPOS stacked under a mark that
  GPOS attached higher: with `MarksWithoutGlyphClassesGpos.ttf`, which attaches the grave to f at y 700, and the
  fallback `MarksWithoutGlyphClassesFallback.ttf`, f, grave, acute put the acute at y 124, where it now goes over the
  grave, at y 762. A font with GPOS placed no mark on a base of another font, as its GPOS cannot attach one there, so
  the mark stayed at the pen: with `MarksWithoutGlyphClassesBase.ttf`, which has f and no GPOS, and the fallback
  `MarksWithoutGlyphClassesGposAcute.ttf`, which has the acute and GPOS, f, acute drew the acute after f on the
  baseline, where it now goes over f, as the font alone places the `.notdef` of the acute. Such a mark also goes there
  when the GPOS of its font attached it to a glyph of the other font whose glyph ID is that of a base of its own. A
  mark that the GPOS of its font attached to a glyph of that font keeps its place, and moves with that glyph: with
  `MarksWithoutGlyphClassesBase.ttf` and the fallback `MarksWithoutGlyphClassesGposAcute.ttf`, which attaches an acute
  to an acute 50 units right and 900 up, f, acute, acute puts the first acute over f, at x 300 and y 62, and the second
  at x 350 and y 962. A glyph that the GDEF table of its font calls a base keeps its advance and its place, and the
  marks after it go back over the base, as HarfBuzz moves them back past a glyph that it does not place: with
  `MarksWithoutGlyphClassesBase.ttf` and the fallback `MarksWithoutGlyphClassesGdefBaseAcute.ttf`, f, acute, grave puts
  the grave over f, at x 300, not over the acute. (#191)
- A fallback font draws each glyph that the font of the text lacks once, at the place where the shaper of that font
  put it. A fallback font replaced the glyphs of a place in the text, not of a character, so when a shaper reordered
  glyphs, as the Hangul shaper does with a tone mark and the Indic shaper with a pre-base matra or a reph, or when the
  two fonts reordered or inserted glyphs differently, glyphs were drawn twice or not at all. With
  `TextShaperHangulNotdef.ttf` and the fallback `TextShaperHangul.ttf`, U+1100 U+302E gave two dotted circles, and
  U+AC00 U+11C3 U+302E drew the syllable twice and no tone mark. Devanagari ka, virama, ra, i swapped ka and i when
  only one of the fonts makes a pre-base form of virama and ra. Each glyph now keeps the offset of its character when
  it moves, and a fallback font replaces a glyph with its own glyphs of the same character, and an inserted dotted
  circle with its own circle. A run of marks that holds a mark the font lacks is now sorted as HarfBuzz sorts it,
  where it kept the order of the text. When the fallback font does not draw the missing parts of a character alone, as
  when it keeps whole a vowel sign that the font split, or makes one glyph of a sign and of the dotted circle that the
  font drew, it draws the whole character in the place of the last missing part, and the parts that the font drew go.
  A dotted circle that the font drew stays unless the fallback font draws its own, alone or in a ligature. With
  `FontFallbackParts.ttf` and the fallback `FontFallbackPartsWhole.ttf`, U+0941 drew two dotted circles. (#183)
- A fallback font makes a ligature only of characters that no earlier font draws, as it composes only those. When the
  font of the text drew f and lacked i, the ligature of f and i in the fallback font took the place of f and i was lost,
  and when the font lacked g and drew h, the ligature of g and h was drawn next to h. In `SyllablesInvalid.ttf` with
  the fallback `NotoSansDevanagari-Regular.ttf`, ra, virama, ka, i now gives i the form that the fallback font gives it
  without a reph, as the font draws ra and virama. (#191)
- The Indic and Khmer shapers keep a two- or three-part vowel sign whole when the font lacks one of its parts, as
  HarfBuzz 15.0.0 does. They split it with a `.notdef` for each missing part, so a font that has Bengali o and lacks aa
  gave e, ka, `.notdef`, where HarfBuzz gives ka, o, and a font that lacks o, e and aa gave `.notdef`, ka, `.notdef`,
  where HarfBuzz gives ka, `.notdef`. Only when the text options have fallback font families do the Indic, Khmer and
  Universal shapers split a sign that the font lacks, where HarfBuzz keeps one `.notdef`, so that a fallback font draws
  the part in front of the base there. (#183)
- The dotted circle of an Indic broken cluster appears once with a fallback font. A sign that the font lacks took
  every glyph that the fallback font gave at its place, the circle of the fallback font among them, so U+0946 in
  `IndicReordering.ttf` with the fallback `SyllablesInvalid.ttf` gave two circles. (#178)
- The Hangul shaper puts the jamo of a syllable that does not compose in one cluster, as HarfBuzz 15.0.0 does: a lead,
  a vowel and an optional trail that have no precomposed glyph, and a precomposed LV syllable that it takes apart because
  the trail after it does not compose, with that trail. It kept one cluster for each jamo, so `TextShaper` split the
  syllable, and in Noto Sans KR U+AC00 U+11C3 gave the trail cluster 1 where HarfBuzz gives 0. (#174)
- The Hangul shaper composes and takes apart syllables in a font that lacks some of their glyphs as HarfBuzz 15.0.0
  does. A trailing consonant after a syllable that the font has no glyph for stays out of the syllable, with no `tjmo`
  and a cluster of its own. A tone mark moves before the syllable right before it, and any other tone mark gets a
  dotted circle. The jamo of a syllable compose only to the syllable of all of them, and a syllable that the font cannot
  take apart into jamo becomes its precomposed syllable and trailing consonant, if the font has those. The shaper moved
  a tone mark after a trailing consonant three glyphs back, before the start of the syllable. (#174)
- The Hangul shaper gives GPOS only the jamo features that it gives GSUB, as HarfBuzz 15.0.0 does: `ljmo`, `vjmo` and
  `tjmo` for the jamo of a syllable that does not compose, and none for a precomposed syllable, for a jamo outside a
  syllable, or for the syllable and trailing consonant of a syllable that the font cannot take apart. GPOS gave a
  precomposed syllable `ljmo` and `vjmo`, and each trailing consonant `tjmo`. (#174)
- The dotted circle that the Hangul shaper puts next to a tone mark is a glyph of its own, and a mark after it attaches to
  it, as in HarfBuzz 15.0.0. It was a part of the tone mark, so a mark after it attached to the tone mark. (#174)
- The Hangul shaper takes a tone mark as zero width, which it leaves after its syllable and puts after a dotted circle,
  only when the font has a glyph for the tone mark whose horizontal advance is 0, as HarfBuzz 15.0.0 does. It took the
  .notdef glyph of a tone mark that the font lacks as zero width when that glyph was 0 wide, and a tone mark as zero
  width when one of its COLR layers was. (#174)
- The Indic and universal shapers put a dotted circle before the sign of each vowel sequence of
  `IndicShapingInvalidCluster.txt`, as HarfBuzz 15.0.0 does, so that an independent vowel and the sign after it do not
  look like another vowel. Devanagari a, short e (U+0905, U+0946) gave a and the sign, where HarfBuzz gives a, the
  circle and the sign. As in HarfBuzz, the circle comes before the text is normalized and takes the cluster and the
  Unicode properties of the sign after it. So before a nonspacing mark it is a mark, which loses its advance in a font
  without glyph classes, which mark positioning attaches past, and which a lookup that ignores marks skips, and before
  the Sinhala virama it sorts with the marks. Before a vowel sign it continues a word, so a pre-base vowel sign after
  it takes no `init`. A font without U+25CC gives `.notdef` in its place, which a fallback font draws. The Khmer and
  Myanmar shapers of HarfBuzz insert no such circle, and neither do they here. (#113, #183)
- In a font without glyph classes, mark positioning takes the glyph of a nonspacing mark for a mark, as HarfBuzz
  15.0.0 does. Mark-to-base and mark-to-ligature attach a mark past such a glyph, and mark-to-mark attaches a mark to
  it. The library took no glyph of such a font for a mark there, so a second accent on a letter stayed where the pen
  put it. (#113)
- In a font without glyph classes, lookup flags take the same glyphs for marks as mark positioning, as HarfBuzz 15.0.0
  does: the glyphs of nonspacing marks that are not default ignorable. They took any mark, so a lookup that ignores
  marks skipped a spacing mark such as U+1D165, an enclosing mark such as U+20DD and the combining grapheme joiner
  U+034F, and formed the ligature of b and b in b, U+1D165, b. (#113, #178)
- In a font without glyph classes, a ligature of components that are not all marks is a ligature glyph, as in HarfBuzz
  15.0.0, even when its first component is a nonspacing mark. It was a mark, so the ligature of an acute and a lost its
  advance and no mark attached to it. In a font without GPOS mark lookups, with or without glyph classes, fallback mark
  positioning places the marks after such a ligature on it. A glyph of more than one character that is not such a
  ligature, such as a composed character, is a base glyph for `IgnoreLigatures`, as in HarfBuzz. (#113)
- A lookup skips the combining grapheme joiner U+034F as any other default-ignorable character when the joiner keeps
  no mark from moving past another, as HarfBuzz 15.0.0 does. A joiner between an acute and a letter blocked the
  ligature of the two. GPOS alone skips a joiner that keeps a mark in place. (#113)
- Mark-to-base attaches a mark past a glyph that a multiple substitution made only when the glyph follows the glyph
  that the substitution made before it, and the base coverage does not cover it, as in HarfBuzz 15.0.0. It attached
  past every glyph with a ligature component: also one that the lookup covers, the jamo that the Hangul shaper
  decomposes, and a glyph that a ligature skipped between its components. (#113)
- For an old-spec script tag such as `beng`, the Indic shaper moves the first virama after the base to after the
  last consonant in every script but Kannada, as HarfBuzz 15.0.0 does. It moved it in Malayalam only, so in a syllable
  that ends in a virama, such as ka, virama, ya, virama, the virama after ka stayed before ya. (#175)
- For the old-spec tag `deva`, the Indic shaper gives `blwf` to a ra, virama before the base when the base or any
  character but ZWJ follows them, as HarfBuzz 15.0.0 does. It gave `blwf` only when ZWJ followed them, so ta, virama,
  ra, virama, ka took the half form of ra where HarfBuzz gives its below-base form, and with ZWJ the eyelash ra took
  its below-base form. (#175)
- A GSUB lookup that two features of one stage share, where one feature matches per syllable and the other does not,
  takes the flag that HarfBuzz 15.0.0 keeps. HarfBuzz adds the lookups of the required feature first, and then the
  lookups of each feature in the order of the tags. It sorts them by index and keeps the flag of the first. The library
  took the flag of either feature, so a lookup that the Indic shaper shared between `pres` and `calt` did not match
  across syllables where HarfBuzz matches it. A lookup of a required feature that a per-syllable feature also lists did
  not either. With more than 24 lookups in a stage, HarfBuzz sorts them with a quicksort that is not stable, and the
  library sorts them the same way. (#175)
- The GSUB lookups of the Khmer, Myanmar and universal shapers match glyphs of one syllable only for the features that
  HarfBuzz 15.0.0 plans per syllable: `locl` and `ccmp`, the Khmer basic features `pref`, `blwf`, `abvf`, `pstf` and
  `cfar`, the Myanmar basic features `rphf`, `pref`, `blwf` and `pstf`, and the universal `nukt`, `akhn`, `rphf`,
  `pref`, `rkrf`, `abvf`, `blwf`, `half`, `pstf`, `vatu` and `cjct`. A lookup of these features matched the letter of
  the next syllable as its context. (#175)
- A GSUB lookup that matches per syllable does not match a glyph of the script run before, as with HarfBuzz 15.0.0,
  which a caller gives each script run in a buffer of its own. The Indic, Khmer, Myanmar and universal shapers each
  numbered the syllables of a run from 1, so after a run of one syllable, a lookup of the first syllable of the next
  run matched its glyph as context: Devanagari ka after Brahmi A, or Bengali ka after Devanagari kha, took a `locl`
  form that the font gives after that letter. A lookup now matches only glyphs of its own script run. (#175, #194)
- The Indic shaper turns `liga` off, and the Khmer shaper turns `clig` on and `liga` off, whatever the caller asks for,
  as the override functions of HarfBuzz 15.0.0 do. Both shapers applied `liga`, so a `liga` lookup of a `dev2` font
  made a ligature of ka and kha where HarfBuzz keeps the two letters. The Khmer shaper also left out `clig` when the
  caller turned it off, and in vertical text, where HarfBuzz applies it. The Myanmar and universal shapers of
  HarfBuzz override no feature, and neither do they here. (#178)
- The Myanmar shaper applies `rphf` to every glyph, as HarfBuzz 15.0.0 does. It applied it to the kinzi only, so an
  `rphf` lookup of a font did not change a lone ka. (#178)
- The GSUB lookups of `locl`, `ccmp` and the basic and presentation features of the Indic shaper match glyphs of one
  syllable only, as in HarfBuzz 15.0.0, which plans these features per syllable. A lookup matched glyphs beyond the
  syllable of the glyph it applied to, so in Noto Sans Gujarati, ka, ra, virama, ma took the form of the reph that
  the font gives after ka, where HarfBuzz keeps the plain reph after ma. (#163)
- The Indic shaper moves a pre-base-reordering consonant that `pref` formed to just after the last vowel sign or virama
  before the base, as HarfBuzz 15.0.0 does. With a vowel sign before the base and another after it, it moved the
  consonant before the first sign too, as the Khmer shaper of an older HarfBuzz did. The Telugu syllable ra, virama, ZWJ,
  whose reph takes the place of its base, has no base after the initial reordering, so as in HarfBuzz ZWJ takes `half`
  where it took the post-base features. (#163)
- A Gurmukhi bindi before the vowel sign ii (U+0A02, U+0A40) is one syllable with its consonant, as in HarfBuzz 15.0.0,
  and keeps its place before the sign. The Indic syllable grammar ended the syllable at the bindi, so the sign started a
  broken cluster and took a dotted circle. As in HarfBuzz, U+0A40 has a category of its own, a post-base matra that a
  bindi or a visarga can come before. (#163)
- The Indic shaper applies `init` to a vowel sign that goes before its consonant only at the start of a word, as
  HarfBuzz 15.0.0 does: at the start of the run, or after a character that is not a letter, a mark, a format character,
  or an unassigned, private use or surrogate code point. It applied `init` after any character but a non-spacing mark or
  a format character, so in Noto Sans Bengali the e and ai of a syllable after a letter or a spacing mark took their
  initial forms. (#163)
- In an Indic syllable with two or more vowel signs that go before the base, the Indic shaper writes them in the
  reverse order of the text, each with the marks after it, as HarfBuzz 15.0.0 does. It kept the order of the text, so
  Bengali dha, i, e gave i, e, dha where HarfBuzz gives e, i, dha, and Tamil sha, ee, au put ee before the e of au.
  (#163)
- `TextShaper` gives the clusters of HarfBuzz 15.0.0 for an Indic syllable whose vowel sign is written before its
  consonant. The Indic shaper merged the cluster of every glyph that the sign moved past, so in Sumana, Marathi, ta,
  virama, ra, i had the clusters 0, 0, 0, 0. As in HarfBuzz, the initial reordering merges no clusters before the base,
  and the final reordering merges from the new place of the sign to the base, so the clusters are 0, 0, 2, 2. A glyph
  that the initial reordering moves from after the base to before it merges with the glyphs from the base to its old
  place. (#168)
- The Hangul shaper applies `calt`, as HarfBuzz 15.0.0 does, and keeps it off only for the jamo that do not compose to a
  syllable. It turned `calt` off for the whole run, as Uniscribe does, so in Noto Sans KR the space between two
  syllables kept its full width where the font narrows it. (#163)
- `TextLayout` and `TextMeasurer` place the glyph after one whose advance GPOS kerning takes below zero or above 65535
  where HarfBuzz places it. The advance wrapped at 16 bits, so a kern of -700 on an advance of 600 moved the next glyph
  65436 font units forward instead of 100 back. The vertical advance no longer wraps either. (#162)
- GPOS positioning in a layout changes the advance of a glyph along the line only, as in HarfBuzz 15.0.0. It set both
  `AdvanceWidth` and `AdvanceHeight` from the shaping bounds, which hold 0 across the line, so a glyph kerned in
  horizontal text reported an `AdvanceHeight` of 0, and one kerned in vertical text an `AdvanceWidth` of 0, or the GPOS
  x advance, which HarfBuzz leaves out. A mark whose advance GPOS or the fallback mark positioning sets to 0 now keeps
  the advance of the font across the line too, as every other glyph does: HarfBuzz gives no glyph an advance across
  the line, so the mark of "é" in horizontal text has an `AdvanceWidth` of 0 and the `AdvanceHeight` of the font, where
  it had 0 for both. A test font checks the places down the line against HarfBuzz, among them an advance below
  zero. (#170)
- Vertical text no longer applies the `kern` table, as HarfBuzz 15.0.0, even with `vkrn` turned on. The table changed
  the advance of the second glyph of a vertical pair, and a positive value pulled the glyphs together. In vertical mixed
  text a pair of a rotated and an upright glyph, such as U+002D between two ideographs, no longer kerns either, as
  HarfBuzz shapes each run of one orientation on its own: the rotated glyph took the horizontal kerning along the line,
  and a base with a GPOS mark moved without the mark. A pair of rotated glyphs still kerns as in horizontal text. (#170)
- TrueType hinting places the phantom points from the advances of `hmtx` and `vmtx`, as FreeType does. It used the
  advance that kerning in the layout gave the glyph, so a hinting program that aligns the outline to the end of the
  advance drew a kerned glyph narrower or wider than the same glyph unkerned. (#170)
- Rule L1 of the bidi algorithm now leaves a character that rule X9 removes, such as U+00AD, at the paragraph level
  when it is in the whitespace that L1 resets at the end of a line or before a separator, as UAX #9 section 5.2 says.
  The pass that gives each removed character the level of the character before it ran after L1 and overwrote the reset,
  so in `"ab"` + U+00AD in a right-to-left paragraph the soft hyphen took level 2, not 1. `BidiAlgorithm.Process`,
  `BidiParagraph.Levels` and `BidiParagraph.GetVisualRuns` all have the fix. In `TextLayout`, a soft hyphen at the end
  of the text is now drawn at the end of the line in the paragraph direction, not next to the letter before it. It has
  no advance, so no other glyph moves. (#165)
  65436 font units forward instead of 100 back. The vertical advance no longer wraps either, but no test font covers a
  vertical advance outside 0 to 65535, so its placement is not checked against HarfBuzz. (#162)
- Rule L1 of the bidi algorithm now leaves a character that rule X9 removes, such as U+00AD or an embedding control,
  at the paragraph level when it is in the whitespace that L1 resets at the end of a line or before a separator, as
  UAX #9 section 5.2 says. The pass that gives each removed character the level of the character before it ran after
  L1 and overwrote the reset, so in `"ab"` + U+00AD in a right-to-left paragraph the soft hyphen took level 2, not 1.
  `BidiAlgorithm.Process`, `BidiParagraph.Levels` and `BidiParagraph.GetVisualRuns` have the fix. In `TextLayout`, a
  soft hyphen at the end of the text, or before a tab, now takes the paragraph level and is drawn on the paragraph side
  of the letter before it. A ZWJ or ZWNJ moves the same way, and the letter before it still joins to it, because
  shaping splits a font run by script, not by direction. None of these characters has an advance, so no other glyph
  moves. (#165)
- A character that rule X9 removes at the start of a paragraph now takes the paragraph level, as UAX #9 section 5.2
  says. Rules X2 to X5 gave an RLE, LRE, RLO or LRO there the level that it pushes, so in RLE + `abc` in a
  left-to-right paragraph `BidiParagraph.Levels` gave the RLE level 1, not 0. (#165)
- `TextLayout` and `TextMeasurer` apply rule L1 of the bidi algorithm to each line, as UAX #9 says, not to the whole
  text as one line. The whitespace, isolate controls and characters that rule X9 removes at the end of a wrapped line
  that is not the last kept their resolved level, so they were drawn inside the line, not at its end in the paragraph
  direction. In `"ab"` + U+00AD + `"cd ef"` in a right-to-left paragraph, wrapped after the soft hyphen, the soft hyphen
  was drawn after the b, not at the left end of the line. A space at the end of a wrapped line moves the same way when
  the line keeps it, as with `WordBreaking.BreakAll`. Each line now has the levels that `BidiParagraph.GetVisualRuns`
  gives it. Shaping still takes the levels of the whole text, so no glyph takes another form. A character that rule X9
  removes at the start of a line, such as a ZWJ after the space where the line wraps, is drawn in the run of the
  character after it, where `BidiParagraph.GetVisualRuns` puts a joiner. It kept the level of the character before it
  in the text, which ends the line before, so in `"اب "` + ZWJ + `"cd"` in a right-to-left paragraph, wrapped after
  the space, the ZWJ was drawn after the d, not before the c. (#171)
- `TextJustification` gives no padding to the whitespace at the end of a wrapped line, or to the last glyph before it,
  in either paragraph direction. It padded every glyph but the one drawn last. In a right-to-left paragraph, rule L1
  draws a space that the line keeps at its end, as with `WordBreaking.BreakAll`, at the left end of the line, so that
  space took padding and left a gap at the start of the line. With `TextJustification.InterCharacter` in a
  left-to-right paragraph, the letter before that space took padding. (#171)
- `TextLayout` no longer throws `ArgumentOutOfRangeException` when a line wraps at a space that a font ligates with the
  line feed after it. The line feed had no glyph, so the mandatory break after it added a line with no glyph, and the
  bidi reordering read its first glyph. (#171)
- A wrapped line no longer keeps a trailing space that follows a character outside the Basic Multilingual Plane, such as
  an emoji or a mathematical letter. The line break enumerator measured the text before a break through UTF-16 indexes as
  if they were code point indexes, so after such a character it stopped one position too far and `TextLayout` left the
  space on the line, in its measured bounds, where it trims the space after any other character. The measure of a break
  after a mandatory break also stops before the whole of CR LF, and before NL (U+0085), as it does before the other
  line terminators. It kept the CR and the NL. (#153)
- The `OS/2` table reader reads `ulCodePageRange1` and `ulCodePageRange2` as 32-bit values. It read 16 bits each, so the
  `sxHeight`, `sCapHeight`, `usDefaultChar`, `usBreakChar`, `usMaxContext`, `usLowerOpticalPointSize` and
  `usUpperOpticalPointSize` of a version 2 or later table were read 4 bytes off. Nothing used them until the font
  descriptor metrics. It also skips the fields that the length of a truncated table does not cover, where it read the
  bytes of the next table. (#157)
- The bidi algorithm removes the characters of class BN, such as U+00AD, U+200C and U+200D, in text that has no
  embedding or isolate controls. Before, it removed them only when such a control was present, so a mark after a BN
  character was typed from the BN character and could resolve to the wrong level. (#152)
- A TrueType or CFF font with no `OS/2` table loads. On macOS these are AppleGothic and AppleMyungjo, which threw
  `MissingFontTableException` for `OS/2` on first use. As in HarfBuzz 15.0.0, the ascender, descender and line gap come
  from `hhea`, and `head.macStyle` gives the weight (400 or bold 700), the width (100%, condensed 75% or expanded
  125%) and the slope. The subscript and superscript sizes are 10/12 em, their y offsets 1/5 em, the strikeout
  thickness 1/18 em and the strikeout position half the ascender (#148).
- A cursive attachment joins a glyph to the next glyph that the lookup flags and the mark filtering set do not skip,
  as HarfBuzz 15.0.0 does. Before, it joined only the glyph right after it, so a mark between two Arabic letters
  broke the cursive chain in a lookup with IgnoreMarks. (#146, #147)
- GSUB and GPOS lookups match their glyphs across ZWJ, ZWNJ and the other default-ignorable characters where HarfBuzz
  15.0.0 does. Such a character between the matched glyphs is skipped unless the lookup matches it there. GSUB skips
  ZWNJ only in the backtrack and the lookahead, GPOS always skips it, and both skip ZWJ unless the feature keeps it in
  its input. As in HarfBuzz, each shaper says which features keep the joiners: every shaper keeps both in `mark` and
  `mkmk`, the Arabic shaper keeps ZWJ in its forms and its ligating features, the Indic and Khmer shapers keep both in
  their basic and presentation features, and the Myanmar and universal shapers keep ZWJ in theirs. Pair, cursive,
  mark-to-base, mark-to-ligature and mark-to-mark positioning skip the same characters, and a mark's offset leaves out
  the advance of a default-ignorable character between the mark and its base. In Dubai, yeh ZWJ yeh now takes the
  forms and the cursive offset of yeh yeh. In Indic text, a pre-base matra no longer moves after a halant that ZWJ
  follows. (#117)
- GSUB and GPOS lookups apply where HarfBuzz 15.0.0 applies them. A lookup starts at the first glyph that its flags
  do not skip, where it used to apply to a first glyph that its flags or mark filtering set skip (#120). A chained
  context positioning lookup counts the sequence index of a nested lookup over the glyphs that are not skipped (#118).
  Mark-to-mark attachment finds the second mark with the mark attachment type and the mark filtering set of the
  lookup, so a mark outside the set no longer takes the attachment (#119). A reverse chaining substitution that a
  contextual lookup calls makes no substitution (#121). A cursive chain keeps its first glyph on the baseline, or its
  last glyph when the lookup has the RightToLeft flag, and a chain of more than two glyphs adds up the offsets of all
  of them in either direction (#139).
- A font with no `glyf`, `CFF ` or `CFF2` outline table is absent from `SystemFonts`. On macOS this is PingFang, which
  keeps its outlines in Apple's `hvgl` table. Before, the font was listed and threw `MissingFontTableException` when it
  was first used. `FontCollection.Add` and `FontCollection.AddCollection` throw `InvalidFontFileException` for such a
  font when it is added, and not later when it is used. (#136)
- A glyph at or past `hhea.numberOfHMetrics` takes the last advance width in `hmtx`, as the OpenType spec says.
  Before, it took the advance of glyph 0, so a font whose `.notdef` advance differs from the advance that its later
  glyphs share gave those glyphs the `.notdef` advance. `vmtx` and `vhea.numOfLongVerMetrics` had the same fault.
  `HVAR` and `VVAR` deltas now apply to the right advance. (#137)
- A CFF2 font with a malformed variation store loads, where a bad store used to fail the whole load. A glyph with a
  `blend` operator fails only when the region count it needs cannot be read. A wrong store length or a malformed region
  list does not matter, and a malformed subtable fails only the glyphs that use it. A store with a bad header counts as
  absent. (#124)
- `FontMetrics.TryGetGlyphMetrics` reports the text decorations that the caller passed. Before, a glyph reported the
  decorations of whichever caller asked for it first. (#106)
- Letters on both sides of a `TextRun` boundary join as in one run: each run is shaped with up to five characters of
  the text around it as context, as a HarfBuzz caller does. No GSUB lookup applies across the boundary. (#109)
- Default-ignorable characters such as ZWJ, ZWNJ, the Mongolian free variation selectors and the vowel separator are
  drawn with the glyph of U+0020 and no advance after shaping, or left out when the font has no U+0020, as in
  HarfBuzz. SOFT HYPHEN, COMBINING GRAPHEME JOINER and the selectors no longer take their own advance. A character
  that GSUB substituted keeps its glyph. Line breaking does not change. The Hangul fillers and the shorthand format
  controls keep their own glyph and advance, as in HarfBuzz. (#110)
- The universal shaper finds syllables from the HarfBuzz 15.0.0 categories, as HarfBuzz does. A combining grapheme
  joiner, a ZWJ, or a ZWNJ before a mark stays in the syllable around it. A vowel sign that goes before its base
  moves in front of a space, a punctuation mark or a symbol before it, as in a HarfBuzz symbol cluster. A letter that
  a reordering moves to the place of a ZWJ or ZWNJ keeps its advance. (#108)
- In a font whose GSUB table has no `thai` script, Thai marks use the private use glyphs of Windows and Mac Thai fonts
  where they would clash with their base or another mark, as in HarfBuzz. (#111)
- The universal shaper gives the syllables of every script `isol`, `init`, `medi` or `fina` by their place in a run
  of syllables, as HarfBuzz does. Before, only the scripts whose letters join got these features. (#111)
- Two signs moved in front of a dotted circle each keep their advance. (#111)
- The Khmer basic features run in one stage, in the order of the lookup list, as in HarfBuzz. (#111)
- Khmer has a shaper of its own, as in HarfBuzz, in place of the Indic shaper. Its syllables come from the Khmer
  grammar of HarfBuzz 15.0.0, which the Unicode trie generator compiles. A ROBAT after a vowel sign starts a broken
  cluster with a dotted circle. Before any lookup, a vowel sign that goes before the base and then COENG RO move in
  front of it, and the glyphs after COENG RO take `cfar`, so a second subscript or a two-part vowel after COENG RO
  gets its contextual form. The 1350 Khmer syllables of `Khmer.harfbuzz.json` all match HarfBuzz. The Indic shaper
  no longer applies `cfar`, which only Khmer uses. (#114)
- The Indic shaper takes U+2015 HORIZONTAL BAR, U+2022 BULLET and U+25FB to U+25FE, the medium squares, as bases, as
  it does the dotted circle. A sign after one of them no longer gets a dotted circle of its own. (#116)
- The cluster reference covers a sign before and after a virama with no letter before them, in Devanagari and
  Balinese. The Indic and the universal shaper give the clusters and the one dotted circle that HarfBuzz gives. (#115)
- GPOS pair positioning finds the second glyph past the glyphs that the lookup flags skip, so a lookup that ignores
  marks kerns the letters on both sides of a mark. GPOS mark-to-mark attaches a mark to a mark of the same base, as
  in HarfBuzz. A GPOS mark moves with a base that the `kern` table moved. (#111)
- Mongolian in Mongolian Baiti shapes as in HarfBuzz. The format characters that ArabicShaping.txt lists as joining
  type U, such as U+180E and U+0600, keep it. A context subtable that matches ends its lookup, even when it has no
  substitution records. A lookup skips the marks outside its GDEF mark filtering set, whose offsets are now read as
  32-bit. Reverse chaining substitution runs from the last glyph to the first, follows the lookup flags, and
  substitutes the one glyph at its Coverage index. A glyph that it has no substitute for stays. (#111)
- Chained context and reverse chaining lookups match a backtrack of two or more glyphs from the glyph nearest to the
  input, as the OpenType specification orders it. Before, they matched it in the reverse order.
- Adlam, Chorasmian, Hanifi Rohingya, Mandaic, Manichaean, Mongolian, N'Ko, Old Uyghur, Phags-pa, Psalter Pahlavi
  and Sogdian use the universal shaper, which now joins their letters. Phags-pa letters had no joining type. (#102)
- In the universal shaper, a sign after a space, a digit, a punctuation mark or a symbol takes that character as its
  base. The dotted circle of a broken cluster goes before the sign in the Indic and universal shapers. Every shaper
  applies `abvm` and `blwm`, and applies `dist` to horizontal text only, and the universal shaper applies `haln`.
  Text such as U+1B34 U+1B44 no longer throws. The Myanmar shaper no longer draws the dotted circle of a lone vowel
  sign E on top of the sign. (#102)
- Hebrew is positioned with GPOS only when the GPOS table has the `hebr` script. Otherwise it is kerned with the `kern`
  table and its marks are placed without GPOS, as in HarfBuzz. (#102)
- In a font without GPOS, a mark of a ligature is placed on its own component. GSUB gives the marks of a ligature their
  component as HarfBuzz does. (#102)
- Thai SARA AM and Lao AM split into their mark and vowel, and the mark moves before the marks above the base. (#102)
- Arabic in a font without the GSUB joining forms uses the presentation forms of the font and their ligatures, as
  HarfBuzz does. (#102)
- A glyph shared by several code points, such as U+00A0 and U+0020 on the space glyph or the .notdef glyph of missing
  characters, reports the code point that the text holds. Before, it reported whichever code point the font met first,
  which also changed line breaking at a no-break space and whether a missing character was drawn. (#105)
- Text in N'Ko, Lao, Vai, Yi, Hiragana and Katakana or Hiragana uses the `nko `, `lao `, `vai `, `yi  ` and `kana`
  scripts of the font. Before, shaping looked for `nkoo`, `laoo`, `vaii`, `yiii`, `hira` and `hrkt`, which fonts do not
  use, and fell back to `DFLT`. Indic scripts try the version 3 tags such as `dev3` and `knd3` before the version 2 and
  old tags, and the Indic shaper treats a version 3 tag as new-spec. A test checks the tags of every script against
  HarfBuzz 15.0.0. (#98)
- A space that the font lacks (U+00A0, U+2000 to U+200A, U+202F, U+205F, U+3000) is drawn with the glyph of U+0020 and
  the width of that space, and U+2011 with the glyph of U+2010, as in HarfBuzz. Line breaking does not change. (#99)
- A Hebrew letter and point compose to the presentation form that the font has when the font has no GPOS `mark`
  feature for Hebrew. A meteg or a mark below the base moves before a sheva or hiriq that follows a patah or qamats. (#99)
- The shaper of each script runs in a font without a GSUB table, so Hangul jamo compose and syllables decompose there.
  The Indic shaper also reorders each syllable there, and gives a broken syllable a dotted circle.
  A Hangul run that does not start the text composes and decomposes the correct glyphs. (#99)
- In a font without a GPOS table, a mark takes no advance and is placed on its base from the glyph boxes, as in
  HarfBuzz. A mark of Mongolian, N'Ko, Phags-pa, Mandaic, Manichaean or Psalter Pahlavi text only loses its advance.
  With a GPOS table and no GDEF glyph classes, the glyph of a non-spacing mark takes no advance. (#99)
- The `kern` table of a font kerns as in HarfBuzz. Each glyph of a pair takes half of the kerning and the second
  glyph moves, a pair is two glyphs with nothing but marks between them, and right-to-left text looks for the pair
  in the order of the line. Only text of the default, Arabic, Hebrew and Hangul shapers is kerned, and only when the
  GPOS table has no `kern` feature for the script. Before, the kerning moved the glyphs after the pair, and it also
  applied when the GPOS `kern` feature had no pair for the text. (#99)
- Text runs that have the same font position its glyphs once. Before, each text run applied the GPOS adjustments and
  the mark offsets of the font again. (#99)
- Dives Akuru and 29 more scripts use the universal shaper, as in HarfBuzz. (#99)
- The required feature of the chosen language system is applied to every glyph, as HarfBuzz does. GSUB applies it
  in the stage of the shaper feature with the same tag, or else in the first stage. `KerningMode.None` still turns off
  a required `kern` or `vkrn` feature, which HarfBuzz does not. (#93)
- When a font has no script for the text, shaping uses its `DFLT` script, else `dflt`, else `latn`, and applies no
  features when it has none of them. Before, the first script in the font was used. Vertical text takes `vert` from any
  script in the font when the chosen language system lacks it, as HarfBuzz does. (#94)
- `TextMeasurer` measures text from a layout at the zero origin, so `MeasureAdvance`, `MeasureSize` and the character
  advances and sizes no longer depend on `TextOptions.Origin`. Before, a large origin could make a measured extent one
  pixel larger. `MeasureBounds` and `TryMeasureCharacterBounds` still return absolute bounds, now the zero-origin
  bounds moved by the origin. (#96)
- Shaping uses one language system of a script, as HarfBuzz does: the language system tagged `dflt` when the script
  has one, and otherwise the default language system. A script with neither gets none of its features. Before, it
  applied the features of every language system together, so Latin text in fonts such as Noto Sans Ogham and
  Noto Sans Runic was kerned and got `locl` substitutions that HarfBuzz does not apply. This affects GSUB and GPOS. (#91)
- `TextMeasurer.MeasureAdvance` and `MeasureSize` no longer add a pixel when float error puts an extent just over a
  whole pixel. A one-em column at line spacing 1.5 now measures 150, not 151, in every vertical mode, and the same
  holds for horizontal line heights and advances. A real fractional extent still rounds up. (#90)
- GPOS lookups are applied in LookupList order across all the positioning features that are active on a glyph, as
  the OpenType specification requires and as HarfBuzz does. Each lookup is applied once, even when more than one active
  feature refers to it. A font whose lookup order differs from the old feature order can position differently. In
  DejaVu Sans, whose `mkmk` lookups come before its `mark` lookups, a second combining mark now attaches to the base,
  as it does in HarfBuzz. (#88)
- In `VerticalMixedLeftRight` and `VerticalMixedRightLeft`, `TextMeasurer.MeasureAdvance` no longer reports a column
  wider than the one laid out when it holds rotated glyphs. It now matches the width of the upright column. Rendering
  does not change. (#87)
- GSUB lookups are applied in LookupList order across all the features that are active in a shaping stage, as the
  OpenType specification requires. Before, each feature was applied in turn, in the order that the shaper planned
  it. A font whose `vrtr` lookup precedes its `liga` lookup now gives a rotated ligature its `vrtr` form in vertical
  mixed layout. A font whose lookup order differs from the old feature order can shape differently. (#85)
- In `VerticalMixedLeftRight` and `VerticalMixedRightLeft` layout, rotated glyphs sit on the CSS central baseline:
  the midpoint of the ascent and descent of the font is on the column centre, as in browsers. Before, a rotated glyph
  was off by half the line gap of the font. Fonts with no line gap do not change. (#50)
- The built-in encoding of a TrueType font program finds a code in a format 4 'cmap' subtable by binary search
  instead of a scan of every segment. (#79)
- A TrueType composite that places many components on high point numbers fails within the outline budget,
  instead of reading hundreds of millions of points. (#74)
- A CFF font program keeps at most 256 Font DICT records, the most that FDSelect can select. Before, 65,535
  empty Font DICTs in 65 KB of data made the program keep 6.36 MB. (#74)
- TrueType outlines in text layout no longer contain a zero-length line before each curve. (#80)
- Composite TrueType glyphs in text layout place a component by point numbers when the font asks for that,
  and scale a component offset when `SCALED_COMPONENT_OFFSET` is set. (#80)
- Hinted WOFF2 text matches the hinted TrueType font. The WOFF2 reader read the bounding box bitmap at the
  wrong length and gave some glyphs the instructions of other glyphs. (#80)
- Text layout of TrueType fonts keeps no per-thread state. (#80)
- **CFF glyph outlines.** Text layout draws these CFF glyphs correctly now: a glyph that uses a
  `flex`, `hflex`, `hflex1` or `flex1` operator, a glyph with fractional coordinates, and an accented glyph
  that an `endchar` with four arguments builds from two other glyphs. In a CID-keyed font, each glyph
  uses the subroutines and the FontMatrix of its own Font DICT. Layout draws a glyph at the size that its
  FontMatrix and the units per em of the `head` table give, so a FontMatrix other than 1/unitsPerEm
  changes the size. The arithmetic operators of a charstring take their operands in the right order.
- **Malformed CFF fonts.** A CFF table or glyph that is malformed makes layout throw
  `InvalidFontFileException`. Before, it threw several exception types, and a subroutine that called
  itself stopped the process with a stack overflow. An accented glyph whose `endchar` names a base or
  accent glyph that the font does not have draws without the two glyphs, as before. A charstring in a
  `CFF ` table with more than 48 arguments on its stack, the Type 2 limit, is malformed, and so is an
  outline of more than a million segments.
- **CID-keyed CFF fonts.** A CID-keyed font with an FDArray keeps its Private DICTs in the Font DICTs,
  so the font loads even when the Private entry of its Top DICT is out of range. Before, such a font made
  layout throw `InvalidFontFileException`.
- **Bounds of an empty CFF glyph.** A CFF glyph without an outline, such as a space, has a width and
  a height of 0 on every runtime. Before, the width was 1 on .NET 10 and later.
- **`vrt2` in vertical mixed layout.** A `vrt2` feature requested in `TextOptions.FeatureTags` is no
  longer applied to glyphs that are rotated in vertical mixed layout. Its glyphs are pre-rotated, so
  before, these glyphs were rotated twice. `vrt2` is still never applied by default. (#51)

### Removed

These members are removed in #123. Each entry names its replacement.

- `Font.IsBold` and `Font.IsItalic`: use `Font.Style` for the style that was asked for. Neither says what the face
  has, because a weight of 600 needs a threshold to be bold and no standard sets one.
- `Font(Font prototype, FontStyle style)`, `Font(Font prototype, float size)` and
  `Font(Font prototype, float size, FontStyle style)`: use `prototype.WithStyle(style)`, `prototype.WithSize(size)`,
  or `prototype.WithSize(size).WithStyle(style)`.
- `Font(FontFamily family, float size)` and `Font(FontFamily family, float size, FontStyle style)`: use
  `Font(FontFamily family, float size, FontStyle style = default)`. Code that calls either one still compiles.
- `FontFamily.CreateFont(float size)` and `FontFamily.CreateFont(float size, FontStyle style)`: use
  `FontFamily.CreateFont(float size, FontStyle style = default)`. Code that calls either one still compiles.

- `GlyphRendererParameters.Font` (a `string`): use `GlyphRendererParameters.FontMetrics`. For the name, read
  `FontMetrics.Description.FontNameInvariantCulture`.
- `GlyphRendererParameters.FontStyle`: use `GlyphRendererParameters.FontMetrics`. For the style of the face, read
  `FontMetrics.Description.StyleRange`.
- `FontDescription.Style`: use `FontDescription.StyleRange`, which holds the range of styles that the face covers.
- `FontFamily.GetAvailableStyles()`: use `FontFamily.Faces`, and read the `Description.StyleRange` of each face.
- `FontFamily.TryGetMetrics(FontStyle style, out FontMetrics? metrics)`: use `FontFamily.MatchFace(FontStyle style)`,
  which returns the best face and never fails for a family that has a face.
- `FontStyle.Regular = 0`, `Bold = 1`, `Italic = 2` and `BoldItalic = 3` as members of the flags enum: they are now
  static properties of the `FontStyle` struct with the same names.

## [0.1.0] - 2026-10-26

### Added

- **Myanmar shaper.** Myanmar text now has its own shaper, which follows the Microsoft
  OpenType specification for Myanmar. It splits text into syllables, moves the kinzi after the base,
  and moves medial RA and vowel sign E before it. A broken syllable gets a dotted circle.
  Before, Myanmar text had no script-specific processing, so these marks stayed in logical order.
  The shaper uses the `mym2` script tag, and falls back to `mymr`. (#30)
- **CFF2 fonts.** Fonts with a `CFF2` outline table, such as variable OpenType/CFF2 fonts, now load
  and render. A face draws the default instance, where `blend` operators use their default
  values. The variation instances of such a font are described under "CFF2 variation instances". Before,
  loading such a font threw `NotSupportedException`. (#21)

### Changed

- **Rename.** The package and assembly are now `PinataLabs.Typography`.
  Every namespace from the original project is mapped 1:1 to `PinataLabs.Typography[.X]`.
  The type and member names do not change.
- **Retargeting.** The library targets `net8.0`, `net10.0` and `net11.0`.
  The old targets `netcoreapp3.1`, `netstandard2.1` and `netstandard2.0` are removed.
  The package no longer depends on `System.Memory`, `System.Buffers`,
  `System.Numerics.Vectors` or `System.Runtime.CompilerServices.Unsafe`.
- **AppContext switch rename.** The switch that disables native system font enumeration
  is now `Switch.PinataLabs.Typography.DoNotUseNativeSystemFontsEnumeration`.
  The original project's switch name has no effect.
- **No strong naming.** The assembly is not strong-named. Its public key token is null,
  so code that references it by the old strong name must be rebuilt.
- **Text run end.** `TextRun.End` is now always exclusive. A run whose `End` is one less
  than the text length no longer covers the last character, which now uses the default font.
  Code that set `End` to `length - 1` to work around the old behaviour must set it to `length`. (#22)
- **Slash line breaks.** When a line must wrap and a word contains `/`, the line breaks at an
  earlier space if there is one, not after the slash. A URL now moves to the next line whole.
  A single long word with no earlier break opportunity still breaks after the slash. (#35)
- **Build layout.** The MSBuild settings now live only in the `Directory.Build.props` files,
  and `build/msbuild` and the `SharedInfrastructure` shared project are gone. Build output uses
  the SDK artifacts layout: `artifacts/bin/<Project>/<config>_<tfm>/` and `artifacts/package/<config>/`.
  This does not change the package.
- **Hinting concurrency.** TrueType hinting for one font now runs one glyph at a time.
  Threads that hint the same font wait for each other. (#27)
- **`TextDirection` sets the base direction only.** `LeftToRight` and `RightToLeft` set the
  paragraph direction, as CSS `direction` does. The bidirectional algorithm still runs, so `"abc"`
  with `RightToLeft` stays `abc` and no longer comes out as `cba`. Unicode direction controls now
  work with a fixed direction. `TextAlignment.Start` and `End` follow the paragraph direction. (#40)

### Fixed

- **Tab width.** `TextOptions.TabWidth` now takes effect for fonts that have no glyph for U+0009.
  A tab is `TabWidth` times the advance of the space glyph, in horizontal and vertical layout.
  `-1` still uses the font's tab glyph advance. A font with no space glyph uses a quarter of
  the em as the space width. (#39)
- **Vertical mixed layout.** A `Tr` (transform-rotate) character is laid out upright only when the font
  has a vertical form for it, from the `vert` feature or a cmap presentation form. Other substitutions,
  such as `ccmp` or `locl`, no longer make it upright. A `Tr` character with no vertical form is rotated and
  shaped with the horizontal features, including `kern`. (#49)

### Removed

These public members existed only for the removed targets. They were type forwarders
that the shared-infrastructure polyfills added to the assembly. They forwarded the
`System.*` types to the runtime, which still supplies them on every new target.
Your code can use them from the runtime as before; only the forwarders in this
assembly are gone. The names use the PublicAPI file format.

`System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute`
(forwarded on `netcoreapp3.1`, `netstandard2.1` and `netstandard2.0`):

```text
System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute
System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute.ExcludeFromCodeCoverageAttribute() -> void
```

`System.HashCode` (forwarded on `netcoreapp3.1` and `netstandard2.1`):

```text
System.HashCode
System.HashCode.Add<T>(T value) -> void
System.HashCode.Add<T>(T value, System.Collections.Generic.IEqualityComparer<T>? comparer) -> void
System.HashCode.HashCode() -> void
System.HashCode.ToHashCode() -> int
override System.HashCode.Equals(object? obj) -> bool
override System.HashCode.GetHashCode() -> int
static System.HashCode.Combine<T1, T2, T3, T4, T5, T6, T7, T8>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) -> int
static System.HashCode.Combine<T1, T2, T3, T4, T5, T6, T7>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) -> int
static System.HashCode.Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) -> int
static System.HashCode.Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) -> int
static System.HashCode.Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4) -> int
static System.HashCode.Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3) -> int
static System.HashCode.Combine<T1, T2>(T1 value1, T2 value2) -> int
static System.HashCode.Combine<T1>(T1 value1) -> int
```

`System.MathF` (forwarded on `netcoreapp3.1` and `netstandard2.1`; `BitDecrement`, `BitIncrement`,
`CopySign`, `FusedMultiplyAdd`, `ILogB`, `Log2`, `MaxMagnitude`, `MinMagnitude` and `ScaleB`
on `netcoreapp3.1` only):

```text
System.MathF
const System.MathF.E = 2.7182817 -> float
const System.MathF.PI = 3.1415927 -> float
static System.MathF.Abs(float x) -> float
static System.MathF.Acos(float x) -> float
static System.MathF.Acosh(float x) -> float
static System.MathF.Asin(float x) -> float
static System.MathF.Asinh(float x) -> float
static System.MathF.Atan(float x) -> float
static System.MathF.Atan2(float y, float x) -> float
static System.MathF.Atanh(float x) -> float
static System.MathF.BitDecrement(float x) -> float
static System.MathF.BitIncrement(float x) -> float
static System.MathF.Cbrt(float x) -> float
static System.MathF.Ceiling(float x) -> float
static System.MathF.CopySign(float x, float y) -> float
static System.MathF.Cos(float x) -> float
static System.MathF.Cosh(float x) -> float
static System.MathF.Exp(float x) -> float
static System.MathF.Floor(float x) -> float
static System.MathF.FusedMultiplyAdd(float x, float y, float z) -> float
static System.MathF.IEEERemainder(float x, float y) -> float
static System.MathF.ILogB(float x) -> int
static System.MathF.Log(float x) -> float
static System.MathF.Log(float x, float y) -> float
static System.MathF.Log10(float x) -> float
static System.MathF.Log2(float x) -> float
static System.MathF.Max(float x, float y) -> float
static System.MathF.MaxMagnitude(float x, float y) -> float
static System.MathF.Min(float x, float y) -> float
static System.MathF.MinMagnitude(float x, float y) -> float
static System.MathF.Pow(float x, float y) -> float
static System.MathF.Round(float x) -> float
static System.MathF.Round(float x, System.MidpointRounding mode) -> float
static System.MathF.Round(float x, int digits) -> float
static System.MathF.Round(float x, int digits, System.MidpointRounding mode) -> float
static System.MathF.ScaleB(float x, int n) -> float
static System.MathF.Sign(float x) -> int
static System.MathF.Sin(float x) -> float
static System.MathF.Sinh(float x) -> float
static System.MathF.Sqrt(float x) -> float
static System.MathF.Tan(float x) -> float
static System.MathF.Tanh(float x) -> float
static System.MathF.Truncate(float x) -> float
```

### Fixed

#### Line breaking and layout

- `TextOptions.TextRuns` is now normalised before layout. `Start` and `End` are clamped to the grapheme
  count, and runs that are empty after clamping are dropped. Overlapping and nested runs no longer throw
  or lose the outer run's font: the run later in the list wins for the overlap and the earlier run
  continues after it. (#23)

- A number is no longer split between digits when a comma, colon or other punctuation
  appears earlier in the text. For example, `(1999)` stays together in "Super, Smash Bros (1999)". (#28)
- `WordBreaking.BreakWord` no longer splits a token after a colon when the token fits on the next line. (#28)
- `WordBreaking.BreakAll` with a wrapping length narrower than the first glyph no longer throws
  `ArgumentOutOfRangeException`. (#35)
- Text with a long run of leading spaces before a long word no longer throws during layout. (#35)
- A line that exactly fills the wrapping length and is followed by a newline no longer gets
  an extra blank line. Consecutive newlines now give the correct number of blank lines. (#35)
- A mandatory newline no longer stops an earlier word on the same line from wrapping. (#35)
- In horizontal layout, CJK brackets such as `【】「」` are no longer drawn in their vertical forms. (#34)
- In vertical layout, upright glyphs are centred in the column. Kana, `、` and `ー` were off-centre. (#34)
- The default shaper now checks the correct glyph range when it decides whether to apply `vert`. (#34)
- Fonts that have no `vert` feature still get vertical presentation forms from the cmap in vertical layout. (#34)
- Right-to-left text with `TextAlignment.Start` and a `WrappingLength` is aligned to the right edge
  of the wrapping box. It was at the left edge. (#42)

#### Shaping and font fallback

- A fallback font is shaped with its own tables, not with the tables of the primary font.
  Kannada and Khmer fallback text now shapes the same as when the font is the primary font. (#31)
- The universal shaper no longer throws `NullReferenceException` for some scripts, such as
  Tai Viet and Sinhala, when the text does not start at the beginning of a run. (#31)
- GPOS mark attachment (lookup types 4, 5 and 6) no longer throws `NullReferenceException`
  when a font leaves an anchor empty. The attachment is skipped. (#29)
- A mark array with an empty anchor offset is read correctly. It no longer throws
  "anchorFormat identifier is invalid". (#29)

#### Hinting

- Rendering text from several threads with `HintingMode.Standard` no longer throws errors
  from the TrueType interpreter. (#27)
- A hint program that fails (for example, by reading past the end of the CVT) no longer throws.
  That glyph is drawn without hinting. (#27)

#### Malformed fonts

- A corrupt cmap format 4 subtable no longer throws `IndexOutOfRangeException`.
  The glyph is reported as not found. (#26)
- A font that declares CFF outlines but has no CFF or CFF2 table is rejected at load time with
  `InvalidFontFileException`, not a `NullReferenceException` at first use. (#26)
- Corrupt GPOS pair adjustment data (lookup type 2, format 1) no longer throws `IndexOutOfRangeException`. (#26)
- Composite glyphs that refer to themselves, or that form a cycle, no longer cause a stack overflow.
  Composite nesting is limited to 16 levels, and components with an out-of-range glyph id are ignored. (#26)
