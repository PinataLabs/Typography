// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The scripts that are one run in Japanese text: Han, Hiragana and Katakana (issue #204). <see cref="TextItemizer"/> and
/// the shaper of PinataLabs.Typography join them in the same way, and each says when text is Japanese.
/// </summary>
/// <remarks>
/// A run of Han and kana has the script Han, so a kanji takes the OpenType script <c>hani</c> whether or not a kana is
/// next to it. A run of Hiragana and Katakana has the script <see cref="ScriptClass.KatakanaOrHiragana"/>, which takes
/// <c>kana</c>, as each of the two does.
/// </remarks>
internal static class HanAndKana
{
    /// <summary>
    /// Gets a value indicating whether a character of the script joins a run of Han or kana in Japanese text.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns><see langword="true"/> for Han, Hiragana, Katakana and <see cref="ScriptClass.KatakanaOrHiragana"/>.</returns>
    public static bool Contains(ScriptClass script)
        => script is ScriptClass.Han or ScriptClass.Hiragana or ScriptClass.Katakana or ScriptClass.KatakanaOrHiragana;

    /// <summary>
    /// Gets a value indicating whether the script is a script of kana.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns><see langword="true"/> for Hiragana, Katakana and <see cref="ScriptClass.KatakanaOrHiragana"/>.</returns>
    public static bool IsKana(ScriptClass script)
        => script is ScriptClass.Hiragana or ScriptClass.Katakana or ScriptClass.KatakanaOrHiragana;

    /// <summary>
    /// Gets the script of a run of Han or kana that a character of Han or kana joins.
    /// </summary>
    /// <param name="script">The script of the run.</param>
    /// <param name="next">The script of the character.</param>
    /// <returns>The script of the run with the character.</returns>
    public static ScriptClass Join(ScriptClass script, ScriptClass next)
    {
        if (script == next)
        {
            return script;
        }

        return script == ScriptClass.Han || next == ScriptClass.Han ? ScriptClass.Han : ScriptClass.KatakanaOrHiragana;
    }
}
