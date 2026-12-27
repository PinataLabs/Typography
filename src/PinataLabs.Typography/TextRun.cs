// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Represents a run of text spanning a series of graphemes within a string.
/// </summary>
public class TextRun
{
    /// <summary>
    /// Gets or sets the inclusive start index of the first grapheme in this <see cref="TextRun"/>.
    /// </summary>
    public int Start { get; set; }

    /// <summary>
    /// Gets or sets the exclusive end index of the last grapheme in this <see cref="TextRun"/>.
    /// </summary>
    public int End { get; set; }

    /// <summary>
    /// Gets or sets the font for this run.
    /// </summary>
    public Font? Font { get; set; }

    /// <summary>
    /// Gets or sets the text attributes applied to this run.
    /// </summary>
    public TextAttributes TextAttributes { get; set; }

    /// <summary>
    /// Gets or sets the text decorations applied to this run.
    /// </summary>
    public TextDecorations TextDecorations { get; set; }

    /// <summary>
    /// Gets or sets the OpenType features that the shaping turns on or off for this run. They merge with
    /// <see cref="TextOptions.Features"/> by tag, and an entry here wins. <see langword="null"/>, the default, takes the
    /// features of the options alone.
    /// </summary>
    /// <remarks>
    /// The text is shaped in a run of its own wherever the features or the language change, as a caller of HarfBuzz
    /// shapes a buffer for each, so a ligature does not form across that boundary.
    /// </remarks>
    public IReadOnlyList<ShapingFeature>? Features { get; set; }

    /// <summary>
    /// Gets or sets the tag of the OpenType language system of this run, such as <c>Tag.Parse("TRK ")</c>.
    /// <see langword="null"/>, the default, takes <see cref="TextOptions.Language"/>.
    /// </summary>
    public Tag? Language { get; set; }

    /// <summary>
    /// Gets or sets the shaping context of the glyphs of this run, which <see cref="SetShapingContexts"/> gives.
    /// <see langword="null"/> takes the context of the collection of glyphs.
    /// </summary>
    internal ShapingContext? ShapingContext { get; set; }

    /// <summary>
    /// Returns the slice of the given text representing this <see cref="TextRun"/>.
    /// </summary>
    /// <param name="text">The text to slice.</param>
    /// <returns>The <see cref="ReadOnlySpan{Char}"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> Slice(ReadOnlySpan<char> text)
    {
        ValidateRange(this.Start, this.End);

        // Convert grapheme indices into char indices so we can slice
        int chars = 0;
        int count = 0;
        int start = 0;
        int length = 0;
        SpanGraphemeEnumerator graphemeEnumerator = new(text);
        while (graphemeEnumerator.MoveNext())
        {
            if (count == this.Start)
            {
                start = chars;
            }

            SpanCodePointEnumerator codePointEnumerator = new(graphemeEnumerator.Current);
            while (codePointEnumerator.MoveNext())
            {
                chars += codePointEnumerator.Current.Utf16SequenceLength;
                length = chars - start;
            }

            if (++count == this.End)
            {
                break;
            }
        }

        return text.Slice(start, length);
    }

    /// <summary>
    /// Creates a shallow copy of this run. The copy has the same runtime type as the original,
    /// so state added by derived classes is carried over without them having to participate.
    /// </summary>
    /// <returns>The copied <see cref="TextRun"/>.</returns>
    internal TextRun Clone() => (TextRun)this.MemberwiseClone();

    /// <summary>
    /// Gives each of the layout's own runs the context that shapes its glyphs, with their features resolved once. Runs
    /// whose features and language shape alike share one instance, and a run that sets neither has the one of the
    /// text, so <see cref="Tables.AdvancedTypographic.ShapingRunEnumerator"/> cuts the text only where they change.
    /// </summary>
    /// <param name="runs">The runs, which the layout copied from those of the caller.</param>
    /// <param name="options">The options of the text.</param>
    /// <param name="shaping">The shaping context of the options.</param>
    internal static void SetShapingContexts(IReadOnlyList<TextRun> runs, TextOptions options, ShapingContext shaping)
    {
        Dictionary<(Tag? Language, ResolvedFeatures Features), ShapingContext>? distinct = null;
        foreach (TextRun run in runs)
        {
            if (run.Features is null && run.Language is null)
            {
                run.ShapingContext = shaping;
                continue;
            }

            Tag? language = run.Language ?? options.Language;
            ResolvedFeatures runFeatures = run.Features is null ? shaping.Features : ResolvedFeatures.Of(options, run.Features);
            distinct ??= new() { [(shaping.Language, shaping.Features)] = shaping };
            if (!distinct.TryGetValue((language, runFeatures), out ShapingContext? runShaping))
            {
                runShaping = new ShapingContext(options, runFeatures, language);
                distinct.Add((language, runFeatures), runShaping);
            }

            run.ShapingContext = runShaping;
        }
    }

    /// <inheritdoc/>
    public override string ToString()
        => $"[TextRun: Start={this.Start}, End={this.End}, TextAttributes={this.TextAttributes}]";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateRange(int start, int end)
    {
        if (start < 0 || end < 0)
        {
            throw new ArgumentOutOfRangeException($"Start '{start}' and End '{end}' must be greater or equal to zero.");
        }

        if (end <= start)
        {
            throw new ArgumentOutOfRangeException($"End '{end}' must be greater than Start '{start}'.");
        }
    }
}
