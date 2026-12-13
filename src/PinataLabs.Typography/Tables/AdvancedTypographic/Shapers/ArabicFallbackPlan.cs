// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Tables.AdvancedTypographic.GSub;
using PinataLabs.Typography.Unicode;
using static PinataLabs.Typography.Tables.AdvancedTypographic.GSub.LookupType4Format1SubTable;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// What <see cref="ArabicFallbackShaper"/> needs from one font: the glyphs of the presentation forms of
/// <see cref="ArabicFallbackTable"/> that the font has, and the ligatures of those forms. It depends on the font
/// alone and does not change, so a font builds it once and every run of Arabic text shares it. Whether a run needs it
/// depends on the language of the run and its features, which <see cref="ArabicFallbackShaper"/> decides.
/// </summary>
internal sealed class ArabicFallbackPlan
{
    private const int FormCount = 4;

    // The index in formGlyphs of the first form of a letter, by the glyph of the letter.
    private readonly Dictionary<ushort, int> letters;

    // The glyph of the isolated, final, initial and medial form of each letter, or 0 when the font has none.
    private readonly ushort[] formGlyphs;

    private ArabicFallbackPlan(FontMetrics fontMetrics)
    {
        ReadOnlySpan<ushort> forms = ArabicFallbackTable.Forms;
        this.formGlyphs = new ushort[forms.Length];
        for (int i = 0; i < forms.Length; i++)
        {
            if (forms[i] != 0)
            {
                TryGetGlyph(fontMetrics, forms[i], out this.formGlyphs[i]);
            }
        }

        this.letters = [];
        for (int letter = ArabicFallbackTable.FirstLetter; letter <= ArabicFallbackTable.LastLetter; letter++)
        {
            if (TryGetGlyph(fontMetrics, letter, out ushort glyphId))
            {
                this.letters.TryAdd(glyphId, (letter - ArabicFallbackTable.FirstLetter) * FormCount);
            }
        }

        List<LookupType4Format1SubTable> lookups = [];
        AddLookup(lookups, fontMetrics, ArabicFallbackTable.ThreeLetterLigatures, LookupFlags.IgnoreMarks);
        AddLookup(lookups, fontMetrics, ArabicFallbackTable.TwoLetterLigatures, LookupFlags.IgnoreMarks);
        AddLookup(lookups, fontMetrics, ArabicFallbackTable.MarkLigatures, 0);
        this.Ligatures = [.. lookups];
    }

    /// <summary>
    /// Gets the lookups of the ligatures of three letters, two letters, and a shadda and a vowel mark, in the order that
    /// they apply. A table whose ligatures the font has none of has no lookup.
    /// </summary>
    public LookupType4Format1SubTable[] Ligatures { get; }

    /// <summary>
    /// Builds the plan of a font.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <returns>The plan.</returns>
    public static ArabicFallbackPlan Create(FontMetrics fontMetrics) => new(fontMetrics);

    /// <summary>
    /// Gets the glyph of a form of the letter that a glyph stands for.
    /// </summary>
    /// <param name="glyphId">The glyph of the letter.</param>
    /// <param name="form">The form: 0 for isolated, 1 for final, 2 for initial and 3 for medial.</param>
    /// <param name="formGlyphId">The glyph of the form.</param>
    /// <returns><see langword="true"/> if the font has the form.</returns>
    public bool TryGetFormGlyph(ushort glyphId, int form, out ushort formGlyphId)
    {
        if (this.letters.TryGetValue(glyphId, out int first))
        {
            formGlyphId = this.formGlyphs[first + form];
            return formGlyphId != 0;
        }

        formGlyphId = 0;
        return false;
    }

    private static bool TryGetGlyph(FontMetrics fontMetrics, int codePoint, out ushort glyphId)
        => fontMetrics.TryGetGlyphId(new CodePoint(codePoint), out glyphId) && glyphId != 0;

    // Each ligature of the table whose glyph and component glyphs the font has, as HarfBuzz builds the lookup. The
    // ligatures of one first glyph keep the order of the table.
    private static void AddLookup(List<LookupType4Format1SubTable> lookups, FontMetrics fontMetrics, ReadOnlySpan<ushort> table, LookupFlags lookupFlags)
    {
        SortedDictionary<ushort, List<LigatureTable>> sets = [];
        for (int i = 0; i < table.Length; i += 2 + table[i + 1])
        {
            ReadOnlySpan<ushort> components = table.Slice(i + 2, table[i + 1]);
            ushort[] glyphs = new ushort[components.Length];
            bool hasGlyphs = TryGetGlyph(fontMetrics, table[i], out ushort ligatureGlyph);
            for (int j = 0; j < components.Length && hasGlyphs; j++)
            {
                hasGlyphs = TryGetGlyph(fontMetrics, components[j], out glyphs[j]);
            }

            if (!hasGlyphs)
            {
                continue;
            }

            if (!sets.TryGetValue(glyphs[0], out List<LigatureTable>? set))
            {
                set = [];
                sets.Add(glyphs[0], set);
            }

            set.Add(new LigatureTable(ligatureGlyph, glyphs.AsSpan(1).ToArray()));
        }

        if (sets.Count == 0)
        {
            return;
        }

        ushort[] coverage = new ushort[sets.Count];
        LigatureSetTable[] ligatureSets = new LigatureSetTable[sets.Count];
        int index = 0;
        foreach (KeyValuePair<ushort, List<LigatureTable>> set in sets)
        {
            coverage[index] = set.Key;
            ligatureSets[index++] = new LigatureSetTable(set.Value.ToArray());
        }

        lookups.Add(new LookupType4Format1SubTable(ligatureSets, new CoverageFormat1Table(coverage), lookupFlags));
    }
}
