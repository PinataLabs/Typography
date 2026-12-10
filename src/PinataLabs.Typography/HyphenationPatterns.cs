// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// The hyphenation patterns of a language, which <see cref="Hyphens.Auto"/> uses to find where a word may break.
/// <para>
/// The patterns are TeX patterns, as Liang's algorithm uses them: a pattern is letters with digits between them, and
/// an odd digit allows a hyphen at its place while an even digit forbids one, the highest digit of all the patterns that
/// match deciding. The caller supplies the patterns with <see cref="Load"/>. The package ships none, because the
/// licences of the pattern files differ.
/// </para>
/// </summary>
public sealed class HyphenationPatterns
{
    private readonly Node root = new();
    private readonly Dictionary<string, int[]> exceptions = new(StringComparer.Ordinal);
    private int maxPatternLength;

    private HyphenationPatterns(int leftMin, int rightMin)
    {
        this.LeftMin = leftMin;
        this.RightMin = rightMin;
    }

    /// <summary>
    /// Gets the least number of letters of a word that stay before a hyphen. A letter with its combining marks counts once.
    /// </summary>
    public int LeftMin { get; }

    /// <summary>
    /// Gets the least number of letters of a word that stay after a hyphen. A letter with its combining marks counts once.
    /// </summary>
    public int RightMin { get; }

    /// <summary>
    /// Reads TeX hyphenation patterns.
    /// <para>
    /// The reader holds the patterns of the <c>\patterns{...}</c> command, and the exceptions of the
    /// <c>\hyphenation{...}</c> command, whose words mark their hyphens with <c>-</c>. A <c>%</c> starts a comment that
    /// ends with the line. A reader that holds neither command is read as a list of patterns, separated by
    /// white space. The files of the hyph-utf8 project are in this form.
    /// </para>
    /// </summary>
    /// <param name="reader">The reader of the pattern file.</param>
    /// <param name="leftMin">The least number of letters of a word before a hyphen.</param>
    /// <param name="rightMin">The least number of letters of a word after a hyphen.</param>
    /// <returns>The patterns.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="leftMin"/> or <paramref name="rightMin"/> is less than 1.</exception>
    /// <exception cref="FormatException">A pattern or an exception is not valid.</exception>
    public static HyphenationPatterns Load(TextReader reader, int leftMin = 2, int rightMin = 3)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentOutOfRangeException.ThrowIfLessThan(leftMin, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rightMin, 1);

        StringBuilder content = new();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            int comment = line.IndexOf('%');
            content.Append(comment >= 0 ? line.AsSpan(0, comment) : line.AsSpan()).Append('\n');
        }

        string text = content.ToString();
        HyphenationPatterns patterns = new(leftMin, rightMin);
        if (!text.Contains("\\patterns", StringComparison.Ordinal) && !text.Contains("\\hyphenation", StringComparison.Ordinal))
        {
            foreach (string token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                patterns.AddPattern(token);
            }

            return patterns;
        }

        // Outside a command the text is ignored: the other commands of a pattern file, such as \lccode, set up TeX.
        bool? inPatterns = null;
        int i = 0;
        while (i < text.Length)
        {
            if (inPatterns is null)
            {
                int patternsAt = text.IndexOf("\\patterns", i, StringComparison.Ordinal);
                int exceptionsAt = text.IndexOf("\\hyphenation", i, StringComparison.Ordinal);
                if (patternsAt < 0 && exceptionsAt < 0)
                {
                    break;
                }

                bool isPatterns = exceptionsAt < 0 || (patternsAt >= 0 && patternsAt < exceptionsAt);
                int start = isPatterns ? patternsAt : exceptionsAt;
                int brace = text.IndexOf('{', start);
                if (brace < 0)
                {
                    throw new FormatException("A hyphenation command has no opening brace.");
                }

                inPatterns = isPatterns;
                i = brace + 1;
                continue;
            }

            int close = text.IndexOf('}', i);
            if (close < 0)
            {
                throw new FormatException("A hyphenation command has no closing brace.");
            }

            foreach (string token in text.Substring(i, close - i).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (inPatterns == true)
                {
                    patterns.AddPattern(token);
                }
                else
                {
                    patterns.AddException(token);
                }
            }

            inPatterns = null;
            i = close + 1;
        }

        return patterns;
    }

    /// <summary>
    /// Finds where a word may break.
    /// </summary>
    /// <param name="word">
    /// The word. The patterns are in lower case, so the letters are lowered first. A letter with its combining marks is
    /// one letter, and a word of decomposed letters (NFD) breaks where the same word of composed letters (NFC) does.
    /// </param>
    /// <returns>
    /// The indices in <paramref name="word"/>, in ascending order, where a hyphen may follow the character before the
    /// index, never between a letter and its marks. The result leaves <see cref="LeftMin"/> letters before the first
    /// hyphen and <see cref="RightMin"/> after the last, except in a word that the patterns list as an exception.
    /// </returns>
    public int[] Hyphenate(ReadOnlySpan<char> word)
    {
        // The word as the patterns see it: the code points of its grapheme clusters, each composed (NFC) and lowered,
        // between the dots that mark the edges of a word. A break goes between grapheme clusters, so it is where a
        // grapheme cluster starts: its index in the word, and the index in the letters of its first code point.
        List<int> letters = new(word.Length + 2) { '.' };
        List<int> starts = new(word.Length + 1);
        List<int> firstLetters = new(word.Length + 1);
        StringBuilder composed = new(word.Length);
        SpanGraphemeEnumerator graphemes = new(word);
        int index = 0;
        while (graphemes.MoveNext())
        {
            ReadOnlySpan<char> grapheme = graphemes.Current;
            starts.Add(index);
            firstLetters.Add(letters.Count);
            index += grapheme.Length;

            string lowered = ComposeAndLower(grapheme.ToString());
            composed.Append(lowered);
            AddLetters(lowered, letters);
        }

        int count = starts.Count;
        starts.Add(index);
        firstLetters.Add(letters.Count);
        letters.Add('.');

        if (this.exceptions.TryGetValue(composed.ToString(), out int[]? known))
        {
            // The exception counts code points, and a point is a break only where a grapheme cluster starts.
            List<int> result = new(known.Length);
            foreach (int point in known)
            {
                int grapheme = firstLetters.BinarySearch(point + 1);
                if (grapheme > 0 && grapheme < count)
                {
                    result.Add(starts[grapheme]);
                }
            }

            return [.. result];
        }

        // The score between letters[j - 1] and letters[j].
        int[] scores = new int[letters.Count + 1];
        for (int start = 0; start < letters.Count; start++)
        {
            Node? node = this.root;
            for (int end = start; end < letters.Count && end - start < this.maxPatternLength; end++)
            {
                if (!node.Children.TryGetValue(letters[end], out node))
                {
                    break;
                }

                if (node.Values is int[] values)
                {
                    for (int k = 0; k < values.Length; k++)
                    {
                        scores[start + k] = Math.Max(scores[start + k], values[k]);
                    }
                }
            }
        }

        List<int> points = [];
        for (int before = this.LeftMin; before <= count - this.RightMin; before++)
        {
            if ((scores[firstLetters[before]] & 1) == 1)
            {
                points.Add(starts[before]);
            }
        }

        return [.. points];
    }

    // The word in NFC, lowered. Text that is not valid UTF-16 stays as it is.
    private static string ComposeAndLower(string text)
    {
        if (text.Length > 1 || (text.Length == 1 && text[0] >= 0x80))
        {
            try
            {
                text = text.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
            }
        }

        return text.ToLowerInvariant();
    }

    private static void AddLetters(string text, List<int> letters)
    {
        for (int i = 0; i < text.Length;)
        {
            int length = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
            letters.Add(length == 2 ? char.ConvertToUtf32(text, i) : text[i]);
            i += length;
        }
    }

    private void AddPattern(string token)
    {
        token = ComposeAndLower(token);
        List<int> letters = [];
        List<int> values = [0];
        for (int i = 0; i < token.Length;)
        {
            char c = token[i];
            if (c is >= '0' and <= '9')
            {
                values[^1] = c - '0';
                i++;
                continue;
            }

            int length = char.IsHighSurrogate(c) && i + 1 < token.Length && char.IsLowSurrogate(token[i + 1]) ? 2 : 1;
            letters.Add(length == 2 ? char.ConvertToUtf32(token, i) : c);
            values.Add(0);
            i += length;
        }

        if (letters.Count == 0)
        {
            throw new FormatException($"The hyphenation pattern '{token}' has no letters.");
        }

        Node node = this.root;
        foreach (int letter in letters)
        {
            if (!node.Children.TryGetValue(letter, out Node? next))
            {
                next = new();
                node.Children.Add(letter, next);
            }

            node = next;
        }

        node.Values = values.ToArray();
        this.maxPatternLength = Math.Max(this.maxPatternLength, letters.Count);
    }

    // An exception is a word with a hyphen at each place where it may break, such as "as-so-ciate". A hyphen at an edge
    // of the word breaks nothing, so it is dropped.
    private void AddException(string token)
    {
        StringBuilder word = new();
        List<int> points = [];
        int count = 0;
        foreach (string part in token.Split('-'))
        {
            if (part.Length == 0)
            {
                continue;
            }

            string letters = ComposeAndLower(part);

            if (count > 0)
            {
                points.Add(count);
            }

            word.Append(letters);
            foreach (char c in letters)
            {
                if (!char.IsLowSurrogate(c))
                {
                    count++;
                }
            }
        }

        if (word.Length == 0)
        {
            throw new FormatException($"The hyphenation exception '{token}' has no letters.");
        }

        // The points are in code points, and Hyphenate maps them to indices.
        this.exceptions[word.ToString()] = points.ToArray();
    }

    private sealed class Node
    {
        public Dictionary<int, Node> Children { get; } = [];

        public int[]? Values { get; set; }
    }
}
