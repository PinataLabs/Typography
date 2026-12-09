// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// Splits the glyphs of a collection into the runs that a caller of HarfBuzz shapes in a buffer each: runs of one script,
/// one direction, in vertical mixed text one orientation, and, for positioning, one font. A character of the scripts
/// Common, Inherited or Unknown joins the script before it, or the script after it at the start of the text. A caller
/// itemizes text by script first, so each piece of a script run keeps the script of the run, also a piece of digits that
/// runs the other way or of characters that a fallback font draws.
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
/// The end of a run is kept as the number of glyphs after it, as <see cref="IGlyphShapingCollection.RunEnd"/> is, so a
/// substitution that adds or removes glyphs of the current run moves it, and the next run starts after the glyphs that
/// the substitution left.
/// </para>
/// </remarks>
internal struct ShapingRunEnumerator
{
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
            !splitsOrientations || !collection.TextOptions.LayoutMode.IsVerticalMixed() || collection.AreRunOrientationsResolved,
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
    /// Gets the runs that a font positions: each run also has the glyphs of one font. HarfBuzz shapes the glyphs of each
    /// font in a buffer of their own, so a lookup of one font does not see the glyphs of another.
    /// </summary>
    /// <param name="collection">The glyphs to split.</param>
    /// <returns>The enumerator, before the first run.</returns>
    public static ShapingRunEnumerator ByFont(GlyphPositioningCollection collection) => new(collection, collection, true);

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
    /// joins the script before it, or the script after it at the start of the run. Any other character of another
    /// script ends the run, also a combining mark, as in a caller of HarfBuzz that itemizes text by script. A glyph of a run
    /// that the normalizer split keeps the script of that run, <see cref="GlyphShapingData.RunScript"/>.
    /// </summary>
    /// <param name="collection">The glyphs.</param>
    /// <param name="start">The index of the first glyph of the run.</param>
    /// <param name="script">The script of the run.</param>
    /// <returns>The index after the last glyph of the run.</returns>
    public static int GetScriptRunEnd(IGlyphShapingCollection collection, int start, out ScriptClass script)
    {
        script = GetScript(collection, start);
        int end = start + 1;
        while (end < collection.Count)
        {
            ScriptClass next = GetScript(collection, end);
            if (next != script && HasOwnScript(script) && HasOwnScript(next))
            {
                break;
            }

            if (!HasOwnScript(script))
            {
                script = next;
            }

            end++;
        }

        return end;
    }

    /// <summary>
    /// Gets a value indicating whether the script is one of its own: not Common, Inherited or Unknown.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns><see langword="true"/> if the script is one of its own.</returns>
    public static bool HasOwnScript(ScriptClass script)
        => script is not ScriptClass.Common and not ScriptClass.Unknown and not ScriptClass.Inherited;

    private static ScriptClass GetScript(IGlyphShapingCollection collection, int index)
        => collection[index].RunScript ?? collection.TextOptions.GetScriptClass(collection[index].CodePoint);
}
