// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using PinataLabs.Typography.Unicode.Resources;

namespace PinataLabs.Typography.Unicode;

internal static class UnicodeData
{
    private static readonly Lazy<UnicodeTrie> LazyBidiTrie = new(() => GetBidiTrie());
    private static readonly Lazy<UnicodeTrie> LazyBidiMirrorTrie = new(() => GetBidiMirrorTrie());
    private static readonly Lazy<UnicodeTrie> LazyGraphemeTrie = new(() => GetGraphemeTrie());
    private static readonly Lazy<UnicodeTrie> LazyLineBreakTrie = new(() => GetLineBreakTrie());
    private static readonly Lazy<UnicodeTrie> LazyWordBreakTrie = new(() => GetWordBreakTrie());
    private static readonly Lazy<UnicodeTrie> LazySentenceBreakTrie = new(() => GetSentenceBreakTrie());
    private static readonly Lazy<UnicodeTrie> LazyScriptTrie = new(() => GetScriptTrie());
    private static readonly Lazy<UnicodeTrie> LazyScriptExtensionsTrie = new(() => GetScriptExtensionsTrie());
    private static readonly Lazy<UnicodeTrie> LazyCategoryTrie = new(() => GetCategoryTrie());
    private static readonly Lazy<UnicodeTrie> LazyArabicShapingTrie = new(() => GetArabicShapingTrie());
    private static readonly Lazy<UnicodeTrie> LazyIndicSyllabicCategoryTrie = new(() => GetIndicSyllabicCategoryTrie());
    private static readonly Lazy<UnicodeTrie> LazyIndicPositionalCategoryTrie = new(() => GetIndicPositionalCategoryTrie());
    private static readonly Lazy<UnicodeTrie> LazyVerticalOrientationTrie = new(() => GetVerticalOrientationTrie());
    private static readonly Lazy<UnicodeTrie> LazyUniversalShapingTrie = new(() => GetUniversalShapingTrie());
    private static readonly Lazy<UnicodeTrie> LazyIndicShapingTrie = new(() => GetIndicShapingTrie());
    private static readonly Lazy<UnicodeTrie> LazyCombiningClassTrie = new(() => GetCombiningClassTrie());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetBidiData(uint codePoint) => LazyBidiTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetBidiMirror(uint codePoint) => LazyBidiMirrorTrie.Value.Get(codePoint);

    /// <summary>
    /// Gets the grapheme trie value, which <see cref="TrieValueLayout"/> takes apart.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetGraphemeValue(uint codePoint) => LazyGraphemeTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static GraphemeClusterClass GetGraphemeClusterClass(uint codePoint)
        => TrieValueLayout.GetGraphemeClusterClass(GetGraphemeValue(codePoint));

    /// <summary>
    /// Gets the line break trie value, which <see cref="TrieValueLayout"/> takes apart.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetLineBreakValue(uint codePoint) => LazyLineBreakTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static LineBreakClass GetLineBreakClass(uint codePoint)
        => TrieValueLayout.GetLineBreakClass(GetLineBreakValue(codePoint));

    /// <summary>
    /// Gets the word break trie value, which <see cref="TrieValueLayout"/> takes apart.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetWordBreakValue(uint codePoint) => LazyWordBreakTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static SentenceBreakClass GetSentenceBreakClass(uint codePoint)
        => (SentenceBreakClass)LazySentenceBreakTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ScriptClass GetScriptClass(uint codePoint) => (ScriptClass)LazyScriptTrie.Value.Get(codePoint);

    /// <summary>
    /// Gets the Script_Extensions of the code point, or an empty set when they are its Script alone.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ScriptClass[] GetScriptExtensions(uint codePoint) => ScriptExtensionsData.Sets[LazyScriptExtensionsTrie.Value.Get(codePoint)];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetJoiningClass(uint codePoint) => LazyArabicShapingTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static UnicodeCategory GetUnicodeCategory(uint codePoint) => (UnicodeCategory)LazyCategoryTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IndicSyllabicCategory GetIndicSyllabicCategory(uint codePoint) => (IndicSyllabicCategory)LazyIndicSyllabicCategoryTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IndicPositionalCategory GetIndicPositionalCategory(uint codePoint) => (IndicPositionalCategory)LazyIndicPositionalCategoryTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static VerticalOrientationType GetVerticalOrientation(uint codePoint) => (VerticalOrientationType)LazyVerticalOrientationTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetUniversalShapingSymbolCount(uint codePoint) => (int)LazyUniversalShapingTrie.Value.Get(codePoint);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetIndicShapingProperties(uint codePoint) => (int)LazyIndicShapingTrie.Value.Get(codePoint);

    /// <summary>
    /// Gets the place of the character in the order that a shaper sorts combining marks by, in the low byte.
    /// It is 0 for a starter. <see cref="CanonicalMappingData.ArabicModifierMark"/> flags an Arabic modifier mark.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetCombiningClassData(uint codePoint) => LazyCombiningClassTrie.Value.Get(codePoint);

    private static UnicodeTrie GetBidiTrie() => new(BidiTrie.DeflatedData);

    private static UnicodeTrie GetBidiMirrorTrie() => new(BidiMirrorTrie.DeflatedData);

    private static UnicodeTrie GetGraphemeTrie() => new(GraphemeTrie.DeflatedData);

    private static UnicodeTrie GetLineBreakTrie() => new(LineBreakTrie.DeflatedData);

    private static UnicodeTrie GetWordBreakTrie() => new(WordBreakTrie.DeflatedData);

    private static UnicodeTrie GetSentenceBreakTrie() => new(SentenceBreakTrie.DeflatedData);

    private static UnicodeTrie GetScriptTrie() => new(ScriptTrie.DeflatedData);

    private static UnicodeTrie GetScriptExtensionsTrie() => new(ScriptExtensionsTrie.DeflatedData);

    private static UnicodeTrie GetCategoryTrie() => new(UnicodeCategoryTrie.DeflatedData);

    private static UnicodeTrie GetArabicShapingTrie() => new(ArabicShapingTrie.DeflatedData);

    private static UnicodeTrie GetIndicSyllabicCategoryTrie() => new(IndicSyllabicCategoryTrie.DeflatedData);

    private static UnicodeTrie GetIndicPositionalCategoryTrie() => new(IndicPositionalCategoryTrie.DeflatedData);

    private static UnicodeTrie GetVerticalOrientationTrie() => new(VerticalOrientationTrie.DeflatedData);

    private static UnicodeTrie GetUniversalShapingTrie() => new(UniversalShapingTrie.DeflatedData);

    private static UnicodeTrie GetIndicShapingTrie() => new(IndicShapingTrie.DeflatedData);

    private static UnicodeTrie GetCombiningClassTrie() => new(CombiningClassTrie.DeflatedData);
}
