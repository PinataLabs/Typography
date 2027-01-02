// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Diagnostics;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// Splits the glyphs of a collection into the runs that a caller of HarfBuzz shapes in a buffer each: runs of one script
/// and one set of features and language, one direction, in vertical mixed text one orientation, and, for positioning, one
/// font. A character of the scripts Common, Inherited or Unknown joins the script before it, or the script after it at
/// the start of the text. Han, Hiragana and Katakana are one script run in Japanese text, as
/// <see cref="GetScriptRunEnd"/> says. A caller itemizes text by script first, so each piece of a script run keeps the
/// script of the run, also a piece of digits that runs the other way or of characters that a fallback font draws.
/// </summary>
/// <remarks>
/// <para>
/// Every glyph of a grapheme cluster keeps the orientation of the first glyph of the cluster, as in CSS: a mark that of
/// its base, and the ZWJ and the emoji of an emoji ZWJ sequence that of the first emoji. The grapheme clusters are those
/// of <see cref="GlyphShapingData.Grapheme"/>, as font fallback takes them too. GSUB gives each glyph that orientation,
/// <see cref="GlyphShapingData.IsInUprightRun"/>, before it shapes the runs, so a mark after a ligature of two grapheme
/// clusters, a glyph that a shaper moves, and a mark of a fallback font keep the orientation of their grapheme cluster.
/// A glyph of another font ends a run, also a default-ignorable one.
/// </para>
/// <para>
/// The features and the language of a glyph are those of the context of its text run, <see cref="GetContext"/>. Text runs
/// whose features and language shape alike share one instance of the context, so a script run ends where the instance
/// changes. A caller of HarfBuzz shapes text of other features or another language in a buffer of its own, which it
/// itemizes by script on its own, so the normalizer, GSUB and GPOS all see the same script runs.
/// </para>
/// <para>
/// The end of a run is kept as the number of glyphs after it, as <see cref="IGlyphShapingCollection.RunEnd"/> is, so a
/// substitution that adds or removes glyphs of the current run moves it, and the next run starts after the glyphs that
/// the substitution left.
/// </para>
/// </remarks>
internal struct ShapingRunEnumerator
{
    private static readonly Tag JapaneseLanguage = Tag.Parse("JAN ");

    private readonly IGlyphShapingCollection collection;
    private readonly GlyphPositioningCollection? fonts;
    private readonly bool splitsOrientations;
    private int glyphsAfterRun;
    private int glyphsAfterScriptRun;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapingRunEnumerator"/> struct, before the first run.
    /// </summary>
    /// <param name="collection">The glyphs to split.</param>
    public ShapingRunEnumerator(IGlyphShapingCollection collection)
        : this(collection, null, true)
    {
    }

    private ShapingRunEnumerator(IGlyphShapingCollection collection, GlyphPositioningCollection? fonts, bool splitsOrientations)
    {
        Debug.Assert(
            !splitsOrientations || !collection.Context.LayoutMode.IsVerticalMixed() || collection.AreRunOrientationsResolved,
            "The runs of vertical mixed text split by orientation, which GlyphSubstitutionCollection.ResolveRunOrientations gives.");
        this.collection = collection;
        this.fonts = fonts;
        this.splitsOrientations = splitsOrientations;
        this.glyphsAfterRun = collection.Count;
        this.glyphsAfterScriptRun = collection.Count;
    }

    /// <summary>
    /// Gets the index of the first glyph of the run.
    /// </summary>
    public int Start { get; private set; }

    /// <summary>
    /// Gets the index after the last glyph of the run.
    /// </summary>
    public readonly int End => this.collection.Count - this.glyphsAfterRun;

    /// <summary>
    /// Gets the number of glyphs of the run.
    /// </summary>
    public readonly int Count => this.End - this.Start;

    /// <summary>
    /// Gets the script of the run.
    /// </summary>
    public ScriptClass Script { get; private set; }

    /// <summary>
    /// Gets the shaping context of the run.
    /// </summary>
    public readonly ShapingContext Context => GetContext(this.collection, this.Start);

    /// <summary>
    /// Gets the runs that a font positions: each run also has the glyphs of one font. HarfBuzz shapes the glyphs of each
    /// font in a buffer of their own, so a lookup of one font does not see the glyphs of another.
    /// </summary>
    /// <param name="collection">The glyphs to split.</param>
    /// <returns>The enumerator, before the first run.</returns>
    public static ShapingRunEnumerator ByFont(GlyphPositioningCollection collection) => new(collection, collection, true);

    /// <summary>
    /// Gets the runs of <see cref="ByFont"/>, for the passes that position them. Positioning neither adds nor removes
    /// glyphs and leaves each glyph in its run, so the runs stay the same from pass to pass.
    /// </summary>
    /// <param name="collection">The glyphs to split.</param>
    /// <returns>The runs.</returns>
    public static List<ShapingRun> GetFontRuns(GlyphPositioningCollection collection)
    {
        List<ShapingRun> list = [];
        ShapingRunEnumerator runs = ByFont(collection);
        while (runs.MoveNext())
        {
            list.Add(new(runs.Start, runs.End, runs.Script, runs.Context));
        }

        return list;
    }

    /// <summary>
    /// Gets the runs of one script and one direction, which do not split by orientation, for the glyphs whose orientation
    /// is not resolved yet.
    /// </summary>
    /// <param name="collection">The glyphs to split.</param>
    /// <returns>The enumerator, before the first run.</returns>
    public static ShapingRunEnumerator ByScriptAndDirection(IGlyphShapingCollection collection) => new(collection, null, false);

    /// <summary>
    /// Moves to the run after the current one.
    /// </summary>
    /// <returns><see langword="true"/> if there is a run after the current one.</returns>
    public bool MoveNext()
    {
        int start = this.End;
        if (start >= this.collection.Count)
        {
            return false;
        }

        if (start >= this.collection.Count - this.glyphsAfterScriptRun)
        {
            this.glyphsAfterScriptRun = this.collection.Count - GetScriptRunEnd(this.collection, start, out ScriptClass script);
            this.Script = script;
        }

        this.Start = start;
        this.glyphsAfterRun = this.collection.Count - this.GetRunEnd(start, this.collection.Count - this.glyphsAfterScriptRun);
        return true;
    }

    private readonly int GetRunEnd(int start, int scriptRunEnd)
    {
        GlyphShapingData first = this.collection[start];
        FontMetrics? font = this.fonts?.GetMetrics(start).FontMetrics;
        int end = start + 1;
        while (end < scriptRunEnd)
        {
            GlyphShapingData data = this.collection[end];
            if (data.Direction != first.Direction
                || (this.splitsOrientations && data.IsInUprightRun != first.IsInUprightRun)
                || (font is not null && this.fonts!.GetMetrics(end).FontMetrics != font))
            {
                break;
            }

            end++;
        }

        return end;
    }

    /// <summary>
    /// Gets the end of the script run that starts at a glyph. A character of the scripts Common, Inherited or Unknown
    /// joins the script before it, or the script after it at the start of the run. A character of another script whose
    /// Script_Extensions contain the script of the run stays in the run, as <see cref="ScriptExtensions"/> says, and a run
    /// whose first character with a script has Script_Extensions takes the script of the next character with a script
    /// when they contain it. Any other character of another script ends the run, also a combining mark, as in a caller of
    /// HarfBuzz that itemizes text by script. A glyph of a run that the normalizer split keeps the script of that run,
    /// <see cref="GlyphShapingData.RunScript"/>. A glyph of another context than the first, <see cref="GetContext"/>, ends
    /// the run too.
    /// </summary>
    /// <remarks>
    /// Han, Hiragana and Katakana are one run in Japanese text, so that a lookup of a Japanese font between a kanji and a
    /// kana applies (issue #204). Text is Japanese when its language is Japanese, or when it has no language and the
    /// paragraph of the character has Hiragana or Katakana. A paragraph ends after each character of bidi class B.
    /// <see cref="HanAndKana"/> gives the script of the run, which <see cref="TextItemizer"/> gives too.
    /// </remarks>
    /// <param name="collection">The glyphs.</param>
    /// <param name="start">The index of the first glyph of the run.</param>
    /// <param name="script">The script of the run.</param>
    /// <returns>The index after the last glyph of the run.</returns>
    public static int GetScriptRunEnd(IGlyphShapingCollection collection, int start, out ScriptClass script)
    {
        script = GetScript(collection, start);
        ShapingContext context = GetContext(collection, start);
        TextRun textRun = collection[start].TextRun;

        // The last character of the run that has a script of its own, once the run has one.
        int last = start;

        // Whether the character at last is the only one of the run with a script of its own.
        bool isOnly = HasOwnScript(script);
        int end = start + 1;
        while (end < collection.Count)
        {
            GlyphShapingData data = collection[end];
            if (data.TextRun != textRun && GetContext(collection, end) != context)
            {
                break;
            }

            ScriptClass next = data.RunScript ?? context.GetScriptClass(data.CodePoint);
            if (!HasOwnScript(script))
            {
                script = next;
                last = end;
                isOnly = HasOwnScript(next);
            }
            else if (HasOwnScript(next))
            {
                if (HanAndKana.Contains(script) && HanAndKana.Contains(next))
                {
                    if (!AreInOneJapaneseRun(collection, script, last, next, end))
                    {
                        break;
                    }

                    script = HanAndKana.Join(script, next);
                }
                else if (next != script && !ScriptExtensions.Contains(collection[end].CodePoint, script))
                {
                    if (!isOnly || !ScriptExtensions.Contains(collection[last].CodePoint, next))
                    {
                        break;
                    }

                    script = next;
                }

                last = end;
                isOnly = false;
            }

            end++;
        }

        return end;
    }

    /// <summary>
    /// Gets the shaping context of a glyph: that of its text run, or that of the collection when the run has none.
    /// </summary>
    /// <param name="collection">The glyphs.</param>
    /// <param name="index">The index of the glyph.</param>
    /// <returns>The context.</returns>
    public static ShapingContext GetContext(IGlyphShapingCollection collection, int index)
        => collection[index].TextRun.ShapingContext ?? collection.Context;

    /// <summary>
    /// Gets a value indicating whether the script is one of its own: not Common, Inherited or Unknown.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns><see langword="true"/> if the script is one of its own.</returns>
    public static bool HasOwnScript(ScriptClass script)
        => script is not ScriptClass.Common and not ScriptClass.Unknown and not ScriptClass.Inherited;

    // Whether the character at end, of Han or kana, continues the run of Han or kana whose last character is at last.
    private static bool AreInOneJapaneseRun(IGlyphShapingCollection collection, ScriptClass script, int last, ScriptClass next, int end)
    {
        // The context of the run does not change in it, so neither does its language.
        Tag? language = GetContext(collection, end).Language;
        if (language is not null)
        {
            return language == JapaneseLanguage || next == script;
        }

        // Two characters of one paragraph have one script, or one of them is kana and makes the paragraph Japanese. The scan
        // starts at last, which is the paragraph separator itself when the normalizer gave it the script of its run.
        int separator = last;
        while (separator < end && !IsParagraphSeparator(collection, separator))
        {
            separator++;
        }

        if (separator == end)
        {
            return true;
        }

        bool lastIsJapanese = IsInParagraphWithKana(collection, last);
        bool nextIsJapanese = IsInParagraphWithKana(collection, end);
        return lastIsJapanese ? nextIsJapanese : !nextIsJapanese && next == script;
    }

    private static bool IsInParagraphWithKana(IGlyphShapingCollection collection, int index)
    {
        for (int i = index; i >= 0 && (i == index || !IsParagraphSeparator(collection, i)); i--)
        {
            if (HanAndKana.IsKana(GetContext(collection, i).GetScriptClass(collection[i].CodePoint)))
            {
                return true;
            }
        }

        for (int i = index + 1; i < collection.Count && !IsParagraphSeparator(collection, i - 1); i++)
        {
            if (HanAndKana.IsKana(GetContext(collection, i).GetScriptClass(collection[i].CodePoint)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsParagraphSeparator(IGlyphShapingCollection collection, int index)
        => CodePoint.GetBidiClass(collection[index].CodePoint).CharacterType == BidiCharacterType.ParagraphSeparator;

    private static ScriptClass GetScript(IGlyphShapingCollection collection, int index)
        => collection[index].RunScript ?? GetContext(collection, index).GetScriptClass(collection[index].CodePoint);
}
