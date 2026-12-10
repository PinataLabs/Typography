// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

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
    /// Gets the least number of characters of a word that stay before a hyphen.
    /// </summary>
    public int LeftMin { get; }

    /// <summary>
    /// Gets the least number of characters of a word that stay after a hyphen.
    /// </summary>
    public int RightMin { get; }

    /// <summary>
    /// Reads TeX hyphenation patterns.
    /// <para>
    /// The reader holds the patterns of the <c>\patterns{...}</c> command, and the exceptions of the
    /// <c>\hyphenation{...}</c> command, whose words mark their hyphens with <c>-</c>. A <c>%</c> starts a comment that
    /// ends with the line. A reader that holds no <c>\patterns</c> command is read as a list of patterns, separated by
    /// white space. The files of the hyph-utf8 project are in this form.
    /// </para>
    /// </summary>
    /// <param name="reader">The reader of the pattern file.</param>
    /// <param name="leftMin">The least number of characters of a word before a hyphen.</param>
    /// <param name="rightMin">The least number of characters of a word after a hyphen.</param>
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
        if (!text.Contains("\\patterns", StringComparison.Ordinal))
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
    /// <param name="word">The word. The patterns are in lower case, so the letters are lowered first.</param>
    /// <returns>
    /// The indices in <paramref name="word"/>, in ascending order, where a hyphen may follow the character before the
    /// index. The result leaves <see cref="LeftMin"/> characters before the first hyphen and <see cref="RightMin"/>
    /// after the last, except in a word that the patterns list as an exception.
    /// </returns>
    public int[] Hyphenate(ReadOnlySpan<char> word)
    {
        // The code points of the word, and the index of each in the word.
        List<int> letters = new(word.Length + 2) { '.' };
        List<int> indices = new(word.Length + 2) { 0 };
        string lowered = word.ToString().ToLowerInvariant();
        for (int i = 0; i < lowered.Length;)
        {
            int length = char.IsHighSurrogate(lowered[i]) && i + 1 < lowered.Length && char.IsLowSurrogate(lowered[i + 1]) ? 2 : 1;
            letters.Add(length == 2 ? char.ConvertToUtf32(lowered, i) : lowered[i]);
            indices.Add(i);
            i += length;
        }

        int count = letters.Count - 1;
        letters.Add('.');
        indices.Add(lowered.Length);

        if (this.exceptions.TryGetValue(lowered, out int[]? known))
        {
            // The exception counts code points.
            int[] result = new int[known.Length];
            for (int i = 0; i < known.Length; i++)
            {
                result[i] = indices[known[i] + 1];
            }

            return result;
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
            if ((scores[before + 1] & 1) == 1)
            {
                points.Add(indices[before + 1]);
            }
        }

        return [.. points];
    }

    private void AddPattern(string token)
    {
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

    // An exception is a word with a hyphen at each place where it may break, such as "as-so-ciate".
    private void AddException(string token)
    {
        StringBuilder word = new();
        List<int> points = [];
        int count = 0;
        for (int i = 0; i < token.Length; i++)
        {
            if (token[i] == '-')
            {
                points.Add(count);
                continue;
            }

            word.Append(token[i]);
            if (!char.IsLowSurrogate(token[i]))
            {
                count++;
            }
        }

        if (word.Length == 0)
        {
            throw new FormatException($"The hyphenation exception '{token}' has no letters.");
        }

        // The points are in code points, and Hyphenate maps them to indices.
        this.exceptions[word.ToString().ToLowerInvariant()] = points.ToArray();
    }

    private sealed class Node
    {
        public Dictionary<int, Node> Children { get; } = [];

        public int[]? Values { get; set; }
    }
}
