// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.Unicode.Resources;
using UnicodeTrieGenerator.StateAutomation;
using Categories = PinataLabs.Typography.Unicode.Resources.IndicShapingData.Categories;
using IPC = PinataLabs.Typography.Unicode.IndicPositionalCategory;
using ISC = PinataLabs.Typography.Unicode.IndicSyllabicCategory;
using Positions = PinataLabs.Typography.Unicode.Resources.IndicShapingData.Positions;

namespace UnicodeTrieGenerator;

/// <content>
/// Contains code to generate a trie and state machine for storing Indic Shaping Data category data.
/// </content>
public static partial class Generator
{
    private static readonly Dictionary<ISC, Categories> CategoryMap = new()
    {
        { ISC.Avagraha, Categories.Symbol },
        { ISC.Bindu, Categories.SM },
        { ISC.BrahmiJoiningNumber, Categories.Placeholder },
        { ISC.CantillationMark, Categories.A },
        { ISC.Consonant, Categories.C },
        { ISC.ConsonantDead, Categories.C },
        { ISC.ConsonantFinal, Categories.CM },
        { ISC.ConsonantHeadLetter, Categories.C },
        { ISC.ConsonantKiller, Categories.M },
        { ISC.ConsonantMedial, Categories.CM },
        { ISC.ConsonantPlaceholder, Categories.Placeholder },
        { ISC.ConsonantPrecedingRepha, Categories.Repha },
        { ISC.ConsonantPrefixed, Categories.X },
        { ISC.ConsonantSubjoined, Categories.CM },
        { ISC.ConsonantSucceedingRepha, Categories.N },
        { ISC.ConsonantWithStacker, Categories.CS },
        { ISC.GeminationMark, Categories.SM },
        { ISC.InvisibleStacker, Categories.Coeng },
        { ISC.Joiner, Categories.ZWJ },
        { ISC.ModifyingLetter, Categories.X },
        { ISC.NonJoiner, Categories.ZWNJ },
        { ISC.Nukta, Categories.N },
        { ISC.Number, Categories.Placeholder },
        { ISC.NumberJoiner, Categories.Placeholder },
        { ISC.PureKiller, Categories.M },
        { ISC.RegisterShifter, Categories.RS },
        { ISC.ReorderingKiller, Categories.H },
        { ISC.SyllableModifier, Categories.SM },
        { ISC.ToneLetter, Categories.X },
        { ISC.ToneMark, Categories.N },
        { ISC.Virama, Categories.H },
        { ISC.Visarga, Categories.SM },
        { ISC.Vowel, Categories.V },
        { ISC.VowelDependent, Categories.M },
        { ISC.VowelIndependent, Categories.V }
    };

    private static readonly Dictionary<int, Categories> IndicShapingOverrides = new()
    {
        { 0x0953, Categories.SM },
        { 0x0954, Categories.SM },

        // As in HarfBuzz, U+0A40 GURMUKHI VOWEL SIGN II may be preceded by U+0A02 GURMUKHI SIGN BINDI.
        { 0x0A40, Categories.MPst },
        { 0x0A72, Categories.C },
        { 0x0A73, Categories.C },
        { 0x0A51, Categories.M },
        { 0x0AFB, Categories.N },
        { 0x0B55, Categories.N },
        { 0x09FC, Categories.Placeholder },
        { 0x0C80, Categories.Placeholder },
        { 0x0D04, Categories.Placeholder },

        // Grantha marks that Tamil can use.
        { 0x11301, Categories.SM },
        { 0x11302, Categories.SM },
        { 0x11303, Categories.SM },
        { 0x1133B, Categories.N },
        { 0x1133C, Categories.N },
        { 0x1CE2, Categories.A },
        { 0x1CE3, Categories.A },
        { 0x1CE4, Categories.A },
        { 0x1CE5, Categories.A },
        { 0x1CE6, Categories.A },
        { 0x1CE7, Categories.A },
        { 0x1CE8, Categories.A },
        { 0x1CED, Categories.A },
        { 0xA8F2, Categories.Symbol },
        { 0xA8F3, Categories.Symbol },
        { 0xA8F4, Categories.Symbol },
        { 0xA8F5, Categories.Symbol },
        { 0xA8F6, Categories.Symbol },
        { 0xA8F7, Categories.Symbol },
        { 0x1CE9, Categories.Symbol },
        { 0x1CEA, Categories.Symbol },
        { 0x1CEB, Categories.Symbol },
        { 0x1CEC, Categories.Symbol },
        { 0x1CEE, Categories.Symbol },
        { 0x1CEF, Categories.Symbol },
        { 0x1CF0, Categories.Symbol },
        { 0x1CF1, Categories.Symbol },
        { 0x2010, Categories.Placeholder },
        { 0x2011, Categories.Placeholder },

        // HarfBuzz takes these as bases, as the dotted circle.
        { 0x2015, Categories.Placeholder },
        { 0x2022, Categories.Placeholder },
        { 0x25FB, Categories.Placeholder },
        { 0x25FC, Categories.Placeholder },
        { 0x25FD, Categories.Placeholder },
        { 0x25FE, Categories.Placeholder },
        { 0x25CC, Categories.Dotted_Circle },
        { 0x0930, Categories.Ra },
        { 0x09B0, Categories.Ra },
        { 0x09F0, Categories.Ra },
        { 0x0A30, Categories.Ra },
        { 0x0AB0, Categories.Ra },
        { 0x0B30, Categories.Ra },
        { 0x0BB0, Categories.Ra },
        { 0x0C30, Categories.Ra },
        { 0x0CB0, Categories.Ra },
        { 0x0D30, Categories.Ra },
        { 0x0DBB, Categories.Ra },

        // Khmer, as HarfBuzz gives them.
        { 0x179A, Categories.Ra },
        { 0x17C9, Categories.Robatic },
        { 0x17CA, Categories.Robatic },
        { 0x17CC, Categories.Robatic },
        { 0x17C6, Categories.Xgroup },
        { 0x17CB, Categories.Xgroup },
        { 0x17CD, Categories.Xgroup },
        { 0x17CE, Categories.Xgroup },
        { 0x17CF, Categories.Xgroup },
        { 0x17D0, Categories.Xgroup },
        { 0x17D1, Categories.Xgroup },
        { 0x17C7, Categories.Ygroup },
        { 0x17C8, Categories.Ygroup },
        { 0x17D3, Categories.Ygroup },
        { 0x17DD, Categories.Ygroup },
        { 0x17D9, Categories.Placeholder }
    };

    // HarfBuzz gives a category only to the characters of these blocks and to the overrides.
    private static readonly HashSet<string> IndicShapingBlocks =
    [
        "Basic Latin",
        "Latin-1 Supplement",
        "Devanagari",
        "Bengali",
        "Gurmukhi",
        "Gujarati",
        "Oriya",
        "Tamil",
        "Telugu",
        "Kannada",
        "Malayalam",
        "Myanmar",
        "Khmer",
        "Vedic Extensions",
        "General Punctuation",
        "Superscripts and Subscripts",
        "Devanagari Extended",
        "Myanmar Extended-B",
        "Myanmar Extended-A",
        "Myanmar Extended-C"
    ];

    // The Khmer grammar has a category for each place of a vowel sign.
    private static readonly Dictionary<Positions, Categories> KhmerVowelMap = new()
    {
        { Positions.Pre_C, Categories.VPre },
        { Positions.Above_C, Categories.VAbv },
        { Positions.Below_C, Categories.VBlw },
        { Positions.Post_C, Categories.VPst }
    };

    private static readonly Dictionary<IPC, Positions> PositionMap = new()
    {
        { IPC.Left,  Positions.Pre_C },
        { IPC.Top,  Positions.Above_C },
        { IPC.Bottom,  Positions.Below_C },
        { IPC.Right,  Positions.Post_C },

          // These should resolve to the position of the last part of the split sequence.
        { IPC.BottomAndRight,  Positions.Post_C },
        { IPC.LeftAndRight,  Positions.Post_C },
        { IPC.TopAndBottom,  Positions.Below_C },
        { IPC.TopAndBottomAndRight,  Positions.Post_C },
        { IPC.TopAndLeft,  Positions.Above_C },
        { IPC.TopAndLeftAndRight,  Positions.Post_C },
        { IPC.TopAndRight,  Positions.Post_C },
        { IPC.Overstruck,  Positions.After_Main },
        { IPC.VisualOrderLeft,  Positions.Pre_M }
    };

    private static Positions MatraPosition(Codepoint c, Positions pos)
        => pos switch
        {
            Positions.Pre_C => Positions.Pre_M,
            Positions.Post_C => c.Block switch
            {
                "Devanagari" => Positions.After_Sub,
                "Bengali" => Positions.After_Post,
                "Gurmukhi" => Positions.After_Post,
                "Gujarati" => Positions.After_Post,
                "Oriya" => Positions.After_Post,
                "Tamil" => Positions.After_Post,
                "Telugu" => c.Code <= 0x0C42 ? Positions.Before_Sub : Positions.After_Sub,
                "Kannada" => c.Code is < 0x0CC3 or > 0xCD6 ? Positions.Before_Sub : Positions.After_Sub,
                "Malayalam" => Positions.After_Post,
                "Sinhala" => Positions.After_Sub,
                "Khmer" => Positions.After_Post,
                _ => Positions.After_Sub,
            },
            Positions.Above_C => c.Block switch
            {
                "Devanagari" => Positions.After_Sub,
                "Gurmukhi" => Positions.After_Post, // Deviate from spec
                "Gujarati" => Positions.After_Sub,
                "Oriya" => Positions.After_Main,
                "Tamil" => Positions.After_Sub,
                "Telugu" => Positions.Before_Sub,
                "Kannada" => Positions.Before_Sub,
                "Sinhala" => Positions.After_Sub,
                "Khmer" => Positions.After_Post,
                _ => Positions.After_Sub,
            },
            Positions.Below_C => c.Block switch
            {
                "Devanagari" => Positions.After_Sub,
                "Bengali" => Positions.After_Sub,
                "Gurmukhi" => Positions.After_Post,
                "Gujarati" => Positions.After_Post,
                "Oriya" => Positions.After_Sub,
                "Tamil" => Positions.After_Post,
                "Telugu" => Positions.Before_Sub,
                "Kannada" => Positions.Before_Sub,
                "Malayalam" => Positions.After_Post,
                "Sinhala" => Positions.After_Sub,
                "Khmer" => Positions.After_Post,
                _ => Positions.After_Sub,
            },
            _ => pos,
        };

    private static int GetPosition(Codepoint codepoint, Categories category)
    {
        Positions position = PositionMap.GetValueOrDefault(codepoint.IndicPositionalCategory, Positions.End);

        if ((category & IndicShapingData.ConsonantFlags) != 0)
        {
            position = Positions.Base_C;
        }
        else if ((category & IndicShapingData.MatraFlags) != 0)
        {
            position = MatraPosition(codepoint, position);
        }
        else if (category is Categories.SM or Categories.SMPst or Categories.VD or Categories.A or Categories.Symbol)
        {
            position = Positions.SMVD;
        }

        // Oriya Bindu is Before_Sub in the spec.
        if (codepoint.Code == 0x0B01)
        {
            position = Positions.Before_Sub;
        }
        else if (codepoint.Code == 0x0A51)
        {
            position = Positions.Below_C;
        }

        return (int)Math.Log((int)position, 2);
    }

    private static void GenerateIndicShapingDataTrie(Codepoint[] codePoints)
    {
        SetBlocks(codePoints);

        var symbols = ((Categories[])Enum.GetValues(typeof(Categories))).ToDictionary(c => c.ToString(), c => (int)Math.Log((int)c, 2));

        UnicodeTrieBuilder builder = new();
        for (int i = 0; i < codePoints.Length; i++)
        {
            Codepoint codePoint = codePoints[i];
            if (!IndicShapingOverrides.TryGetValue(codePoint.Code, out Categories category))
            {
                category = codePoint.Block is not null && IndicShapingBlocks.Contains(codePoint.Block)
                    ? CategoryMap.GetValueOrDefault(codePoint.IndicSyllabicCategory, Categories.X)
                    : Categories.X;

                // As in HarfBuzz, a syllable modifier with no place can stand alone, with no dotted circle.
                if (category == Categories.SM && codePoint.IndicPositionalCategory == IPC.NA)
                {
                    category = Categories.SMPst;
                }
            }

            if (category == Categories.M && codePoint.Block == "Khmer")
            {
                category = KhmerVowelMap[PositionMap[codePoint.IndicPositionalCategory]];
            }

            int position = GetPosition(codePoint, category);

            builder.Set(codePoint.Code, (uint)((symbols[category.ToString()] << 8) | position));
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("IndicShaping", trie);

        StateMachine machine = GetStateMachine("indic", symbols);

        GenerateDataClass("IndicShaping", null, null, machine, true);

        // The Khmer shaper finds its syllables with the same categories and a grammar of its own.
        GenerateDataClass("KhmerShaping", null, null, GetStateMachine("khmer", symbols));
    }

    private static void SetBlocks(Codepoint[] codePoints)
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*([\w\s-]+)");

        using StreamReader sr = GetStreamReader("Blocks.txt");
        string? line;
        while ((line = sr.ReadLine()) != null)
        {
            Match match = regex.Match(line);

            if (match.Success)
            {
                string start = match.Groups[1].Value;
                string end = match.Groups[2].Value;
                string block = match.Groups[3].Value;

                if (string.IsNullOrEmpty(end))
                {
                    end = start;
                }

                int min = ParseHexInt(start);
                int max = ParseHexInt(end);

                for (int i = min; i <= max; i++)
                {
                    // TODO: Make an enum of block values and create a trie. This is painfully slow.
                    Codepoint? codePoint = Array.Find(codePoints, x => x.Code == i);
                    if (codePoint is null)
                    {
                        continue;
                    }

                    codePoint.Block = block;
                }
            }
        }
    }
}
