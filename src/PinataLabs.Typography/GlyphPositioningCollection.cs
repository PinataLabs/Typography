// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Represents a collection of glyph metrics that are mapped to input codepoints.
/// </summary>
internal sealed class GlyphPositioningCollection : IGlyphShapingCollection
{
    /// <summary>
    /// Contains a map the index of a map within the collection, non-sequential codepoint offsets, and their glyph ids, point size, and mtrics.
    /// </summary>
    private readonly List<GlyphPositioningData> glyphs = [];

    // The glyphs before and after the run that the table positions. GPOS neither adds nor removes glyphs.
    private int runStart;
    private int glyphsAfterRun;
    private readonly Dictionary<LookupSubTable, MarkBaseSearch> markBaseSearches = [];
    private GlyphFeatureAssigner featureAssigner;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphPositioningCollection"/> class.
    /// </summary>
    /// <param name="context">The shaping context of the glyphs whose text run has none of its own.</param>
    public GlyphPositioningCollection(ShapingContext context) => this.Context = context;

    /// <inheritdoc />
    public int Count => this.glyphs.Count;

    /// <inheritdoc />
    public ShapingContext Context { get; }

    /// <inheritdoc />
    public int RunStart => this.runStart;

    /// <inheritdoc />
    public int RunEnd => this.glyphs.Count - this.glyphsAfterRun;

    /// <inheritdoc />
    public int NestingLevel { get; set; }

    /// <inheritdoc />
    public int OperationsLeft { get; set; } = AdvancedTypographicUtils.GetMaxAllowableShapingOperationsCount(0);

    /// <inheritdoc />
    public bool ShapingFailed { get; set; }

    /// <inheritdoc />
    public bool AreRunOrientationsResolved { get; private set; } = true;

    /// <summary>
    /// Gets a value indicating whether a pass of <see cref="FallbackUnit.Character"/> can draw more of the text: a
    /// fallback font did not take a grapheme cluster whole, and has a glyph for one of its missing characters or shares
    /// a cluster of it with the font of the text.
    /// </summary>
    public bool NeedsCharacterFallback { get; private set; }

    /// <inheritdoc />
    public GlyphShapingData this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => this.glyphs[index].Data;
    }

    /// <summary>
    /// Sets the run that the lookups apply to, as <see cref="RunStart"/> and <see cref="RunEnd"/> give it.
    /// </summary>
    /// <param name="start">The zero-based index of the first glyph of the run.</param>
    /// <param name="count">The number of glyphs of the run.</param>
    public void SetRun(int start, int count)
    {
        this.runStart = start;
        this.glyphsAfterRun = this.glyphs.Count - start - count;
        this.markBaseSearches.Clear();
        this.NestingLevel = 0;
        this.OperationsLeft = AdvancedTypographicUtils.GetMaxAllowableShapingOperationsCount(count);
        this.ShapingFailed = false;
    }

    /// <summary>
    /// Puts the glyphs of a run in reverse order. Each glyph keeps its offset, and a mark still points to its base,
    /// which <see cref="Tables.General.Kern.KerningTable"/> reads after GPOS.
    /// </summary>
    /// <param name="start">The zero-based index of the first glyph of the run.</param>
    /// <param name="count">The number of glyphs of the run.</param>
    public void ReverseGlyphs(int start, int count)
    {
        this.glyphs.Reverse(start, count);
        int last = start + count - 1;
        for (int i = start; i <= last; i++)
        {
            GlyphShapingData data = this.glyphs[i].Data;
            if (data.MarkAttachment >= start && data.MarkAttachment <= last)
            {
                data.MarkAttachment = start + last - data.MarkAttachment;
            }
        }
    }

    /// <summary>
    /// Gets the searches of a subtable for the base of a mark in the run, which its next search continues.
    /// </summary>
    /// <param name="subTable">The mark to base or mark to ligature subtable.</param>
    /// <returns>The searches, which start over in each run.</returns>
    public MarkBaseSearch GetMarkBaseSearch(LookupSubTable subTable)
    {
        if (!this.markBaseSearches.TryGetValue(subTable, out MarkBaseSearch? search))
        {
            search = new() { Until = int.MaxValue };
            this.markBaseSearches.Add(subTable, search);
        }

        return search;
    }

    /// <summary>
    /// Gets the metrics that the font gives the glyph at the index. All the texts in the font share them, so they have
    /// neither the text run of the glyph nor the advances and the offset that positioning gives it.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <returns>The metrics.</returns>
    public GlyphMetrics GetMetrics(int index) => this.glyphs[index].Metrics[0];

    /// <summary>
    /// Makes the metrics of the positioned glyph at the index, with its character and its text run.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <returns>The metrics, which belong to the caller.</returns>
    public GlyphMetrics CloneMetrics(int index) => this.glyphs[index].CloneMetrics()[0];

    /// <summary>
    /// Gets the advance of the positioned glyph at the index along a horizontal line.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <returns>The advance, in font units.</returns>
    public int GetAdvanceWidth(int index) => this.glyphs[index].AdvanceWidth;

    /// <summary>
    /// Gets the offset of the positioned glyph at the index from the place that the advances give it.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <returns>The offset, in font units.</returns>
    public Vector2 GetOffset(int index) => this.glyphs[index].DrawOffset;

    /// <summary>
    /// Gets the size of a unit of the font that draws the glyph at the index, in inches: the layout scales font units by the
    /// point size over 72 times the units per em. Glyphs of two fonts in one cluster have units of different sizes.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <returns>The size along and across the line.</returns>
    public Vector2 GetUnitSize(int index) => new Vector2(this.glyphs[index].PointSize) / this.GetMetrics(index).ScaleFactor;

    /// <inheritdoc />
    public void AddShapingFeatures(int index, int count, ReadOnlySpan<TagEntry> features)
        => this.featureAssigner.Add(this, index, count, features);

    /// <inheritdoc />
    public void AddShapingFeature(int index, TagEntry feature)
        => this.featureAssigner.Add(this.glyphs[index].Data, feature);

    /// <inheritdoc />
    public void EnableShapingFeature(int index, Tag feature)
        => this.featureAssigner.Set(this.glyphs[index].Data, feature, true);

    /// <inheritdoc />
    public void DisableShapingFeature(int index, Tag feature)
        => this.featureAssigner.Set(this.glyphs[index].Data, feature, false);

    /// <summary>
    /// Gets the index of the first glyph at each offset, for <see cref="TryGetGlyphMetricsAtOffset"/>. The index is valid
    /// until the glyphs change.
    /// </summary>
    /// <returns>The index of the first glyph at each offset that has glyphs.</returns>
    public Dictionary<int, int> GetFirstGlyphIndices()
    {
        Dictionary<int, int> indices = [];
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            indices.TryAdd(this.glyphs[i].Offset, i);
        }

        return indices;
    }

    /// <summary>
    /// Gets the glyph metrics at the given codepoint offset.
    /// </summary>
    /// <param name="offset">The zero-based index within the input codepoint collection.</param>
    /// <param name="firstGlyphIndices">The index of the first glyph at each offset, from <see cref="GetFirstGlyphIndices"/>.</param>
    /// <param name="pointSize">The font size in PT units of the font containing this glyph.</param>
    /// <param name="isDecomposed">Whether the glyph is the result of a decomposition substitution.</param>
    /// <param name="isInUprightRun">Whether the glyph was shaped in a run of upright glyphs.</param>
    /// <param name="clusters">The <see cref="GlyphShapingData.Cluster"/> of the glyph of each of <paramref name="metrics"/>. The glyphs at an offset can have different clusters, such as the two parts of a decomposed Thai sara am.</param>
    /// <param name="joinsNext">Whether the last glyph at the offset that is not transparent joins the letter after it in a cursive script.</param>
    /// <param name="metrics">
    /// When this method returns, contains the glyph metrics associated with the specified offset,
    /// if the value is found; otherwise, the default value for the type of the metrics parameter.
    /// This parameter is passed uninitialized.
    /// </param>
    /// <returns>The metrics.</returns>
    public bool TryGetGlyphMetricsAtOffset(int offset, Dictionary<int, int> firstGlyphIndices, out float pointSize, out bool isDecomposed, out bool isInUprightRun, out IReadOnlyList<int> clusters, out bool joinsNext, [NotNullWhen(true)] out IReadOnlyList<GlyphMetrics>? metrics)
    {
        List<GlyphMetrics> match = [];
        List<int> matchClusters = [];
        pointSize = 0;
        isDecomposed = false;
        isInUprightRun = false;
        joinsNext = false;
        if (firstGlyphIndices.TryGetValue(offset, out int first))
        {
            for (int i = first; i < this.glyphs.Count && this.glyphs[i].Offset == offset; i++)
            {
                GlyphPositioningData glyph = this.glyphs[i];

                // A reordering can move a glyph that was not decomposed into the place of one that was, such as a
                // sign before an inserted dotted circle. The glyphs at the offset still each take an advance.
                isDecomposed |= glyph.Data.IsDecomposed;
                isInUprightRun |= glyph.Data.IsInUprightRun;
                if (!ArabicShaper.IsTransparent(glyph.Data.CodePoint))
                {
                    joinsNext = glyph.Data.JoinsNext;
                }

                pointSize = glyph.PointSize;
                match.AddRange(glyph.CloneMetrics());
                matchClusters.AddRange(Enumerable.Repeat(glyph.Data.Cluster, glyph.Metrics.Length));
            }
        }

        clusters = matchClusters;
        metrics = match;
        return match.Count > 0;
    }

    /// <summary>
    /// Gets the offset and the <see cref="GlyphShapingData.Cluster"/> of each glyph. A glyph whose cluster is the index
    /// in the text of its own offset starts a cluster of the shaper, so a line can break before it. The glyph that a
    /// ligature makes of several characters is at the offset of the first, so none is at the others.
    /// </summary>
    /// <returns>The offsets and clusters.</returns>
    public HashSet<(int Offset, int Cluster)> GetOffsetsAndClusters()
    {
        HashSet<(int Offset, int Cluster)> pairs = [];
        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            pairs.Add((glyph.Offset, glyph.Data.Cluster));
        }

        return pairs;
    }

    /// <summary>
    /// Gets, for each offset that has glyphs, how many other characters their glyph took in, as a ligature takes in the
    /// characters after the first. Those characters have no glyph of their own, and so have the characters that a font
    /// deletes. A character that is deleted is in no count, so the two can be told apart. A glyph that is split in several
    /// keeps the count of the glyph it came from, so the offset takes the greatest of them and not the sum.
    /// </summary>
    /// <returns>The count for each offset that takes in other characters.</returns>
    public Dictionary<int, int> GetAbsorbedCodePointCounts()
    {
        Dictionary<int, int> counts = [];
        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            int absorbed = glyph.Data.CodePointCount - 1;
            if (absorbed > 0 && (!counts.TryGetValue(glyph.Offset, out int known) || absorbed > known))
            {
                counts[glyph.Offset] = absorbed;
            }
        }

        return counts;
    }

    /// <summary>
    /// Gets the <see cref="GlyphShapingData.SourceOffset"/> of each character that needs a fallback font: one that no
    /// font so far has a glyph for, other than a default-ignorable or a control character, and each default-ignorable
    /// character of the grapheme cluster of one.
    /// </summary>
    /// <returns>The offsets within the input codepoint collection.</returns>
    public HashSet<int> GetUnresolvedOffsets()
    {
        HashSet<int> offsets = [];
        HashSet<int> graphemes = this.GetUnresolvedGraphemes(null);
        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            if (NeedsFallback(glyph, graphemes) && !glyph.Data.IsInserted)
            {
                offsets.Add(glyph.Data.SourceOffset);
            }
        }

        return offsets;
    }

    /// <summary>
    /// Gets the grapheme clusters that have a glyph that needs a fallback font.
    /// </summary>
    /// <returns>The indices of the grapheme clusters in the text.</returns>
    public HashSet<int> GetUnresolvedGraphemes() => this.GetUnresolvedGraphemes(null);

    /// <summary>
    /// Replaces glyphs that no font so far has with the glyphs of a fallback font.
    /// </summary>
    /// <param name="font">The fallback font.</param>
    /// <param name="collection">The glyphs of the whole text, shaped with the fallback font.</param>
    /// <param name="unit">What the fallback font replaces.</param>
    /// <returns><see langword="true"/> if no glyph needs a fallback font any more; otherwise <see langword="false"/>.</returns>
    public bool TryUpdate(Font font, GlyphSubstitutionCollection collection, FallbackUnit unit)
    {
        this.AreRunOrientationsResolved &= collection.AreRunOrientationsResolved;
        Dictionary<int, GlyphPositioningData[]> replacements = unit == FallbackUnit.GraphemeCluster
            ? this.ReplaceClusters(font.FontMetrics, collection)
            : this.ReplaceCharacters(font.FontMetrics, collection);

        this.TakeLigatureProperties(replacements);

        List<GlyphPositioningData> updated = new(this.glyphs.Count);
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            if (replacements.TryGetValue(i, out GlyphPositioningData[]? replacement))
            {
                updated.AddRange(replacement);
            }
            else
            {
                updated.Add(this.glyphs[i]);
            }
        }

        this.glyphs.Clear();
        this.glyphs.AddRange(updated);
        this.TakeRunOrientations();
        return !this.glyphs.Exists(IsUnresolved);
    }

    /// <summary>
    /// Plans the glyphs that replace each grapheme cluster with a missing glyph that the fallback font draws whole, as a
    /// caller of HarfBuzz shapes the grapheme cluster in a buffer of that font. The characters that the font of the text
    /// has take the fallback font too. The glyphs of the fallback font keep their order and their offsets, and take the
    /// place of the first glyph that they replace. A ligature or a reordering of either font joins grapheme clusters into
    /// one span, which the fallback font takes whole or not at all. A span with a grapheme cluster that has no missing
    /// glyph waits for the pass of <see cref="FallbackUnit.Character"/>, as the font of the text draws that grapheme
    /// cluster, and so does a span that the fallback font lacks a glyph of.
    /// </summary>
    /// <param name="fontMetrics">The fallback font.</param>
    /// <param name="collection">The glyphs of the whole text, shaped with the fallback font.</param>
    /// <returns>The glyphs that replace each glyph, by index. An empty array removes the glyph.</returns>
    private Dictionary<int, GlyphPositioningData[]> ReplaceClusters(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        int[] spans = this.GetJoinedSpans(collection);
        HashSet<int> unresolved = this.GetUnresolvedGraphemes(null);
        HashSet<int> missingOffsets = [];
        Dictionary<int, GlyphPositioningData> places = [];
        HashSet<int> kept = [];
        for (int i = 0; i < spans.Length; i++)
        {
            // A grapheme cluster without a glyph of its own is in a ligature of the font of the text.
            if (!unresolved.Contains(i))
            {
                kept.Add(spans[i]);
            }
        }

        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            if (unresolved.Contains(glyph.Data.Grapheme))
            {
                places.TryAdd(spans[glyph.Data.Grapheme], glyph);
            }

            if (IsUnresolved(glyph))
            {
                missingOffsets.Add(glyph.Data.SourceOffset);
            }
        }

        Dictionary<int, List<GlyphPositioningData>> fallback = [];
        HashSet<int> lacking = [];
        HashSet<int> drawn = [];
        for (int i = 0; i < collection.Count; i++)
        {
            GlyphShapingData shape = collection.GetGlyphShapingData(i, out int offset);
            int span = spans[shape.Grapheme];
            if (!places.TryGetValue(span, out GlyphPositioningData? place))
            {
                continue;
            }

            if (kept.Contains(span))
            {
                this.NeedsCharacterFallback = true;
            }
            else if (this.TryCreateGlyph(fontMetrics, shape, offset, place.PointSize, shape.IsDecomposed, out GlyphPositioningData? glyph))
            {
                if (!fallback.TryGetValue(span, out List<GlyphPositioningData>? glyphs))
                {
                    fallback.Add(span, glyphs = []);
                }

                glyphs.Add(glyph);
                if (missingOffsets.Contains(shape.SourceOffset))
                {
                    drawn.Add(span);
                }
            }
            else
            {
                lacking.Add(span);
            }
        }

        // The pass of each character draws no more of a span that the fallback font has no missing character of.
        this.NeedsCharacterFallback |= lacking.Overlaps(drawn);
        Dictionary<int, GlyphPositioningData[]> replacements = [];
        HashSet<int> placed = [];
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            int span = spans[this.glyphs[i].Data.Grapheme];
            if (!lacking.Contains(span) && fallback.TryGetValue(span, out List<GlyphPositioningData>? glyphs))
            {
                replacements.Add(i, placed.Add(span) ? [.. glyphs] : []);
            }
        }

        return replacements;
    }

    /// <summary>
    /// Gives each grapheme cluster the span that it is in, as the index of the first grapheme cluster of the span. A
    /// cluster of either collection joins the grapheme clusters of its glyphs. A grapheme cluster whose first character
    /// has no glyph of its own in a collection joins the one before it, as a ligature took that character. The rest of
    /// the grapheme cluster may still have glyphs there, as ZWNJ starts a cluster of its own.
    /// </summary>
    private int[] GetJoinedSpans(GlyphSubstitutionCollection fallback)
    {
        List<int> graphemeOffsets = fallback.GraphemeOffsets!;
        int[] spans = new int[graphemeOffsets.Count];
        for (int i = 0; i < spans.Length; i++)
        {
            spans[i] = i;
        }

        foreach (IGlyphShapingCollection collection in (ReadOnlySpan<IGlyphShapingCollection>)[this, fallback])
        {
            Dictionary<int, (int First, int Last)> clusters = [];
            HashSet<int> offsets = [];
            for (int i = 0; i < collection.Count; i++)
            {
                GlyphShapingData data = collection[i];
                offsets.Add(data.SourceOffset);
                clusters[data.Cluster] = clusters.TryGetValue(data.Cluster, out (int First, int Last) range)
                    ? (Math.Min(range.First, data.Grapheme), Math.Max(range.Last, data.Grapheme))
                    : (data.Grapheme, data.Grapheme);
            }

            foreach ((int first, int last) in clusters.Values)
            {
                Join(spans, first, last);
            }

            for (int i = 1; i < spans.Length; i++)
            {
                if (!offsets.Contains(graphemeOffsets[i]))
                {
                    Join(spans, i - 1, i);
                }
            }
        }

        // A grapheme cluster that follows a joined one is in the span of that one.
        for (int i = 1; i < spans.Length; i++)
        {
            spans[i] = spans[spans[i]];
        }

        return spans;

        static void Join(int[] spans, int first, int last)
        {
            for (int i = first + 1; i <= last; i++)
            {
                spans[i] = Math.Min(spans[i], i - 1);
            }
        }
    }

    /// <summary>
    /// Plans the glyphs that replace the glyphs that no font so far has with the glyphs that a fallback font gives the
    /// same character, for a grapheme cluster that no fallback font draws whole. The font of the text decided which
    /// glyphs the text has and in what order, so the new glyphs take the place of the glyphs they replace, wherever the
    /// shaper of that font put them. A default-ignorable character of a grapheme cluster with a
    /// missing glyph takes the fallback font once the fallback font draws the rest of the grapheme cluster, as a caller of
    /// HarfBuzz shapes the grapheme cluster in a buffer of that font, also when the font of the text has the character.
    /// When the fallback font lacks it too, it takes the .notdef of the fallback font, which
    /// <see cref="HideDefaultIgnorables"/> hides, or leaves out when the fallback font has no U+0020.
    /// </summary>
    /// <param name="fontMetrics">The fallback font.</param>
    /// <param name="collection">The glyphs of the whole text, shaped with the fallback font.</param>
    /// <returns>The glyphs that replace each glyph, by index. An empty array removes the glyph.</returns>
    private Dictionary<int, GlyphPositioningData[]> ReplaceCharacters(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        Dictionary<int, Character> characters = [];
        HashSet<int> graphemes = this.GetUnresolvedGraphemes(null);
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            if (NeedsFallback(this.glyphs[i], graphemes) && !characters.ContainsKey(this.glyphs[i].Data.SourceOffset))
            {
                characters.Add(this.glyphs[i].Data.SourceOffset, new Character());
            }
        }

        for (int i = 0; i < this.glyphs.Count; i++)
        {
            if (characters.TryGetValue(this.glyphs[i].Data.SourceOffset, out Character? character))
            {
                character.Indices.Add(i);
            }
        }

        for (int i = 0; i < collection.Count; i++)
        {
            if (characters.TryGetValue(collection[i].SourceOffset, out Character? character))
            {
                character.Fallback.Add(collection[i]);
            }
        }

        Dictionary<int, GlyphPositioningData[]> replacements = [];
        List<Character> ignorables = [];
        foreach (Character character in characters.Values)
        {
            if (this.glyphs[character.Indices[0]].Data.IsDefaultIgnorable)
            {
                ignorables.Add(character);
            }
            else
            {
                this.ReplaceCharacter(fontMetrics, character, replacements);
            }
        }

        HashSet<int> unreplaced = this.GetUnresolvedGraphemes(replacements);
        foreach (Character character in ignorables)
        {
            if (!unreplaced.Contains(this.glyphs[character.Indices[0]].Data.Grapheme)
                && this.TryCreateGlyphs(fontMetrics, character.Fallback, this.glyphs[character.Indices[0]], out GlyphPositioningData[] glyphs))
            {
                replacements.Add(character.Indices[0], glyphs);
                for (int i = 1; i < character.Indices.Count; i++)
                {
                    replacements.Add(character.Indices[i], []);
                }
            }
        }

        return replacements;
    }

    // The orientation of a Tr glyph depends on whether its font has a vert form, so a glyph that a fallback font draws can
    // have another orientation than the rest of its grapheme cluster. A caller of HarfBuzz takes one orientation for each
    // grapheme cluster, so each glyph takes that of the first glyph of its grapheme cluster here, a kept mark too when a
    // fallback font replaced its base. No glyph is positioned yet, so a glyph that turns takes its advance along the new line.
    private void TakeRunOrientations()
    {
        Dictionary<int, bool> uprightRuns = [];
        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            uprightRuns.TryAdd(glyph.Data.Grapheme, glyph.Data.IsInUprightRun);
            bool upright = uprightRuns[glyph.Data.Grapheme];
            if (glyph.Data.IsInUprightRun != upright)
            {
                glyph.Data.IsInUprightRun = upright;
                glyph.Data.Bounds = GetAdvanceBounds(glyph, upright);
            }
        }
    }

    // The bounds of a glyph that is not positioned yet hold its advance along the line only, which positioning changes.
    private static GlyphShapingBounds GetAdvanceBounds(GlyphPositioningData glyph, bool upright)
        => upright ? new(0, 0, 0, glyph.AdvanceHeight) : new(0, 0, glyph.AdvanceWidth, 0);

    private static bool IsMissing(GlyphPositioningData glyph) => glyph.Metrics[0].GlyphType == GlyphType.Fallback;

    // Whether the glyph needs a font that has it. HarfBuzz hides a default-ignorable character that the font lacks, so a
    // caller of HarfBuzz finds no missing glyph there, and a control character needs no font.
    private static bool IsUnresolved(GlyphPositioningData glyph)
        => IsMissing(glyph) && !glyph.Data.IsDefaultIgnorable && !CodePoint.IsControl(glyph.Data.CodePoint);

    // A caller of HarfBuzz takes a font for each grapheme cluster, so a default-ignorable character takes a fallback font
    // with the rest of its grapheme cluster, whether the font has it or not.
    private static bool NeedsFallback(GlyphPositioningData glyph, HashSet<int> unresolvedGraphemes)
        => glyph.Data.IsDefaultIgnorable ? unresolvedGraphemes.Contains(glyph.Data.Grapheme) : IsUnresolved(glyph);

    // The grapheme clusters that have an unresolved glyph, other than the glyphs that the replacements replace.
    private HashSet<int> GetUnresolvedGraphemes(Dictionary<int, GlyphPositioningData[]>? replacements)
    {
        HashSet<int> graphemes = [];
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            if (IsUnresolved(this.glyphs[i]) && replacements?.ContainsKey(i) != true)
            {
                graphemes.Add(this.glyphs[i].Data.Grapheme);
            }
        }

        return graphemes;
    }

    /// <summary>
    /// Gives the glyphs of a fallback font ligature ids that no glyph here has, as each font numbers its own ligatures. A
    /// glyph that no ligature of the fallback font skipped takes the ligature id and the component of the glyph whose
    /// place it takes, if a ligature of the font skipped that glyph: a mark then goes on the component of that ligature.
    /// </summary>
    /// <param name="replacements">The glyphs that replace each glyph, by index.</param>
    private void TakeLigatureProperties(Dictionary<int, GlyphPositioningData[]> replacements)
    {
        int lastLigatureId = 0;
        foreach (GlyphPositioningData glyph in this.glyphs)
        {
            lastLigatureId = Math.Max(lastLigatureId, glyph.Data.LigatureId);
        }

        foreach (KeyValuePair<int, GlyphPositioningData[]> replacement in replacements)
        {
            GlyphShapingData place = this.glyphs[replacement.Key].Data;
            foreach (GlyphPositioningData glyph in replacement.Value)
            {
                GlyphShapingData data = glyph.Data;
                if (data.LigatureId > 0)
                {
                    data.LigatureId += lastLigatureId;
                }
                else if (data.LigatureComponent == -1 && place.LigatureId > 0 && place.LigatureComponent > 0)
                {
                    data.LigatureId = place.LigatureId;
                    data.LigatureComponent = place.LigatureComponent;
                }
            }
        }
    }

    // Two glyphs of a character draw the same part when a shaper inserted both or neither, as it inserts a dotted circle,
    // split both or neither from a vowel sign, and they have the same code point, as each part of a split sign has its own.
    private static bool IsSamePart(GlyphShapingData glyph, GlyphShapingData other)
        => glyph.IsInserted == other.IsInserted
            && glyph.IsVowelSignPart == other.IsVowelSignPart
            && glyph.CodePoint == other.CodePoint;

    /// <summary>
    /// Plans the glyphs that replace the glyphs of one character. Each missing glyph takes the glyphs of the fallback font
    /// that draw the same part. The fallback font draws the whole character instead when it does not draw the missing
    /// parts alone, as when it keeps whole a vowel sign that the font split, or makes one glyph of a sign and of the dotted
    /// circle that the font drew. So it does when the font drew none of the character and the fallback font has glyphs of
    /// it left, as when it splits a sign that the font kept whole. Its glyphs then take the place of the last missing
    /// glyph, where a shaper puts a sign that it keeps whole, and the other glyphs of the character go. A dotted circle
    /// that the font drew stays, unless the fallback font draws its own, alone or in a ligature. A glyph that the fallback
    /// font lacks too stays for the next fallback font.
    /// </summary>
    /// <param name="fontMetrics">The fallback font.</param>
    /// <param name="character">The glyphs of the character here and in the fallback font.</param>
    /// <param name="replacements">The glyphs that replace each glyph, by index. An empty array removes the glyph.</param>
    private void ReplaceCharacter(FontMetrics fontMetrics, Character character, Dictionary<int, GlyphPositioningData[]> replacements)
    {
        // The font of the text decided whether the character has an inserted glyph, such as a dotted circle.
        List<int> indices = character.Indices;
        bool hasInserted = indices.Exists(i => this.glyphs[i].Data.IsInserted);
        bool hasOwn = indices.Exists(i => !this.glyphs[i].Data.IsInserted);
        List<GlyphShapingData> fallback = character.Fallback.FindAll(g => g.IsInserted ? hasInserted : hasOwn);
        List<GlyphShapingData> untaken = [.. fallback];
        Dictionary<int, List<GlyphShapingData>> parts = [];
        bool isWhole = false;
        foreach (int i in indices)
        {
            if (!IsMissing(this.glyphs[i]))
            {
                continue;
            }

            GlyphShapingData missing = this.glyphs[i].Data;

            // When the font drew another glyph of the same code point, as of a sign that a substitution split, the code
            // point does not tell which part is missing.
            List<GlyphShapingData> part = indices.Exists(j => !IsMissing(this.glyphs[j]) && IsSamePart(this.glyphs[j].Data, missing))
                ? []
                : untaken.FindAll(g => IsSamePart(g, missing));

            if (part.Count == 0)
            {
                isWhole = true;
                break;
            }

            untaken.RemoveAll(part.Contains);
            parts.Add(i, part);
        }

        isWhole |= untaken.Count > 0 && indices.TrueForAll(i => IsMissing(this.glyphs[i]));
        if (isWhole)
        {
            int last = indices.FindLast(i => IsMissing(this.glyphs[i]));
            if (!this.TryCreateGlyphs(fontMetrics, fallback, this.glyphs[last], out GlyphPositioningData[] whole))
            {
                return;
            }

            bool hasFallbackInserted = fallback.Exists(g => g.HoldsInsertedGlyph);
            foreach (int i in indices)
            {
                if (i == last)
                {
                    replacements.Add(i, whole);
                }
                else if (hasFallbackInserted || !this.glyphs[i].Data.IsInserted || IsMissing(this.glyphs[i]))
                {
                    replacements.Add(i, []);
                }
            }

            return;
        }

        foreach (KeyValuePair<int, List<GlyphShapingData>> part in parts)
        {
            if (this.TryCreateGlyphs(fontMetrics, part.Value, this.glyphs[part.Key], out GlyphPositioningData[] glyphs))
            {
                replacements.Add(part.Key, glyphs);
            }
        }
    }

    /// <summary>
    /// Makes the glyphs of a fallback font that take the place of a glyph.
    /// </summary>
    /// <param name="fontMetrics">The fallback font.</param>
    /// <param name="shapes">The glyphs of the fallback font, in its order.</param>
    /// <param name="place">The glyph whose place they take.</param>
    /// <param name="glyphs">The new glyphs.</param>
    /// <returns><see langword="false"/> if the fallback font lacks one of the glyphs too, other than a default-ignorable one.</returns>
    private bool TryCreateGlyphs(FontMetrics fontMetrics, List<GlyphShapingData> shapes, GlyphPositioningData place, out GlyphPositioningData[] glyphs)
    {
        glyphs = new GlyphPositioningData[shapes.Count];
        for (int i = 0; i < shapes.Count; i++)
        {
            // The glyphs at an offset each take an advance only when one of them is decomposed. So a new glyph keeps that
            // of the glyph whose place it takes, which a shaper may have put at the offset of another glyph.
            bool isDecomposed = shapes[i].IsDecomposed || place.Data.IsDecomposed;
            if (!this.TryCreateGlyph(fontMetrics, shapes[i], place.Offset, place.PointSize, isDecomposed, out GlyphPositioningData? glyph))
            {
                return false;
            }

            glyphs[i] = glyph;
        }

        return true;
    }

    /// <summary>
    /// Makes a glyph of a fallback font.
    /// </summary>
    /// <param name="fontMetrics">The fallback font.</param>
    /// <param name="shape">The glyph of the fallback font.</param>
    /// <param name="offset">The zero-based index within the input codepoint collection that the glyph is at.</param>
    /// <param name="pointSize">The font size of the glyph.</param>
    /// <param name="isDecomposed">Whether the glyphs at the offset each take an advance.</param>
    /// <param name="glyph">The new glyph.</param>
    /// <returns><see langword="false"/> if the fallback font lacks the glyph, other than a default-ignorable one.</returns>
    private bool TryCreateGlyph(
        FontMetrics fontMetrics,
        GlyphShapingData shape,
        int offset,
        float pointSize,
        bool isDecomposed,
        [NotNullWhen(true)] out GlyphPositioningData? glyph)
    {
        LayoutMode layoutMode = this.Context.LayoutMode;
        ColorFontSupport colorFontSupport = this.Context.ColorFontSupport;
        ushort id = shape.GlyphId;
        CodePoint codePoint = shape.CodePoint;
        glyph = null;

        GlyphMetrics[] metrics = fontMetrics.GetGlyphMetrics(codePoint, id, shape.TextRun.TextAttributes, shape.TextRun.TextDecorations, layoutMode, colorFontSupport, shape.HasVerticalForm);
        foreach (GlyphMetrics gm in metrics)
        {
            // A default-ignorable glyph takes the .notdef, which is hidden once the fonts have positioned the glyphs.
            if (gm.GlyphType == GlyphType.Fallback && !CodePoint.IsControl(codePoint) && !shape.IsDefaultIgnorable)
            {
                return false;
            }
        }

        glyph = this.CreateGlyph(fontMetrics, new(shape, true) { IsDecomposed = isDecomposed }, offset, pointSize, metrics);
        return true;
    }

    // Makes a glyph that is not positioned yet of its shaping data and the metrics that its font shares.
    private GlyphPositioningData CreateGlyph(FontMetrics fontMetrics, GlyphShapingData data, int offset, float pointSize, GlyphMetrics[] metrics)
    {
        GlyphPositioningData glyph = new(offset, data, pointSize, metrics);
        if (SpaceFallback.HasAdvance(data))
        {
            if (data.IsInUprightRun)
            {
                glyph.AdvanceHeight = SpaceFallback.GetAdvance(data, fontMetrics, this.Context, true, glyph.AdvanceHeight);
            }
            else
            {
                glyph.AdvanceWidth = SpaceFallback.GetAdvance(data, fontMetrics, this.Context, false, glyph.AdvanceWidth);
            }
        }

        data.Bounds = GetAdvanceBounds(glyph, data.IsInUprightRun);
        return glyph;
    }

    /// <summary>
    /// Adds the glyphs of a font. Their shaping data moves to this collection, so the substitution collection no longer
    /// holds the glyphs of the font until it is cleared.
    /// </summary>
    /// <param name="font">The font face with metrics.</param>
    /// <param name="collection">The glyph substitution collection.</param>
    /// <returns><see langword="true"/> if no glyph that this call adds needs a fallback font; otherwise <see langword="false"/>.</returns>
    public bool TryAdd(Font font, GlyphSubstitutionCollection collection)
    {
        int start = this.glyphs.Count;
        int count = start + collection.Count;
        if (this.glyphs.Capacity < count)
        {
            this.glyphs.Capacity = Math.Max(count, 2 * this.glyphs.Capacity);
        }

        this.AreRunOrientationsResolved &= collection.AreRunOrientationsResolved;
        FontMetrics fontMetrics = font.FontMetrics;
        LayoutMode layoutMode = this.Context.LayoutMode;
        ColorFontSupport colorFontSupport = this.Context.ColorFontSupport;

        for (int i = 0; i < collection.Count; i++)
        {
            GlyphShapingData data = collection.GetGlyphShapingData(i, out int offset);
            GlyphMetrics[] metrics = fontMetrics.GetGlyphMetrics(data.CodePoint, data.GlyphId, data.TextRun.TextAttributes, data.TextRun.TextDecorations, layoutMode, colorFontSupport, data.HasVerticalForm);
            if (metrics.Length > 0)
            {
                data.Features = GlyphFeatures.None;
                this.glyphs.Add(this.CreateGlyph(fontMetrics, data, offset, font.Size, metrics));
            }
        }

        return this.glyphs.FindIndex(start, IsUnresolved) < 0;
    }

    /// <summary>
    /// Updates the position of the glyph at the specified index, if the font draws it. The glyph moves by the change to its
    /// offset since the last update, so a pass can set the offset of a glyph that an earlier pass positioned. Each layer of
    /// a color glyph moves with it.
    /// </summary>
    /// <param name="fontMetrics">The font metrics.</param>
    /// <param name="index">The zero-based index of the element.</param>
    public void UpdatePosition(FontMetrics fontMetrics, int index)
    {
        GlyphShapingData data = this[index];
        bool isDirtyXY = data.Bounds.IsDirtyXY;
        bool isDirtyWH = data.Bounds.IsDirtyWH;
        if ((!isDirtyXY && !isDirtyWH) || !this.ShouldProcess(fontMetrics, index))
        {
            return;
        }

        GlyphPositioningData glyph = this.glyphs[index];
        if (isDirtyXY)
        {
            (int x, int y) = data.Bounds.TakeOffsetChange();
            glyph.DrawOffset += new Vector2(x, y);
        }

        // As in HarfBuzz, positioning changes the advance along the line only. Across the line the glyph keeps the
        // advance of the font, which the bounds do not hold. A mark has the orientation of its base.
        if (isDirtyWH)
        {
            if (data.IsInUprightRun)
            {
                glyph.AdvanceHeight = data.Bounds.Height;
            }
            else
            {
                glyph.AdvanceWidth = data.Bounds.Width;
            }
        }
    }

    /// <summary>
    /// Adds dx to the advance width of the glyph at the given index, which is a glyph of horizontal text.
    /// </summary>
    /// <param name="fontMetrics">The font face with metrics.</param>
    /// <param name="index">The zero-based index of the element.</param>
    /// <param name="dx">The delta x-advance.</param>
    public void Advance(FontMetrics fontMetrics, int index, short dx)
    {
        if (this.ShouldProcess(fontMetrics, index))
        {
            this.glyphs[index].AdvanceWidth += dx;
        }
    }

    /// <summary>
    /// Moves the glyph at the given index by dx and dy. Its advance stays the same.
    /// </summary>
    /// <param name="fontMetrics">The font face with metrics.</param>
    /// <param name="index">The zero-based index of the element.</param>
    /// <param name="dx">The delta x-offset.</param>
    /// <param name="dy">The delta y-offset.</param>
    public void Offset(FontMetrics fontMetrics, int index, short dx, short dy)
    {
        if (this.ShouldProcess(fontMetrics, index))
        {
            this.glyphs[index].DrawOffset += new Vector2(dx, dy);
        }
    }

    /// <summary>
    /// Hides the default-ignorable characters that GSUB did not substitute, as HarfBuzz does once they have done their
    /// work in shaping. Each takes the glyph of U+0020 of its font with no advance and no offset, or is left out when
    /// the font has no U+0020, as HarfBuzz leaves it out of the buffer of that font. That font is the fallback font when
    /// the rest of the grapheme cluster takes it. The layout then skips the character, as it skips a character that a
    /// ligature takes in, so line breaking does not change and the character has no bounds. Every font positions its
    /// glyphs first, so that a glyph that one font leaves out still ends the runs of another, as the buffers of a caller
    /// of HarfBuzz do.
    /// </summary>
    public void HideDefaultIgnorables()
    {
        LayoutMode layoutMode = this.Context.LayoutMode;
        for (int i = 0; i < this.glyphs.Count; i++)
        {
            GlyphPositioningData glyph = this.glyphs[i];
            GlyphShapingData data = glyph.Data;
            if (!data.IsDefaultIgnorable)
            {
                continue;
            }

            FontMetrics fontMetrics = glyph.Metrics[0].FontMetrics;
            if (!fontMetrics.TryGetGlyphId(new CodePoint(SpaceFallback.Space), out ushort space))
            {
                this.RemoveMergingClusters(i--);
                continue;
            }

            data.GlyphId = space;
            data.Bounds = new(0, 0, 0, 0);
            glyph.Metrics = [fontMetrics.GetGlyphMetrics(data.CodePoint, space, data.TextRun.TextAttributes, data.TextRun.TextDecorations, layoutMode, ColorFontSupport.None, data.HasVerticalForm)[0]];
            glyph.AdvanceWidth = 0;
            glyph.AdvanceHeight = 0;
        }
    }

    /// <summary>
    /// Inserts a copy of the glyph at the given index after it, with its position.
    /// </summary>
    /// <param name="index">The zero-based index of the glyph to copy.</param>
    public void InsertCopy(int index)
    {
        GlyphPositioningData glyph = this.glyphs[index];
        this.glyphs.Insert(index + 1, new(glyph.Offset, new(glyph.Data), glyph.PointSize, glyph.Metrics)
        {
            AdvanceWidth = glyph.AdvanceWidth,
            AdvanceHeight = glyph.AdvanceHeight,
            DrawOffset = glyph.DrawOffset,
        });
    }

    /// <summary>
    /// Gives the glyph at the given index an offset along the line, in place of the one that positioning gave it, and no
    /// advance, as HarfBuzz places a part of a glyph that it stretches.
    /// </summary>
    /// <param name="index">The zero-based index of the glyph.</param>
    /// <param name="x">The offset along the line.</param>
    public void PlaceStretchTile(int index, int x)
    {
        GlyphShapingData data = this[index];
        data.Bounds.X = x;
        if (!data.IsInUprightRun)
        {
            data.Bounds.Width = 0;
        }

        this.UpdatePosition(this.GetMetrics(index).FontMetrics, index);
    }

    // As HarfBuzz deletes a glyph, its cluster merges into the glyphs before it, or into the next glyph when no glyph is
    // before it, unless the next glyph shares its cluster.
    private void RemoveMergingClusters(int index)
    {
        int cluster = this.glyphs[index].Data.Cluster;
        int next = index + 1;
        bool survives = next < this.glyphs.Count && this.glyphs[next].Data.Cluster == cluster;
        if (!survives)
        {
            if (index > 0)
            {
                int previous = this.glyphs[index - 1].Data.Cluster;
                for (int k = index - 1; k >= 0 && cluster < previous && this.glyphs[k].Data.Cluster == previous; k--)
                {
                    this.glyphs[k].Data.Cluster = cluster;
                }
            }
            else if (next < this.glyphs.Count)
            {
                int merged = Math.Min(cluster, this.glyphs[next].Data.Cluster);
                int followed = this.glyphs[next].Data.Cluster;
                for (int k = next; k < this.glyphs.Count && this.glyphs[k].Data.Cluster == followed; k++)
                {
                    this.glyphs[k].Data.Cluster = merged;
                }
            }
        }

        this.glyphs.RemoveAt(index);
    }

    /// <summary>
    /// Returns a value indicating whether the element at the given index should be processed.
    /// </summary>
    /// <param name="fontMetrics">The font face with metrics.</param>
    /// <param name="index">The zero-based index of the elements to position.</param>
    /// <returns><see langword="true"/> if the element should be processed; otherwise, <see langword="false"/>.</returns>
    public bool ShouldProcess(FontMetrics fontMetrics, int index)
        => this.glyphs[index].Metrics[0].FontMetrics == fontMetrics;

    /// <summary>
    /// The glyphs of a character that a glyph is missing for: the indices of its glyphs in this collection, in order, and
    /// its glyphs in the run of a fallback font.
    /// </summary>
    private sealed class Character
    {
        public List<int> Indices { get; } = [];

        public List<GlyphShapingData> Fallback { get; } = [];
    }

    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    private sealed class GlyphPositioningData
    {
        public GlyphPositioningData(int offset, GlyphShapingData data, float pointSize, GlyphMetrics[] metrics)
        {
            this.Offset = offset;
            this.Data = data;
            this.PointSize = pointSize;
            this.Metrics = metrics;
        }

        public int Offset { get; set; }

        public GlyphShapingData Data { get; set; }

        public float PointSize { get; set; }

        /// <summary>
        /// Gets or sets the metrics that the font shares: those of the glyph, or those of its color layers, which have the
        /// advances and the offset of the glyph. A change gives the glyph the position of the new metrics.
        /// </summary>
        public GlyphMetrics[] Metrics
        {
            get;
            set
            {
                field = value;
                this.AdvanceWidth = value[0].AdvanceWidth;
                this.AdvanceHeight = value[0].AdvanceHeight;
                this.DrawOffset = value[0].Offset;
            }
        }

        public int AdvanceWidth { get; set; }

        public int AdvanceHeight { get; set; }

        public Vector2 DrawOffset { get; set; }

        private string DebuggerDisplay => FormattableString.Invariant($"Offset: {this.Offset}, Data: {this.Data.ToDebuggerDisplay()}");

        /// <summary>
        /// Makes metrics with the position, the character and the text run of this glyph, for the layout to draw.
        /// </summary>
        /// <returns>The metrics.</returns>
        public GlyphMetrics[] CloneMetrics()
        {
            GlyphMetrics[] clones = new GlyphMetrics[this.Metrics.Length];
            for (int i = 0; i < clones.Length; i++)
            {
                GlyphMetrics clone = this.Metrics[i].CloneForRendering(this.Data.TextRun, this.Data.CodePoint);
                clone.SetAdvanceWidth(this.AdvanceWidth);
                clone.SetAdvanceHeight(this.AdvanceHeight);
                clone.Offset = this.DrawOffset;
                clones[i] = clone;
            }

            return clones;
        }
    }
}
