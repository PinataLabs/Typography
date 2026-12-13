// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// The Script_Extensions property: the scripts a character is used with. U+1133C GRANTHA SIGN NUKTA has the Script
/// Grantha and is used in Tamil too (issue #323). <see cref="TextItemizer"/> and the shaper of PinataLabs.Typography keep
/// a character in a run of any script of its Script_Extensions, as UAX #24 says, so that Tamil text with the nukta is one
/// run, as HarfBuzz shapes it.
/// </summary>
internal static class ScriptExtensions
{
    /// <summary>
    /// Gets a value indicating whether the Script_Extensions of a character contain a script.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <param name="script">The script.</param>
    /// <returns>
    /// <see langword="true"/> if the script is in the Script_Extensions of the character, or is its Script when
    /// <c>ScriptExtensions.txt</c> does not list it.
    /// </returns>
    public static bool Contains(CodePoint codePoint, ScriptClass script)
    {
        ScriptClass[] scripts = UnicodeData.GetScriptExtensions((uint)codePoint.Value);
        return scripts.Length == 0 ? CodePoint.GetScriptClass(codePoint) == script : Array.IndexOf(scripts, script) >= 0;
    }
}
