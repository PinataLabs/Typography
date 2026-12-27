// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using System.Collections.Generic;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.Unicode.Resources;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// Maps the characters of the text to the glyphs that the font has, before GSUB. It decomposes a character that
/// the font lacks into the canonical parts that the font has, sorts each run of combining marks, and composes
/// a base and a mark into the precomposed character when the font has it. It follows the normalization step of
/// HarfBuzz, with the mode of each shaper in its <see cref="NormalizationProfile"/>.
/// </summary>
internal ref struct GlyphNormalizer
{
    // HarfBuzz leaves a longer run of marks in the order of the text.
    private const int MaxSortedMarks = 32;

    // No canonical decomposition is longer than four characters.
    private const int MaxDecomposition = 4;

    private const int StackItems = 64;

    private const int CombiningGraphemeJoiner = 0x034F;

    private static readonly Tag ThaiTag = Tag.Parse("thai");

    // The Arabic modifier marks sort before every other mark once they have moved, the ones below the base first.
    // Inferred: HarfBuzz gives the moved marks a class of their own, and no text shows where it sorts.
    private const byte ModifierBelowOrder = 1;

    private const byte ModifierAboveOrder = 2;

    // The marks that the Arabic shaper moves are below (class 220) or above (class 230) the base.
    private static readonly byte BelowOrder = MarkOrder(new CodePoint(0x0323));

    private static readonly byte AboveOrder = MarkOrder(new CodePoint(0x0301));

    private static readonly byte PatahOrder = MarkOrder(new CodePoint(0x05B7));

    private static readonly byte QamatsOrder = MarkOrder(new CodePoint(0x05B8));

    private static readonly byte ShevaOrder = MarkOrder(new CodePoint(0x05B0));

    private static readonly byte HiriqOrder = MarkOrder(new CodePoint(0x05B4));

    private static readonly byte MetegOrder = MarkOrder(new CodePoint(0x05BD));

    private readonly FontMetrics fontMetrics;

    private readonly GlyphSubstitutionCollection collection;

    // The run of glyphs that one shaper shapes. HarfBuzz normalizes each such run as one buffer.
    private NormalizationProfile profile = NormalizationProfile.Default;

    private int runStart;

    private int runEnd;

    private bool runHasMarks;

    private bool composesPresentationForms;

    private bool replacesVariationSequences;

    private GlyphNormalizer(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        this.fontMetrics = fontMetrics;
        this.collection = collection;
    }

    /// <summary>
    /// Normalizes the glyphs of one font run, which the 'cmap' table has just mapped one to one from the text.
    /// </summary>
    /// <param name="fontMetrics">The font that shapes the run.</param>
    /// <param name="collection">The glyphs of the run.</param>
    public static void Normalize(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
        => new GlyphNormalizer(fontMetrics, collection).NormalizeRuns();

    private void NormalizeRuns()
    {
        Item[]? rented = null;
        Span<Item> stack = stackalloc Item[StackItems];

        int index = 0;
        while (index < this.collection.Count)
        {
            this.runStart = index;
            this.runEnd = ShapingRunEnumerator.GetScriptRunEnd(this.collection, index, out ScriptClass script);
            if (ShapingRunEnumerator.HasOwnScript(script))
            {
                for (int i = this.runStart; i < this.runEnd; i++)
                {
                    this.collection[i].RunScript = script;
                }
            }

            Tag scriptTag = this.fontMetrics.GetGSubTable().GetScriptTag(script);
            this.profile = ShaperFactory.GetNormalizationProfile(script, scriptTag);
            this.composesPresentationForms = this.profile.ComposesPresentationForms && !this.fontMetrics.HasMarkPositioning(script, ShapingRunEnumerator.GetContext(this.collection, this.runStart), this.collection[this.runStart]);

            // As in HarfBuzz, this comes before the text is normalized.
            if (ShaperFactory.BreaksInvalidVowelSequences(script, scriptTag))
            {
                this.runEnd += VowelConstraints.Apply(this.fontMetrics, this.collection, this.runStart, this.runEnd, script);
            }

            if (this.profile.SplitsVowels)
            {
                this.SplitVowels();
            }

            // As in HarfBuzz, this comes before the marks are sorted.
            if (script == ScriptClass.Thai && scriptTag != ThaiTag)
            {
                ThaiPrivateUseForms.Apply(this.fontMetrics, this.collection, this.runStart, this.runEnd);
            }

            // HarfBuzz looks the variation sequences up after the shaper has preprocessed the text. The Hangul shaper
            // preprocesses it in its GSUB plan, which has the run in the order HarfBuzz preprocesses it in, and looks
            // them up there.
            this.replacesVariationSequences = !ShaperFactory.ShapesHangulSyllables(script, scriptTag);

            // HarfBuzz sorts and composes only in a buffer that has a mark after its first character.
            this.runHasMarks = false;
            for (int i = index + 1; i < this.runEnd && !this.runHasMarks; i++)
            {
                this.runHasMarks = CodePoint.IsMark(this.collection[i].UnicodePropertiesCodePoint);
            }

            while (index < this.runEnd)
            {
                int end = index + 1;
                while (end < this.runEnd && IsMarkOrNonStarter(this.collection[end].UnicodePropertiesCodePoint))
                {
                    end++;
                }

                // As in HarfBuzz, a character of a cluster with a variation selector is not decomposed, and a shaper does
                // not split its vowel sign. Its marks are still sorted and composed.
                bool hasSelector = this.HasVariationSelector(index, end);
                if (hasSelector)
                {
                    int removed = this.replacesVariationSequences ? ReplaceVariationSequences(this.fontMetrics, this.collection, index, end) : 0;
                    end -= removed;
                    this.runEnd -= removed;
                    for (int i = index; i < end; i++)
                    {
                        this.collection[i].IsInClusterWithVariationSelector = true;
                    }
                }

                int count = end - index;
                if (count == 1 && !this.CanChangeAlone(this.collection[index]))
                {
                    index++;
                    continue;
                }

                int capacity = count * MaxDecomposition;
                if (capacity > stack.Length && capacity > (rented?.Length ?? 0))
                {
                    if (rented is not null)
                    {
                        ArrayPool<Item>.Shared.Return(rented);
                    }

                    rented = ArrayPool<Item>.Shared.Rent(capacity);
                }

                int delta = this.NormalizeCluster(index, end, capacity <= stack.Length ? stack : rented, hasSelector);
                index = end + delta;
                this.runEnd += delta;
            }
        }

        if (rented is not null)
        {
            ArrayPool<Item>.Shared.Return(rented);
        }

        this.ReplaceMissingSpaces();
    }

    /// <summary>
    /// Gives a space that the font still lacks the glyph of U+0020, and the no-break hyphen the glyph of the hyphen.
    /// The character stays, so the line breaker still sees a space that does not break.
    /// </summary>
    private readonly void ReplaceMissingSpaces()
    {
        for (int i = 0; i < this.collection.Count; i++)
        {
            GlyphShapingData data = this.collection[i];
            if (data.GlyphId != 0)
            {
                continue;
            }

            SpaceFallbackKind kind = SpaceFallback.GetKind(data.CodePoint);
            if (kind != SpaceFallbackKind.None && this.TryGetGlyph(SpaceFallback.Space, out ushort glyphId))
            {
                data.GlyphId = glyphId;
                data.SpaceFallback = kind;
            }
            else if (data.CodePoint.Value == SpaceFallback.NoBreakHyphen && this.TryGetGlyph(SpaceFallback.Hyphen, out glyphId))
            {
                data.GlyphId = glyphId;
            }
        }
    }

    /// <summary>
    /// Splits each vowel of the run that the shaper splits, before the run is normalized. The mark of the vowel moves
    /// before the marks right before the vowel that the shaper moves it past, and the clusters it crosses merge.
    /// </summary>
    private void SplitVowels()
    {
        Span<Item> items = stackalloc Item[StackItems];
        for (int i = this.runStart; i < this.runEnd; i++)
        {
            if (!this.profile.TrySplitVowel((uint)this.collection[i].CodePoint.Value, out uint mark, out uint rest))
            {
                continue;
            }

            int start = i;
            while (start > this.runStart
                && i - start < StackItems - 2
                && this.profile.MovesSplitMarkBefore((uint)this.collection[start - 1].CodePoint.Value))
            {
                start--;
            }

            if (!this.collection.IsUnresolved(start, i + 1))
            {
                continue;
            }

            int count = 0;
            items[count++] = new Item(new CodePoint(mark), this.GetGlyphOrMissing(mark), i - start);
            for (int j = start; j < i; j++)
            {
                GlyphShapingData data = this.collection[j];
                items[count++] = new Item(data.CodePoint, data.GlyphId, j - start);
            }

            items[count++] = new Item(new CodePoint(rest), this.GetGlyphOrMissing(rest), i - start);
            this.collection.ReplaceNormalized(start, i + 1 - start, items.Slice(0, count));

            // As HarfBuzz does, the moved mark joins the cluster of the marks it moves before. With no marks to move,
            // the mark still combines, so it joins the cluster before it.
            if (start < i)
            {
                this.collection.MergeClusters(start, i + 2);
            }
            else if (start > this.runStart)
            {
                this.collection.MergeClusters(start - 1, i + 2);
            }

            this.runEnd++;
            i++;
        }
    }

    private readonly ushort GetGlyphOrMissing(uint codePoint)
        => this.TryGetGlyph(codePoint, out ushort glyphId) ? glyphId : (ushort)0;

    // A character with no mark after it changes only when the font lacks it, or when the shaper decomposes everything.
    private readonly bool CanChangeAlone(GlyphShapingData data)
        => data.GlyphId == 0 || this.profile.Mode == NormalizationMode.ComposedDiacriticsNoShortCircuit;

    /// <summary>
    /// Normalizes one character and the marks that follow it.
    /// </summary>
    /// <param name="start">The zero-based index of the character.</param>
    /// <param name="end">The zero-based index after the last mark.</param>
    /// <param name="items">The space for the normalized glyphs.</param>
    /// <param name="hasSelector">Whether the cluster had a variation selector, so that no character of it is decomposed.</param>
    /// <returns>The change in the number of glyphs.</returns>
    private readonly int NormalizeCluster(int start, int end, Span<Item> items, bool hasSelector)
    {
        if (!this.collection.IsUnresolved(start, end))
        {
            this.KeepCluster(start, end, items);
            return 0;
        }

        bool changed = false;
        int count = 0;
        Span<Item> parts = stackalloc Item[MaxDecomposition];
        for (int i = start; i < end; i++)
        {
            GlyphShapingData data = this.collection[i];
            bool hasMark = (i > this.runStart && CodePoint.IsMark(data.UnicodePropertiesCodePoint))
                || (i + 1 < this.runEnd && CodePoint.IsMark(this.collection[i + 1].UnicodePropertiesCodePoint));

            bool keepsGlyph = this.profile.Mode == NormalizationMode.None
                || (this.profile.Mode == NormalizationMode.ComposedDiacritics && !hasMark);

            int decomposed = hasSelector || (keepsGlyph && data.GlyphId != 0)
                ? 0
                : this.Decompose((uint)data.CodePoint.Value, keepsGlyph, parts, 0);

            if (decomposed == 0)
            {
                items[count++] = new Item(data.CodePoint, data.UnicodePropertiesCodePoint, data.GlyphId, i - start);
                continue;
            }

            changed = true;
            for (int j = 0; j < decomposed; j++)
            {
                items[count++] = new Item(parts[j].CodePoint, parts[j].GlyphId, i - start);
            }
        }

        if (this.runHasMarks)
        {
            items = items.Slice(0, count);
            changed |= this.SortMarks(items);
            this.UnhideJoiners(start, end, items);
            if (this.profile.Mode != NormalizationMode.None)
            {
                int composed = this.Compose(items);
                changed |= composed != count;
                count = composed;
            }
        }

        if (!changed)
        {
            return 0;
        }

        this.collection.ReplaceNormalized(start, end - start, items.Slice(0, count));
        return count - (end - start);
    }

    /// <summary>
    /// Unhides each COMBINING GRAPHEME JOINER of the cluster that keeps no mark from moving past another: the glyph after
    /// it is a starter, or a mark that does not sort before the glyph before it. HarfBuzz checks this after it sorts the
    /// marks and before it composes them. A joiner at either end of the run stays hidden.
    /// </summary>
    private readonly void UnhideJoiners(int start, int end, ReadOnlySpan<Item> items)
    {
        for (int i = 1; i < items.Length; i++)
        {
            if (items[i].CodePoint.Value != CombiningGraphemeJoiner || (i + 1 == items.Length && end == this.runEnd))
            {
                continue;
            }

            // The cluster ends before a starter.
            byte next = i + 1 < items.Length ? items[i + 1].Order : (byte)0;
            this.collection[start + items[i].Source].IsUnhiddenJoiner = next == 0 || items[i - 1].Order <= next;
        }
    }

    private readonly void KeepCluster(int start, int end, Span<Item> items)
    {
        for (int i = start; i < end; i++)
        {
            GlyphShapingData data = this.collection[i];
            items[i - start] = new Item(data.CodePoint, data.UnicodePropertiesCodePoint, data.GlyphId, i - start);
        }

        this.UnhideJoiners(start, end, items.Slice(0, end - start));
    }

    private readonly bool HasVariationSelector(int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (IsVariationSelector(this.collection[i].CodePoint))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gives each character in the range that a variation selector follows the glyph of its variation sequence, as
    /// <c>handle_variation_selector_cluster</c> of HarfBuzz does. The selector of a sequence that the font has goes, and
    /// the selector of any other stays as a glyph of its own. Each further selector right after it stays as well.
    /// </summary>
    /// <param name="fontMetrics">The font that shapes the glyphs.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="start">The zero-based index of the first glyph of the range.</param>
    /// <param name="end">The zero-based index after the last glyph of the range.</param>
    /// <returns>The number of selectors removed.</returns>
    internal static int ReplaceVariationSequences(FontMetrics fontMetrics, GlyphSubstitutionCollection collection, int start, int end)
    {
        int removed = 0;
        int i = start;
        while (i < end - 1)
        {
            if (!IsVariationSelector(collection[i + 1].CodePoint))
            {
                i++;
                continue;
            }

            if (fontMetrics.TryGetVariationGlyph(collection[i].CodePoint, collection[i + 1].CodePoint, out ushort glyphId))
            {
                collection.ReplaceVariationSequence(i, glyphId);
                removed++;
                end--;
                i++;
            }
            else
            {
                i += 2;
            }

            while (i < end && IsVariationSelector(collection[i].CodePoint))
            {
                i++;
            }
        }

        return removed;
    }

    /// <summary>
    /// Writes the parts of the character that the font has glyphs for. A step stops at the first part that the font
    /// has when <paramref name="shortest"/> is set, and goes as deep as the font allows otherwise.
    /// </summary>
    /// <returns>The number of parts, or 0 when the font lacks a part.</returns>
    private readonly int Decompose(uint codePoint, bool shortest, Span<Item> parts, int depth)
    {
        if (depth == MaxDecomposition - 1 || !this.profile.TryDecompose(codePoint, out uint first, out uint second))
        {
            return 0;
        }

        ushort secondGlyph = 0;
        if (second != 0 && !this.TryGetGlyph(second, out secondGlyph))
        {
            return 0;
        }

        bool hasFirst = this.TryGetGlyph(first, out ushort firstGlyph);
        int count = shortest && hasFirst ? 0 : this.Decompose(first, shortest, parts, depth + 1);
        if (count == 0)
        {
            if (!hasFirst)
            {
                return 0;
            }

            parts[count++] = new Item(new CodePoint(first), firstGlyph, 0);
        }

        if (second != 0)
        {
            parts[count++] = new Item(new CodePoint(second), secondGlyph, 0);
        }

        return count;
    }

    private readonly bool SortMarks(Span<Item> items)
    {
        bool changed = false;
        int i = 0;
        while (i < items.Length)
        {
            if (items[i].Order == 0)
            {
                i++;
                continue;
            }

            int end = i;
            while (end < items.Length && items[end].Order != 0)
            {
                end++;
            }

            if (end - i <= MaxSortedMarks)
            {
                Span<Item> run = items.Slice(i, end - i);
                changed |= SortByOrder(run);
                changed |= this.profile.MarkReordering switch
                {
                    MarkReordering.ArabicModifierMarks => MoveModifierMarks(run),
                    MarkReordering.HebrewMeteg => MoveMeteg(run),
                    _ => false,
                };
            }

            i = end;
        }

        return changed;
    }

    /// <summary>
    /// Composes each mark with the starter before it when no mark between them blocks it, and the font has the
    /// composed character.
    /// </summary>
    /// <returns>The number of items left.</returns>
    private readonly int Compose(Span<Item> items)
    {
        int starter = 0;
        int count = 1;
        for (int i = 1; i < items.Length; i++)
        {
            Item item = items[i];
            if (CodePoint.IsMark(item.UnicodePropertiesCodePoint)
                && (starter == count - 1 || items[count - 1].Order < item.Order)
                && this.profile.TryCompose((uint)items[starter].CodePoint.Value, (uint)item.CodePoint.Value, this.composesPresentationForms, out uint composed)
                && this.TryGetGlyph(composed, out ushort glyphId))
            {
                items[starter] = new Item(new CodePoint(composed), glyphId, items[starter].Source);
                continue;
            }

            items[count++] = item;
            if (item.Order == 0)
            {
                starter = count - 1;
            }
        }

        return count;
    }

    private readonly bool TryGetGlyph(uint codePoint, out ushort glyphId)
        => this.fontMetrics.TryGetGlyphId(new CodePoint(codePoint), out glyphId) && glyphId != 0;

    private static bool SortByOrder(Span<Item> run)
    {
        bool changed = false;
        for (int i = 1; i < run.Length; i++)
        {
            Item item = run[i];
            int j = i;
            while (j > 0 && run[j - 1].Order > item.Order)
            {
                run[j] = run[j - 1];
                j--;
            }

            run[j] = item;
            changed |= j != i;
        }

        return changed;
    }

    /// <summary>
    /// Moves the modifier marks that lead the marks below the base, and then those that lead the marks above it,
    /// to the start of the sorted run. A hamza above then comes before the vowel mark that it shares a base with.
    /// </summary>
    private static bool MoveModifierMarks(Span<Item> run)
    {
        bool changed = false;
        int start = 0;
        MoveLeadingModifierMarks(run, BelowOrder, ModifierBelowOrder, ref start, ref changed);
        MoveLeadingModifierMarks(run, AboveOrder, ModifierAboveOrder, ref start, ref changed);
        return changed;
    }

    /// <summary>
    /// Swaps the first sheva or hiriq that follows a patah or qamats with the meteg or mark below the base after it.
    /// </summary>
    private static bool MoveMeteg(Span<Item> run)
    {
        for (int i = 2; i < run.Length; i++)
        {
            byte vowel = run[i - 2].Order;
            byte point = run[i - 1].Order;
            byte last = run[i].Order;
            if ((vowel == PatahOrder || vowel == QamatsOrder)
                && (point == ShevaOrder || point == HiriqOrder)
                && (last == MetegOrder || last == BelowOrder))
            {
                (run[i - 1], run[i]) = (run[i], run[i - 1]);
                return true;
            }
        }

        return false;
    }

    private static void MoveLeadingModifierMarks(Span<Item> run, byte order, byte movedOrder, ref int start, ref bool changed)
    {
        int first = start;
        while (first < run.Length && run[first].Order < order)
        {
            first++;
        }

        int end = first;
        while (end < run.Length && run[end].Order == order && run[end].IsArabicModifier)
        {
            end++;
        }

        for (int i = first; i < end; i++)
        {
            Item item = run[i];
            item.Order = movedOrder;
            for (int j = i; j > start; j--)
            {
                run[j] = run[j - 1];
            }

            run[start] = item;
            changed |= i != start;
            start++;
        }
    }

    private static bool IsMarkOrNonStarter(CodePoint codePoint)
        => CodePoint.IsMark(codePoint) || MarkOrder(codePoint) != 0;

    private static byte MarkOrder(CodePoint codePoint)
        => (byte)UnicodeData.GetCombiningClassData((uint)codePoint.Value);

    // The selectors that HarfBuzz looks up with their base. The Mongolian ones are not, as the Arabic shaper handles them.
    private static bool IsVariationSelector(CodePoint codePoint)
        => CodePoint.IsVariationSelector(codePoint) || UnicodeUtility.IsInRangeInclusive((uint)codePoint.Value, 0xE0100, 0xE01EF);

    /// <summary>
    /// One glyph of a cluster while it is normalized.
    /// </summary>
    internal struct Item
    {
        public Item(CodePoint codePoint, ushort glyphId, int source)
            : this(codePoint, codePoint, glyphId, source)
        {
        }

        public Item(CodePoint codePoint, CodePoint unicodePropertiesCodePoint, ushort glyphId, int source)
        {
            uint data = UnicodeData.GetCombiningClassData((uint)unicodePropertiesCodePoint.Value);
            this.CodePoint = codePoint;
            this.UnicodePropertiesCodePoint = unicodePropertiesCodePoint;
            this.GlyphId = glyphId;
            this.Source = source;
            this.Order = (byte)data;
            this.IsArabicModifier = (data & CanonicalMappingData.ArabicModifierMark) != 0;
        }

        public CodePoint CodePoint { get; }

        /// <summary>
        /// Gets the codepoint whose Unicode properties the glyph has. See <see cref="GlyphShapingData.UnicodePropertiesCodePoint"/>.
        /// </summary>
        public CodePoint UnicodePropertiesCodePoint { get; }

        public ushort GlyphId { get; }

        /// <summary>
        /// Gets the index, in the cluster, of the glyph of the character that this glyph comes from.
        /// </summary>
        public int Source { get; }

        /// <summary>
        /// Gets or sets the place of the character in the order that marks are sorted by. It is 0 for a starter.
        /// </summary>
        public byte Order { get; set; }

        public bool IsArabicModifier { get; }
    }
}
