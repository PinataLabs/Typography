// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// This is a shaper for Arabic, and other cursive scripts.
/// The shaping state machine was ported from fontkit.
/// <see href="https://github.com/foliojs/fontkit/blob/master/src/opentype/shapers/ArabicShaper.js"/>
/// </summary>
internal sealed class ArabicShaper : DefaultShaper
{
    private static readonly Tag StchTag = Tag.Parse("stch");

    private static readonly Tag MsetTag = Tag.Parse("mset");

    private static readonly Tag FinaTag = Tag.Parse("fina");

    private static readonly Tag Fin2Tag = Tag.Parse("fin2");

    private static readonly Tag Fin3Tag = Tag.Parse("fin3");

    private static readonly Tag IsolTag = Tag.Parse("isol");

    private static readonly Tag InitTag = Tag.Parse("init");

    private static readonly Tag MediTag = Tag.Parse("medi");

    private static readonly Tag Med2Tag = Tag.Parse("med2");

    // As in HarfBuzz, ZWJ means "do not join" in Arabic too, so its forms and its ligating features keep ZWJ.
    private static readonly IReadOnlyDictionary<Tag, ManualJoiners> ManualJoinerFeatures = WithCommonManualJoiners(
        ManualJoiners.Zwj, CcmpTag, LoclTag, IsolTag, FinaTag, Fin2Tag, Fin3Tag, MediTag, Med2Tag, InitTag, MsetTag, RligTag, CaltTag, LigaTag, CligTag);

    // As in HarfBuzz, a stretched glyph takes no more glyphs than this.
    private const int MaxStretchGlyphs = 256;

    private const byte None = 0;

    private const byte Isol = 1;

    private const byte Fina = 2;

    private const byte Fin2 = 3;

    private const byte Fin3 = 4;

    private const byte Medi = 5;

    private const byte Med2 = 6;

    private const byte Init = 7;

    // Each entry is [prevAction, curAction, nextState]
    private static readonly byte[,][] StateTable =
    {
        // #           NonJoining,                    LeftJoining,                 RightJoining,                 DualJoining,                    ALAPH,                     DALATH RISH
        // State 0: prev was U,  not willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { None, Isol, 1 }, new byte[] { None, Isol, 2 }, new byte[] { None, Isol, 1 }, new byte[] { None, Isol, 6 } },

        // State 1: prev was R or ISOL/ALAPH,  not willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { None, Isol, 1 }, new byte[] { None, Isol, 2 }, new byte[] { None, Fin2, 5 }, new byte[] { None, Isol, 6 } },

        // State 2: prev was D/L in ISOL form,  willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { Init, Fina, 1 }, new byte[] { Init, Fina, 3 }, new byte[] { Init, Fina, 4 }, new byte[] { Init, Fina, 6 } },

        // State 3: prev was D in FINA form,  willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { Medi, Fina, 1 }, new byte[] { Medi, Fina, 3 }, new byte[] { Medi, Fina, 4 }, new byte[] { Medi, Fina, 6 } },

        // State 4: prev was FINA ALAPH,  not willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { Med2, Isol, 1 }, new byte[] { Med2, Isol, 2 }, new byte[] { Med2, Fin2, 5 }, new byte[] { Med2, Isol, 6 } },

        // State 5: prev was FIN2/FIN3 ALAPH,  not willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { Isol, Isol, 1 }, new byte[] { Isol, Isol, 2 }, new byte[] { Isol, Fin2, 5 }, new byte[] { Isol, Isol, 6 } },

        // State 6: prev was DALATH/RISH,  not willing to join.
        { new byte[] { None, None, 0 }, new byte[] { None, Isol, 2 }, new byte[] { None, Isol, 1 }, new byte[] { None, Isol, 2 }, new byte[] { None, Fin3, 5 }, new byte[] { None, Isol, 6 } },
    };

    private readonly Tag? language;

    public ArabicShaper(ScriptClass script, ShapingContext context)
        : base(script, MarkZeroingMode.PostGpos, context, ManualJoinerFeatures)
        => this.language = context.Language;

    /// <inheritdoc/>
    protected override void PlanFeatures(IGlyphShapingCollection collection, int index, int count)
    {
        // The directional features planned before these run to completion first.
        this.EndStage();

        this.AddFeature(collection, index, count, StchTag, postAction: this.RecordStretchTiles);

        this.AddFeature(collection, index, count, CcmpTag);
        this.AddFeature(collection, index, count, LoclTag);
        this.EndStage();

        // Each joining form is a stage of its own, and so is `rlig`: fonts rely on the
        // lookups of one form having all run before the next form is tried.
        ReadOnlySpan<Tag> joiningForms = [IsolTag, FinaTag, Fin2Tag, Fin3Tag, MediTag, Med2Tag, InitTag];
        foreach (Tag joiningForm in joiningForms)
        {
            this.AddFeature(collection, index, count, joiningForm, false);
            this.EndStage();
        }

        this.AddFeature(collection, index, count, MsetTag);
        this.EndStage();

        // In a font without the joining forms of Arabic, the presentation forms stand in for them after `rlig`.
        this.AddFeature(collection, index, count, RligTag, postAction: this.ScriptClass == ScriptClass.Arabic ? this.ApplyFallback : null);
        this.EndStage();

        // A count of zero places these features in a stage of their own without assigning them
        // to any glyph. The glyphs get them where the default shaper plans them.
        this.AddFeature(collection, index, 0, CaltTag);
        this.AddFeature(collection, index, 0, RcltTag);
        this.EndStage();
    }

    /// <inheritdoc/>
    protected override void AssignFeatures(IGlyphShapingCollection collection, int index, int count)
        => AssignJoiningForms(collection, index, count, this.DisabledFeatureTags);

    /// <summary>
    /// Enables on each glyph the feature of the joining form that its letter takes between its neighbours.
    /// The glyphs must already have the features of the forms that the shaper applies.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="disabledFeatures">The tags of the features that the caller turned off.</param>
    internal static void AssignJoiningForms(IGlyphShapingCollection collection, int index, int count, IReadOnlyList<Tag> disabledFeatures)
    {
        int prev = -1;
        int state = 0;
        byte[] actions = new byte[count];

        // As in HarfBuzz, the first character before the glyphs that is not transparent sets the state to start in.
        if (TryGetContextJoiningType(collection, index - 1, -1, out ArabicJoiningType before))
        {
            state = StateTable[0, GetShapingClassIndex(before)][2];
        }

        // Apply the state machine to map glyphs to features.
        for (int i = 0; i < count; i++)
        {
            GlyphShapingData data = collection[i + index];
            ArabicJoiningClass joiningClass = CodePoint.GetArabicJoiningClass(data.CodePoint);
            ArabicJoiningType joiningType = joiningClass.JoiningType;
            if (joiningType == ArabicJoiningType.Transparent)
            {
                actions[i] = None;
                continue;
            }

            int shapingClassIndex = GetShapingClassIndex(joiningType);
            byte[] actionsWithState = StateTable[state, shapingClassIndex];
            byte prevAction = actionsWithState[0];
            byte curAction = actionsWithState[1];
            state = actionsWithState[2];

            if (prevAction != None && prev != -1)
            {
                actions[prev] = prevAction;
            }

            actions[i] = curAction;
            prev = i;
        }

        // The first character after the glyphs that is not transparent can change the form of the last letter.
        if (prev != -1 && TryGetContextJoiningType(collection, index + count, 1, out ArabicJoiningType after))
        {
            byte prevAction = StateTable[state, GetShapingClassIndex(after)][0];
            if (prevAction != None)
            {
                actions[prev] = prevAction;
            }
        }

        // As in HarfBuzz, a Mongolian free variation selector takes the form of the glyph before it.
        // A lookup of that form can then match the letter and its selector.
        for (int i = 1; i < count; i++)
        {
            if (collection[i + index].CodePoint.Value is (>= 0x180B and <= 0x180D) or 0x180F)
            {
                actions[i] = actions[i - 1];
            }
        }

        // Apply the chosen features to their respective glyphs.
        for (int i = 0; i < actions.Length; i++)
        {
            switch (actions[i])
            {
                case Fina:
                    collection.EnableShapingFeature(i + index, FinaTag);
                    break;
                case Fin2:
                    collection.EnableShapingFeature(i + index, Fin2Tag);
                    break;
                case Fin3:
                    collection.EnableShapingFeature(i + index, Fin3Tag);
                    break;
                case Isol:
                    collection.EnableShapingFeature(i + index, IsolTag);
                    break;
                case Init:
                    collection.EnableShapingFeature(i + index, InitTag);
                    break;
                case Medi:
                    collection.EnableShapingFeature(i + index, MediTag);
                    break;
                case Med2:
                    collection.EnableShapingFeature(i + index, Med2Tag);
                    break;
            }
        }

        // Two letters next to each other join when the first, in the order of shaping, takes a form that joins the letter
        // after it and the second takes a form that joins the letter before it, and the caller turned neither form off.
        // The first of the two in the text records the join. A run shaped in reverse holds its letters in the reverse of
        // their order in the text, so there it is the second. Positioning sees the ligatures that substitution made, so it
        // keeps what substitution recorded. A font that has no lookup for a form draws the letters apart, but they still
        // count as joined here.
        if (collection is GlyphSubstitutionCollection)
        {
            bool reversed = count > 0 && collection[index].IsShapedInReverse;
            int previous = -1;
            for (int i = 0; i < count; i++)
            {
                GlyphShapingData data = collection[i + index];
                data.JoinsNext = false;
                if (IsTransparent(data.CodePoint))
                {
                    continue;
                }

                if (previous != -1 && JoinsFollowing(actions[previous], disabledFeatures) && JoinsPreceding(actions[i], disabledFeatures))
                {
                    collection[(reversed ? i : previous) + index].JoinsNext = true;
                }

                previous = i;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a joining form joins the letter after it, in the order of shaping.
    /// </summary>
    /// <param name="action">The joining form.</param>
    /// <param name="disabledFeatures">The tags of the features that the caller turned off.</param>
    /// <returns><see langword="true"/> if the form joins the letter after it.</returns>
    private static bool JoinsFollowing(byte action, IReadOnlyList<Tag> disabledFeatures)
        => action switch
        {
            Init => !LookupFeatures.IsDisabled(disabledFeatures, InitTag),
            Medi => !LookupFeatures.IsDisabled(disabledFeatures, MediTag),
            _ => false,
        };

    /// <summary>
    /// Gets a value indicating whether a joining form joins the letter before it, in the order of shaping.
    /// </summary>
    /// <param name="action">The joining form.</param>
    /// <param name="disabledFeatures">The tags of the features that the caller turned off.</param>
    /// <returns><see langword="true"/> if the form joins the letter before it.</returns>
    private static bool JoinsPreceding(byte action, IReadOnlyList<Tag> disabledFeatures)
        => action switch
        {
            Fina => !LookupFeatures.IsDisabled(disabledFeatures, FinaTag),
            Fin2 => !LookupFeatures.IsDisabled(disabledFeatures, Fin2Tag),
            Fin3 => !LookupFeatures.IsDisabled(disabledFeatures, Fin3Tag),
            Medi => !LookupFeatures.IsDisabled(disabledFeatures, MediTag),
            Med2 => !LookupFeatures.IsDisabled(disabledFeatures, Med2Tag),
            _ => false,
        };

    /// <summary>
    /// Gets a value indicating whether the joining of the letters around a character passes through it, as through a
    /// mark.
    /// </summary>
    /// <param name="codePoint">The codepoint.</param>
    /// <returns><see langword="true"/> if the joining type of the character is transparent.</returns>
    internal static bool IsTransparent(CodePoint codePoint)
        => CodePoint.GetArabicJoiningClass(codePoint).JoiningType == ArabicJoiningType.Transparent;

    /// <summary>
    /// Gets the joining type of the first character that is not transparent, in the given direction from a glyph,
    /// among the glyphs of the collection and then the text around them. As in HarfBuzz, it looks at no more than
    /// five characters.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="start">The zero-based index of the glyph to start at.</param>
    /// <param name="step">-1 to look before the glyph, and 1 to look after it.</param>
    /// <param name="joiningType">The joining type that was found.</param>
    /// <returns><see langword="true"/> if a character that is not transparent was found.</returns>
    private static bool TryGetContextJoiningType(IGlyphShapingCollection collection, int start, int step, out ArabicJoiningType joiningType)
    {
        const int contextLength = 5;
        IReadOnlyList<CodePoint> context = collection is GlyphSubstitutionCollection substitutions
            ? step < 0 ? substitutions.PreContext : substitutions.PostContext
            : [];

        int looked = 0;
        for (int i = start; i >= 0 && i < collection.Count && looked < contextLength; i += step, looked++)
        {
            joiningType = CodePoint.GetArabicJoiningClass(collection[GetIndexInTextOrder(collection, start, i, step)].CodePoint).JoiningType;
            if (joiningType != ArabicJoiningType.Transparent)
            {
                return true;
            }
        }

        for (int i = 0; i < context.Count && looked < contextLength; i++, looked++)
        {
            joiningType = CodePoint.GetArabicJoiningClass(context[i]).JoiningType;
            if (joiningType != ArabicJoiningType.Transparent)
            {
                return true;
            }
        }

        joiningType = default;
        return false;
    }

    /// <summary>
    /// Gets the index of the glyph that the text has at a place outside the run. A run that is shaped in reverse is put
    /// back in the order of its clusters, but the glyphs of each cluster stay in reverse, and the context is in text order.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="start">The zero-based index of the glyph next to the run.</param>
    /// <param name="index">The zero-based index of the place.</param>
    /// <param name="step">-1 when the place is before the run, and 1 when it is after it.</param>
    /// <returns>The index of the glyph.</returns>
    private static int GetIndexInTextOrder(IGlyphShapingCollection collection, int start, int index, int step)
    {
        GlyphShapingData data = collection[index];
        if (!data.IsShapedInReverse)
        {
            return index;
        }

        int near = index;
        while (near != start && IsInCluster(near - step))
        {
            near -= step;
        }

        int far = index;
        while (far + step >= 0 && far + step < collection.Count && IsInCluster(far + step))
        {
            far += step;
        }

        return near + far - index;

        bool IsInCluster(int i) => collection[i].IsShapedInReverse && collection[i].Cluster == data.Cluster;
    }

    private static int GetShapingClassIndex(ArabicJoiningType joiningType) => joiningType switch
    {
        ArabicJoiningType.NonJoining => 0,
        ArabicJoiningType.LeftJoining => 1,
        ArabicJoiningType.RightJoining => 2,
        ArabicJoiningType.DualJoining or ArabicJoiningType.JoinCausing => 3,

        // TODO: ALAPH: 4
        // TODO: DALATH RISH': 5
        ArabicJoiningType.Transparent => 6,
        _ => 0,
    };

    /// <summary>
    /// Stretches each glyph whose parts <see cref="RecordStretchTiles"/> marked over the rest of its word, as HarfBuzz
    /// does once it has positioned the glyphs (apply_stch). The repeating parts repeat as often as the width needs, and
    /// every part hangs over the glyphs after it, in the order of shaping, with no advance of its own.
    /// </summary>
    /// <param name="collection">The positioned glyphs of the text, with the default-ignorable characters hidden.</param>
    internal static void ApplyStretch(GlyphPositioningCollection collection)
    {
        // Few texts have a glyph to stretch.
        if (!HasStretchTile(collection, 0, collection.Count))
        {
            return;
        }

        ShapingRunEnumerator runs = ShapingRunEnumerator.ByFont(collection);
        while (runs.MoveNext())
        {
            int start = runs.Start;
            int end = runs.End;
            if (!HasStretchTile(collection, start, end))
            {
                continue;
            }

            // HarfBuzz stretches in the order of shaping, which is the reverse of the text in a run shaped in reverse.
            bool reversed = collection[start].IsShapedInReverse;
            if (reversed)
            {
                collection.ReverseGlyphs(start, end - start);
            }

            end = Stretch(collection, start, end);
            if (reversed)
            {
                collection.ReverseGlyphs(start, end - start);
            }
        }
    }

    private static bool HasStretchTile(GlyphPositioningCollection collection, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (collection[i].StretchTile != StretchTile.None)
            {
                return true;
            }
        }

        return false;
    }

    // Returns the end of the run, after the copies of the repeating parts.
    private static int Stretch(GlyphPositioningCollection collection, int start, int end)
    {
        bool rtl = collection[start].ShapingDirection == TextDirection.RightToLeft;
        int i = start;
        while (i < end)
        {
            if (collection[i].StretchTile == StretchTile.None)
            {
                i++;
                continue;
            }

            long fixedWidth = 0;
            long repeatingWidth = 0;
            int fixedCount = 0;
            int repeatingCount = 0;
            int first = i;
            for (; i < end && collection[i].StretchTile != StretchTile.None; i++)
            {
                if (collection[i].StretchTile == StretchTile.Fixed)
                {
                    fixedWidth += collection.GetMetrics(i).FontAdvanceWidth;
                    fixedCount++;
                }
                else
                {
                    repeatingWidth += collection.GetMetrics(i).FontAdvanceWidth;
                    repeatingCount++;
                }
            }

            int last = i;
            long totalWidth = 0;
            for (int c = last; c < end && collection[c].StretchTile == StretchTile.None && IsInWord(collection[c]); c++)
            {
                totalWidth += collection[c].IsInUprightRun ? 0 : collection.GetAdvanceWidth(c);
            }

            long remaining = totalWidth - fixedWidth;
            long copies = 0;
            if (remaining > repeatingWidth && repeatingWidth > 0)
            {
                copies = (remaining / repeatingWidth) - 1;
            }

            // A copy more, with the copies overlapping a little, can fill the width better.
            long overlap = 0;
            if (remaining - (repeatingWidth * (copies + 1)) > 0 && repeatingCount > 0)
            {
                copies++;
                long excess = ((copies + 1) * repeatingWidth) - remaining;
                if (excess > 0)
                {
                    overlap = excess / (copies * repeatingCount);
                    remaining = 0;
                }
            }

            int baseCount = fixedCount + repeatingCount;
            long maxCopies = repeatingCount > 0 && baseCount < MaxStretchGlyphs ? (MaxStretchGlyphs - baseCount) / repeatingCount : 0;
            copies = Math.Min(copies, maxCopies);

            long x = remaining / 2;
            for (int k = first; k < last; k++)
            {
                int width = collection.GetMetrics(k).FontAdvanceWidth;
                long repeat = collection[k].StretchTile == StretchTile.Repeating ? copies + 1 : 1;
                for (int n = 0; n < repeat; n++)
                {
                    if (n > 0)
                    {
                        collection.InsertCopy(k++);
                        last++;
                        end++;
                    }

                    if (rtl)
                    {
                        x -= width;
                        x += n > 0 ? overlap : 0;
                    }

                    collection.PlaceStretchTile(k, (int)x);
                    if (!rtl)
                    {
                        x += width;
                        x -= n > 0 ? overlap : 0;
                    }
                }
            }

            i = last;
        }

        return end;
    }

    // The glyphs that a stretched glyph stretches over: as in HarfBuzz, those of letters, marks, numbers and symbols,
    // and of unassigned, private-use and default-ignorable characters.
    private static bool IsInWord(GlyphShapingData data)
        => data.IsDefaultIgnorable || CodePoint.GetGeneralCategory(data.UnicodePropertiesCodePoint) is UnicodeCategory.OtherNotAssigned
            or UnicodeCategory.PrivateUse
            or UnicodeCategory.ModifierLetter
            or UnicodeCategory.OtherLetter
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark
            or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.DecimalDigitNumber
            or UnicodeCategory.LetterNumber
            or UnicodeCategory.OtherNumber
            or UnicodeCategory.CurrencySymbol
            or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.MathSymbol
            or UnicodeCategory.OtherSymbol;

    /// <summary>
    /// Marks the glyphs that a multiple substitution made, once <c>stch</c> has applied, as the parts of a glyph to
    /// stretch, as HarfBuzz does (record_stch): the parts at even places are drawn once and those at odd places repeat.
    /// It marks none when the font has no <c>stch</c> for the text.
    /// </summary>
    private void RecordStretchTiles(IGlyphShapingCollection collection, int index, int count)
    {
        if (collection is not GlyphSubstitutionCollection substitutions
            || !substitutions.GetFontMetrics(substitutions[index]).GetGSubTable().TryGetFeatureLookups(StchTag, this.ScriptClass, this.language, this.DisabledFeatureTags, out _))
        {
            return;
        }

        for (int i = index; i < index + count; i++)
        {
            GlyphShapingData data = substitutions[i];
            if (data.IsMultiplied)
            {
                data.StretchTile = data.LigatureComponent % 2 == 1 ? StretchTile.Repeating : StretchTile.Fixed;
            }
        }
    }

    private void ApplyFallback(IGlyphShapingCollection collection, int index, int count)
        => ArabicFallbackShaper.Apply(collection, index, count, this.DisabledFeatureTags);
}
