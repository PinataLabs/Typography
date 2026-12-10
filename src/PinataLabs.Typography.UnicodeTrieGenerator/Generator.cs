// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using PinataLabs.Typography.Tests.Unicode;
using PinataLabs.Typography.Unicode;

namespace UnicodeTrieGenerator;

/// <summary>
/// Provides methods to generate Unicode Tries.
/// Ported from <see href="https://github.com/toptensoftware/RichTextKit/blob/master/BuildUnicodeData/generate.js"/>.
/// </summary>
public static partial class Generator
{
    // Aliases and enum derived from
    // https://www.unicode.org/Public/18.0.0/ucd/PropertyValueAliases.txt
    private static readonly Dictionary<string, UnicodeCategory> UnicodeCategoryMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Lu", UnicodeCategory.UppercaseLetter },
            { "Ll", UnicodeCategory.LowercaseLetter },
            { "Lt", UnicodeCategory.TitlecaseLetter },
            { "Lm", UnicodeCategory.ModifierLetter },
            { "Lo", UnicodeCategory.OtherLetter },
            { "Mn", UnicodeCategory.NonSpacingMark },
            { "Mc", UnicodeCategory.SpacingCombiningMark },
            { "Me", UnicodeCategory.EnclosingMark },
            { "Nd", UnicodeCategory.DecimalDigitNumber },
            { "Nl", UnicodeCategory.LetterNumber },
            { "No", UnicodeCategory.OtherNumber },
            { "Zs", UnicodeCategory.SpaceSeparator },
            { "Zl", UnicodeCategory.LineSeparator },
            { "Zp", UnicodeCategory.ParagraphSeparator },
            { "Cc", UnicodeCategory.Control },
            { "Cf", UnicodeCategory.Format },
            { "Cs", UnicodeCategory.Surrogate },
            { "Co", UnicodeCategory.PrivateUse },
            { "Pc", UnicodeCategory.ConnectorPunctuation },
            { "Pd", UnicodeCategory.DashPunctuation },
            { "Ps", UnicodeCategory.OpenPunctuation },
            { "Pe", UnicodeCategory.ClosePunctuation },
            { "Pi", UnicodeCategory.InitialQuotePunctuation },
            { "Pf", UnicodeCategory.FinalQuotePunctuation },
            { "Po", UnicodeCategory.OtherPunctuation },
            { "Sm", UnicodeCategory.MathSymbol },
            { "Sc", UnicodeCategory.CurrencySymbol },
            { "Sk", UnicodeCategory.ModifierSymbol },
            { "So", UnicodeCategory.OtherSymbol },
            { "Cn", UnicodeCategory.OtherNotAssigned }
        };

    private static readonly Dictionary<string, BidiPairedBracketType> BidiPairedBracketTypeMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "N", BidiPairedBracketType.None },
            { "O", BidiPairedBracketType.Open },
            { "C", BidiPairedBracketType.Close }
        };

    private static readonly Dictionary<string, GraphemeClusterClass> GraphemeClusterClassMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Any", GraphemeClusterClass.Any },
            { "CR", GraphemeClusterClass.CarriageReturn },
            { "LF", GraphemeClusterClass.LineFeed },
            { "Control", GraphemeClusterClass.Control },
            { "Extend", GraphemeClusterClass.Extend },
            { "Regional_Indicator", GraphemeClusterClass.RegionalIndicator },
            { "Prepend", GraphemeClusterClass.Prepend },
            { "SpacingMark", GraphemeClusterClass.SpacingMark },
            { "L", GraphemeClusterClass.HangulLead },
            { "V", GraphemeClusterClass.HangulVowel },
            { "T", GraphemeClusterClass.HangulTail },
            { "LV", GraphemeClusterClass.HangulLeadVowel },
            { "LVT", GraphemeClusterClass.HangulLeadVowelTail },
            { "ExtPict", GraphemeClusterClass.ExtendedPictographic },
            { "ZWJ", GraphemeClusterClass.ZeroWidthJoiner }
        };

    private static readonly Dictionary<string, ScriptClass> ScriptMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Unknown", ScriptClass.Unknown },
            { "Common", ScriptClass.Common },
            { "Inherited", ScriptClass.Inherited },
            { "Adlam", ScriptClass.Adlam },
            { "Caucasian_Albanian", ScriptClass.CaucasianAlbanian },
            { "Ahom", ScriptClass.Ahom },
            { "Arabic", ScriptClass.Arabic },
            { "Imperial_Aramaic", ScriptClass.ImperialAramaic },
            { "Armenian", ScriptClass.Armenian },
            { "Avestan", ScriptClass.Avestan },
            { "Balinese", ScriptClass.Balinese },
            { "Bamum", ScriptClass.Bamum },
            { "Bassa_Vah", ScriptClass.BassaVah },
            { "Batak", ScriptClass.Batak },
            { "Bengali", ScriptClass.Bengali },
            { "Bhaiksuki", ScriptClass.Bhaiksuki },
            { "Bopomofo", ScriptClass.Bopomofo },
            { "Brahmi", ScriptClass.Brahmi },
            { "Braille", ScriptClass.Braille },
            { "Buginese", ScriptClass.Buginese },
            { "Buhid", ScriptClass.Buhid },
            { "Chakma", ScriptClass.Chakma },
            { "Canadian_Aboriginal", ScriptClass.CanadianAboriginal },
            { "Carian", ScriptClass.Carian },
            { "Cham", ScriptClass.Cham },
            { "Cherokee", ScriptClass.Cherokee },
            { "Chorasmian", ScriptClass.Chorasmian },
            { "Coptic", ScriptClass.Coptic },
            { "Cypro_Minoan", ScriptClass.CyproMinoan },
            { "Cypriot", ScriptClass.Cypriot },
            { "Cyrillic", ScriptClass.Cyrillic },
            { "Devanagari", ScriptClass.Devanagari },
            { "Dives_Akuru", ScriptClass.DivesAkuru },
            { "Dogra", ScriptClass.Dogra },
            { "Deseret", ScriptClass.Deseret },
            { "Duployan", ScriptClass.Duployan },
            { "Egyptian_Hieroglyphs", ScriptClass.EgyptianHieroglyphs },
            { "Elbasan", ScriptClass.Elbasan },
            { "Elymaic", ScriptClass.Elymaic },
            { "Ethiopic", ScriptClass.Ethiopic },
            { "Georgian", ScriptClass.Georgian },
            { "Glagolitic", ScriptClass.Glagolitic },
            { "Gunjala_Gondi", ScriptClass.GunjalaGondi },
            { "Masaram_Gondi", ScriptClass.MasaramGondi },
            { "Gothic", ScriptClass.Gothic },
            { "Grantha", ScriptClass.Grantha },
            { "Greek", ScriptClass.Greek },
            { "Gujarati", ScriptClass.Gujarati },
            { "Gurmukhi", ScriptClass.Gurmukhi },
            { "Hangul", ScriptClass.Hangul },
            { "Han", ScriptClass.Han },
            { "Hanunoo", ScriptClass.Hanunoo },
            { "Hatran", ScriptClass.Hatran },
            { "Hebrew", ScriptClass.Hebrew },
            { "Hiragana", ScriptClass.Hiragana },
            { "Anatolian_Hieroglyphs", ScriptClass.AnatolianHieroglyphs },
            { "Pahawh_Hmong", ScriptClass.PahawhHmong },
            { "Nyiakeng_Puachue_Hmong", ScriptClass.NyiakengPuachueHmong },
            { "Katakana_Or_Hiragana", ScriptClass.KatakanaOrHiragana },
            { "Old_Hungarian", ScriptClass.OldHungarian },
            { "Old_Italic", ScriptClass.OldItalic },
            { "Javanese", ScriptClass.Javanese },
            { "Kayah_Li", ScriptClass.KayahLi },
            { "Katakana", ScriptClass.Katakana },
            { "Kharoshthi", ScriptClass.Kharoshthi },
            { "Khmer", ScriptClass.Khmer },
            { "Khojki", ScriptClass.Khojki },
            { "Khitan_Small_Script", ScriptClass.KhitanSmallScript },
            { "Kannada", ScriptClass.Kannada },
            { "Kaithi", ScriptClass.Kaithi },
            { "Tai_Tham", ScriptClass.TaiTham },
            { "Lao", ScriptClass.Lao },
            { "Latin", ScriptClass.Latin },
            { "Lepcha", ScriptClass.Lepcha },
            { "Limbu", ScriptClass.Limbu },
            { "Linear_A", ScriptClass.LinearA },
            { "Linear_B", ScriptClass.LinearB },
            { "Lisu", ScriptClass.Lisu },
            { "Lycian", ScriptClass.Lycian },
            { "Lydian", ScriptClass.Lydian },
            { "Mahajani", ScriptClass.Mahajani },
            { "Makasar", ScriptClass.Makasar },
            { "Mandaic", ScriptClass.Mandaic },
            { "Manichaean", ScriptClass.Manichaean },
            { "Marchen", ScriptClass.Marchen },
            { "Medefaidrin", ScriptClass.Medefaidrin },
            { "Mende_Kikakui", ScriptClass.MendeKikakui },
            { "Meroitic_Cursive", ScriptClass.MeroiticCursive },
            { "Meroitic_Hieroglyphs", ScriptClass.MeroiticHieroglyphs },
            { "Malayalam", ScriptClass.Malayalam },
            { "Modi", ScriptClass.Modi },
            { "Mongolian", ScriptClass.Mongolian },
            { "Mro", ScriptClass.Mro },
            { "Meetei_Mayek", ScriptClass.MeeteiMayek },
            { "Multani", ScriptClass.Multani },
            { "Myanmar", ScriptClass.Myanmar },
            { "Nandinagari", ScriptClass.Nandinagari },
            { "Old_North_Arabian", ScriptClass.OldNorthArabian },
            { "Nabataean", ScriptClass.Nabataean },
            { "Newa", ScriptClass.Newa },
            { "Nko", ScriptClass.Nko },
            { "Nushu", ScriptClass.Nushu },
            { "Ogham", ScriptClass.Ogham },
            { "Ol_Chiki", ScriptClass.OlChiki },
            { "Old_Turkic", ScriptClass.OldTurkic },
            { "Oriya", ScriptClass.Oriya },
            { "Osage", ScriptClass.Osage },
            { "Osmanya", ScriptClass.Osmanya },
            { "Old_Uyghur", ScriptClass.OldUyghur },
            { "Palmyrene", ScriptClass.Palmyrene },
            { "Pau_Cin_Hau", ScriptClass.PauCinHau },
            { "Old_Permic", ScriptClass.OldPermic },
            { "Phags_Pa", ScriptClass.PhagsPa },
            { "Inscriptional_Pahlavi", ScriptClass.InscriptionalPahlavi },
            { "Psalter_Pahlavi", ScriptClass.PsalterPahlavi },
            { "Phoenician", ScriptClass.Phoenician },
            { "Miao", ScriptClass.Miao },
            { "Inscriptional_Parthian", ScriptClass.InscriptionalParthian },
            { "Rejang", ScriptClass.Rejang },
            { "Hanifi_Rohingya", ScriptClass.HanifiRohingya },
            { "Runic", ScriptClass.Runic },
            { "Samaritan", ScriptClass.Samaritan },
            { "Old_South_Arabian", ScriptClass.OldSouthArabian },
            { "Saurashtra", ScriptClass.Saurashtra },
            { "SignWriting", ScriptClass.SignWriting },
            { "Shavian", ScriptClass.Shavian },
            { "Sharada", ScriptClass.Sharada },
            { "Siddham", ScriptClass.Siddham },
            { "Khudawadi", ScriptClass.Khudawadi },
            { "Sinhala", ScriptClass.Sinhala },
            { "Sogdian", ScriptClass.Sogdian },
            { "Old_Sogdian", ScriptClass.OldSogdian },
            { "Sora_Sompeng", ScriptClass.SoraSompeng },
            { "Soyombo", ScriptClass.Soyombo },
            { "Sundanese", ScriptClass.Sundanese },
            { "Syloti_Nagri", ScriptClass.SylotiNagri },
            { "Syriac", ScriptClass.Syriac },
            { "Tagbanwa", ScriptClass.Tagbanwa },
            { "Takri", ScriptClass.Takri },
            { "Tai_Le", ScriptClass.TaiLe },
            { "New_Tai_Lue", ScriptClass.NewTaiLue },
            { "Tamil", ScriptClass.Tamil },
            { "Tangut", ScriptClass.Tangut },
            { "Tai_Viet", ScriptClass.TaiViet },
            { "Telugu", ScriptClass.Telugu },
            { "Tifinagh", ScriptClass.Tifinagh },
            { "Tagalog", ScriptClass.Tagalog },
            { "Thaana", ScriptClass.Thaana },
            { "Thai", ScriptClass.Thai },
            { "Tibetan", ScriptClass.Tibetan },
            { "Tirhuta", ScriptClass.Tirhuta },
            { "Tangsa", ScriptClass.Tangsa },
            { "Toto", ScriptClass.Toto },
            { "Ugaritic", ScriptClass.Ugaritic },
            { "Vai", ScriptClass.Vai },
            { "Vithkuqi", ScriptClass.Vithkuqi },
            { "Warang_Citi", ScriptClass.WarangCiti },
            { "Wancho", ScriptClass.Wancho },
            { "Old_Persian", ScriptClass.OldPersian },
            { "Cuneiform", ScriptClass.Cuneiform },
            { "Yezidi", ScriptClass.Yezidi },
            { "Yi", ScriptClass.Yi },
            { "Zanabazar_Square", ScriptClass.ZanabazarSquare },
            { "Beria_Erfe", ScriptClass.BeriaErfe },
            { "Garay", ScriptClass.Garay },
            { "Gurung_Khema", ScriptClass.GurungKhema },
            { "Jurchen", ScriptClass.Jurchen },
            { "Kawi", ScriptClass.Kawi },
            { "Kirat_Rai", ScriptClass.KiratRai },
            { "Nag_Mundari", ScriptClass.NagMundari },
            { "Ol_Onal", ScriptClass.OlOnal },
            { "Proto_Cuneiform", ScriptClass.ProtoCuneiform },
            { "Seal", ScriptClass.Seal },
            { "Sidetic", ScriptClass.Sidetic },
            { "Sunuwar", ScriptClass.Sunuwar },
            { "Tai_Yo", ScriptClass.TaiYo },
            { "Todhri", ScriptClass.Todhri },
            { "Tolong_Siki", ScriptClass.TolongSiki },
            { "Tulu_Tigalari", ScriptClass.TuluTigalari }
        };

    private static readonly Dictionary<string, ArabicJoiningType> JoiningTypeMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "R", ArabicJoiningType.RightJoining },
            { "L", ArabicJoiningType.LeftJoining },
            { "D", ArabicJoiningType.DualJoining },
            { "C", ArabicJoiningType.JoinCausing },
            { "U", ArabicJoiningType.NonJoining },
            { "T", ArabicJoiningType.Transparent }
        };

    private static readonly Dictionary<string, ArabicJoiningGroup> JoiningGroupMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "African_Feh", ArabicJoiningGroup.AfricanFeh },
            { "African_Noon", ArabicJoiningGroup.AfricanNoon },
            { "African_Qaf", ArabicJoiningGroup.AfricanQaf },
            { "Ain", ArabicJoiningGroup.Ain },
            { "Alaph", ArabicJoiningGroup.Alaph },
            { "Alef", ArabicJoiningGroup.Alef },
            { "Beh", ArabicJoiningGroup.Beh },
            { "Beth", ArabicJoiningGroup.Beth },
            { "Burushaski_Yeh_Barree", ArabicJoiningGroup.BurushaskiYehBarree },
            { "Dal", ArabicJoiningGroup.Dal },
            { "Dalath_Rish", ArabicJoiningGroup.DalathRish },
            { "E", ArabicJoiningGroup.E },
            { "Farsi_Yeh", ArabicJoiningGroup.FarsiYeh },
            { "Fe", ArabicJoiningGroup.Fe },
            { "Feh", ArabicJoiningGroup.Feh },
            { "Final_Semkath", ArabicJoiningGroup.FinalSemkath },
            { "Gaf", ArabicJoiningGroup.Gaf },
            { "Gamal", ArabicJoiningGroup.Gamal },
            { "Hah", ArabicJoiningGroup.Hah },
            { "Hanifi_Rohingya_Kinna_Ya", ArabicJoiningGroup.HanifiRohingyaKinnaYa },
            { "Hanifi_Rohingya_Pa", ArabicJoiningGroup.HanifiRohingyaPa },
            { "He", ArabicJoiningGroup.He },
            { "Heh", ArabicJoiningGroup.Heh },
            { "Heh_Goal", ArabicJoiningGroup.HehGoal },
            { "Heth", ArabicJoiningGroup.Heth },
            { "Kaf", ArabicJoiningGroup.Kaf },
            { "Kaph", ArabicJoiningGroup.Kaph },
            { "Khaph", ArabicJoiningGroup.Khaph },
            { "Knotted_Heh", ArabicJoiningGroup.KnottedHeh },
            { "Lam", ArabicJoiningGroup.Lam },
            { "Lamadh", ArabicJoiningGroup.Lamadh },
            { "Malayalam_Bha", ArabicJoiningGroup.MalayalamBha },
            { "Malayalam_Ja", ArabicJoiningGroup.MalayalamJa },
            { "Malayalam_Lla", ArabicJoiningGroup.MalayalamLla },
            { "Malayalam_Llla", ArabicJoiningGroup.MalayalamLlla },
            { "Malayalam_Nga", ArabicJoiningGroup.MalayalamNga },
            { "Malayalam_Nna", ArabicJoiningGroup.MalayalamNna },
            { "Malayalam_Nnna", ArabicJoiningGroup.MalayalamNnna },
            { "Malayalam_Nya", ArabicJoiningGroup.MalayalamNya },
            { "Malayalam_Ra", ArabicJoiningGroup.MalayalamRa },
            { "Malayalam_Ssa", ArabicJoiningGroup.MalayalamSsa },
            { "Malayalam_Tta", ArabicJoiningGroup.MalayalamTta },
            { "Manichaean_Aleph", ArabicJoiningGroup.ManichaeanAleph },
            { "Manichaean_Ayin", ArabicJoiningGroup.ManichaeanAyin },
            { "Manichaean_Beth", ArabicJoiningGroup.ManichaeanBeth },
            { "Manichaean_Daleth", ArabicJoiningGroup.ManichaeanDaleth },
            { "Manichaean_Dhamedh", ArabicJoiningGroup.ManichaeanDhamedh },
            { "Manichaean_Five", ArabicJoiningGroup.ManichaeanFive },
            { "Manichaean_Gimel", ArabicJoiningGroup.ManichaeanGimel },
            { "Manichaean_Heth", ArabicJoiningGroup.ManichaeanHeth },
            { "Manichaean_Hundred", ArabicJoiningGroup.ManichaeanHundred },
            { "Manichaean_Kaph", ArabicJoiningGroup.ManichaeanKaph },
            { "Manichaean_Lamedh", ArabicJoiningGroup.ManichaeanLamedh },
            { "Manichaean_Mem", ArabicJoiningGroup.ManichaeanMem },
            { "Manichaean_Nun", ArabicJoiningGroup.ManichaeanNun },
            { "Manichaean_One", ArabicJoiningGroup.ManichaeanOne },
            { "Manichaean_Pe", ArabicJoiningGroup.ManichaeanPe },
            { "Manichaean_Qoph", ArabicJoiningGroup.ManichaeanQoph },
            { "Manichaean_Resh", ArabicJoiningGroup.ManichaeanResh },
            { "Manichaean_Sadhe", ArabicJoiningGroup.ManichaeanSadhe },
            { "Manichaean_Samekh", ArabicJoiningGroup.ManichaeanSamekh },
            { "Manichaean_Taw", ArabicJoiningGroup.ManichaeanTaw },
            { "Manichaean_Ten", ArabicJoiningGroup.ManichaeanTen },
            { "Manichaean_Teth", ArabicJoiningGroup.ManichaeanTeth },
            { "Manichaean_Thamedh", ArabicJoiningGroup.ManichaeanThamedh },
            { "Manichaean_Twenty", ArabicJoiningGroup.ManichaeanTwenty },
            { "Manichaean_Waw", ArabicJoiningGroup.ManichaeanWaw },
            { "Manichaean_Yodh", ArabicJoiningGroup.ManichaeanYodh },
            { "Manichaean_Zayin", ArabicJoiningGroup.ManichaeanZayin },
            { "Meem", ArabicJoiningGroup.Meem },
            { "Mim", ArabicJoiningGroup.Mim },
            { "No_Joining_Group", ArabicJoiningGroup.NoJoiningGroup },
            { "Noon", ArabicJoiningGroup.Noon },
            { "Nun", ArabicJoiningGroup.Nun },
            { "Nya", ArabicJoiningGroup.Nya },
            { "Pe", ArabicJoiningGroup.Pe },
            { "Qaf", ArabicJoiningGroup.Qaf },
            { "Qaph", ArabicJoiningGroup.Qaph },
            { "Reh", ArabicJoiningGroup.Reh },
            { "Reversed_Pe", ArabicJoiningGroup.ReversedPe },
            { "Rohingya_Yeh", ArabicJoiningGroup.RohingyaYeh },
            { "Sad", ArabicJoiningGroup.Sad },
            { "Sadhe", ArabicJoiningGroup.Sadhe },
            { "Seen", ArabicJoiningGroup.Seen },
            { "Semkath", ArabicJoiningGroup.Semkath },
            { "Shin", ArabicJoiningGroup.Shin },
            { "Straight_Waw", ArabicJoiningGroup.StraightWaw },
            { "Swash_Kaf", ArabicJoiningGroup.SwashKaf },
            { "Syriac_Waw", ArabicJoiningGroup.SyriacWaw },
            { "Tah", ArabicJoiningGroup.Tah },
            { "Taw", ArabicJoiningGroup.Taw },
            { "Teh_Marbuta", ArabicJoiningGroup.TehMarbuta },
            { "Teh_Marbuta_Goal", ArabicJoiningGroup.TehMarbutaGoal },
            { "Hamza_On_Heh_Goal", ArabicJoiningGroup.TehMarbutaGoal },
            { "Teth", ArabicJoiningGroup.Teth },
            { "Thin_Yeh", ArabicJoiningGroup.ThinYeh },
            { "Vertical_Tail", ArabicJoiningGroup.VerticalTail },
            { "Waw", ArabicJoiningGroup.Waw },
            { "Yeh", ArabicJoiningGroup.Yeh },
            { "Yeh_Barree", ArabicJoiningGroup.YehBarree },
            { "Yeh_With_Tail", ArabicJoiningGroup.YehWithTail },
            { "Yudh", ArabicJoiningGroup.Yudh },
            { "Yudh_He", ArabicJoiningGroup.YudhHe },
            { "Zain", ArabicJoiningGroup.Zain },
            { "Zhain", ArabicJoiningGroup.Zhain },
            { "Crown_Ain", ArabicJoiningGroup.CrownAin },
            { "Crown_Beh", ArabicJoiningGroup.CrownBeh },
            { "Crown_Feh", ArabicJoiningGroup.CrownFeh },
            { "Crown_Hah", ArabicJoiningGroup.CrownHah },
            { "Crown_Heh", ArabicJoiningGroup.CrownHeh },
            { "Crown_Kaf", ArabicJoiningGroup.CrownKaf },
            { "Crown_Meem", ArabicJoiningGroup.CrownMeem },
            { "Crown_Sad", ArabicJoiningGroup.CrownSad },
            { "Crown_Seen", ArabicJoiningGroup.CrownSeen },
            { "Crown_Tah", ArabicJoiningGroup.CrownTah },
            { "Kashmiri_Yeh", ArabicJoiningGroup.KashmiriYeh },
            { "Thin_Noon", ArabicJoiningGroup.ThinNoon }
        };

    private static readonly Dictionary<string, IndicSyllabicCategory> IndicSyllabicCategoryMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Avagraha", IndicSyllabicCategory.Avagraha },
            { "Bindu", IndicSyllabicCategory.Bindu },
            { "Brahmi_Joining_Number", IndicSyllabicCategory.BrahmiJoiningNumber },
            { "Cantillation_Mark", IndicSyllabicCategory.CantillationMark },
            { "Consonant", IndicSyllabicCategory.Consonant },
            { "Consonant_Dead", IndicSyllabicCategory.ConsonantDead },
            { "Consonant_Final", IndicSyllabicCategory.ConsonantFinal },
            { "Consonant_Head_Letter", IndicSyllabicCategory.ConsonantHeadLetter },
            { "Consonant_Initial_Postfixed", IndicSyllabicCategory.ConsonantInitialPostfixed },
            { "Consonant_Killer", IndicSyllabicCategory.ConsonantKiller },
            { "Consonant_Medial", IndicSyllabicCategory.ConsonantMedial },
            { "Consonant_Placeholder", IndicSyllabicCategory.ConsonantPlaceholder },
            { "Consonant_Preceding_Repha", IndicSyllabicCategory.ConsonantPrecedingRepha },
            { "Consonant_Prefixed", IndicSyllabicCategory.ConsonantPrefixed },
            { "Consonant_Subjoined", IndicSyllabicCategory.ConsonantSubjoined },
            { "Consonant_Succeeding_Repha", IndicSyllabicCategory.ConsonantSucceedingRepha },
            { "Consonant_With_Stacker", IndicSyllabicCategory.ConsonantWithStacker },
            { "Gemination_Mark", IndicSyllabicCategory.GeminationMark },
            { "Invisible_Stacker", IndicSyllabicCategory.InvisibleStacker },
            { "Joiner", IndicSyllabicCategory.Joiner },
            { "Modifying_Letter", IndicSyllabicCategory.ModifyingLetter },
            { "Non_Joiner", IndicSyllabicCategory.NonJoiner },
            { "Nukta", IndicSyllabicCategory.Nukta },
            { "Number", IndicSyllabicCategory.Number },
            { "Number_Joiner", IndicSyllabicCategory.NumberJoiner },
            { "Other", IndicSyllabicCategory.Other },
            { "Pure_Killer", IndicSyllabicCategory.PureKiller },
            { "Register_Shifter", IndicSyllabicCategory.RegisterShifter },
            { "Reordering_Killer", IndicSyllabicCategory.ReorderingKiller },
            { "Syllable_Modifier", IndicSyllabicCategory.SyllableModifier },
            { "Tone_Letter", IndicSyllabicCategory.ToneLetter },
            { "Tone_Mark", IndicSyllabicCategory.ToneMark },
            { "Virama", IndicSyllabicCategory.Virama },
            { "Visarga", IndicSyllabicCategory.Visarga },
            { "Vowel", IndicSyllabicCategory.Vowel },
            { "Vowel_Dependent", IndicSyllabicCategory.VowelDependent },
            { "Vowel_Independent", IndicSyllabicCategory.VowelIndependent },
        };

    private static readonly Dictionary<string, IndicPositionalCategory> IndicPositionalCategoryMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Bottom", IndicPositionalCategory.Bottom },
            { "Bottom_And_Left", IndicPositionalCategory.BottomAndLeft },
            { "Bottom_And_Right", IndicPositionalCategory.BottomAndRight },
            { "Left", IndicPositionalCategory.Left },
            { "Left_And_Right", IndicPositionalCategory.LeftAndRight },
            { "NA", IndicPositionalCategory.NA },
            { "Overstruck", IndicPositionalCategory.Overstruck },
            { "Right", IndicPositionalCategory.Right },
            { "Top", IndicPositionalCategory.Top },
            { "Top_And_Bottom", IndicPositionalCategory.TopAndBottom },
            { "Top_And_Bottom_And_Left", IndicPositionalCategory.TopAndBottomAndLeft },
            { "Top_And_Bottom_And_Right", IndicPositionalCategory.TopAndBottomAndRight },
            { "Top_And_Left", IndicPositionalCategory.TopAndLeft },
            { "Top_And_Left_And_Right", IndicPositionalCategory.TopAndLeftAndRight },
            { "Top_And_Right", IndicPositionalCategory.TopAndRight },
            { "Visual_Order_Left", IndicPositionalCategory.VisualOrderLeft },
        };

    private static readonly Dictionary<string, VerticalOrientationType> VerticalOrientationTypeMap
        = new(StringComparer.OrdinalIgnoreCase)
        {
            { "U", VerticalOrientationType.Upright },
            { "R", VerticalOrientationType.Rotate },
            { "Tu", VerticalOrientationType.TransformUpright },
            { "Tr", VerticalOrientationType.TransformRotate }
        };

    private const string SolutionFileName = "PinataLabs.Typography.slnx";

    private const int CodePointCount = 0x110000;

    private static readonly Lazy<string> SolutionDirectoryFullPathLazy = new(GetSolutionDirectoryFullPathImpl);

    private static string SolutionDirectoryFullPath => SolutionDirectoryFullPathLazy.Value;

    /// <summary>
    /// Generates the various Unicode tries.
    /// </summary>
    public static void GenerateUnicodeTries()
    {
        // Read first, so that rule files of mixed versions fail before any file is written.
        string unicodeVersion = UnicodeVersionReader.Read(GeneratorPaths.GetRulesDirectory(SolutionDirectoryFullPath));

        GenerateBidiTrie();
        GenerateBidiMirrorTrie();
        GenerateLineBreakTrie();
        UnicodeTrie ugc = GenerateUnicodeCategoryTrie();
        GenerateScriptTrie();
        GenerateGraphemeBreakTrie();
        GenerateWordBreakTrie();
        GenerateSentenceBreakTrie();
        UnicodeTrie uajt = GenerateArabicShapingTrie();
        UnicodeTrie uisc = GenerateIndicSyllabicCategoryTrie();
        UnicodeTrie uipc = GenerateIndicPositionalCategoryTrie();
        GenerateVerticalOrientationTrie();

        List<Codepoint> codePoints = GenerateUniversalShapingDataTrie(ugc, uisc, uipc, uajt);
        GenerateIndicShapingDataTrie(codePoints.ToArray());
        GenerateNormalizationData();
        GenerateVowelConstraints();
        GenerateScriptCodes();
        GenerateUnicodeInfo(unicodeVersion);
    }

    /// <summary>
    /// Generates the UnicodeTrie for the Grapheme cluster breaks code points.
    /// </summary>
    public static void GenerateGraphemeBreakTrie()
    {
        uint[] values = new uint[CodePointCount];

        ForEachRange("GraphemeBreakProperty.txt", (start, end, value) =>
        {
            _ = GraphemeClusterClassMap.TryGetValue(value, out GraphemeClusterClass kind);
            values.AsSpan(start, end - start + 1).Fill((uint)kind);
        });

        ForEachRange("emoji-data.txt", (start, end, value) =>
        {
            if (value == "Extended_Pictographic")
            {
                values.AsSpan(start, end - start + 1).Fill((uint)GraphemeClusterClass.ExtendedPictographic);
            }
        });

        ForEachRange("DerivedCoreProperties.txt", (start, end, value) =>
        {
            string[] parts = value.Split(';', StringSplitOptions.TrimEntries);
            if (parts[0] == "InCB")
            {
                uint incb = (uint)Enum.Parse<IndicConjunctBreak>(parts[1]) << TrieValueLayout.IndicConjunctBreakShift;
                for (int i = start; i <= end; i++)
                {
                    values[i] |= incb;
                }
            }
        });

        GenerateTrieClass("Grapheme", BuildTrie(values, (uint)GraphemeClusterClass.Any));
    }

    /// <summary>
    /// Generates the UnicodeTrie for the Word_Break property, with the Extended_Pictographic and ideographic flags.
    /// </summary>
    private static void GenerateWordBreakTrie()
    {
        uint[] values = new uint[CodePointCount];

        ForEachRange("WordBreakProperty.txt", (start, end, value)
            => values.AsSpan(start, end - start + 1).Fill((uint)Enum.Parse<WordBreakClass>(value.Replace("_", string.Empty))));

        SetFlag("emoji-data.txt", "Extended_Pictographic", TrieValueLayout.ExtendedPictographicFlag);

        // The words ICU calls ideographic are Han and Hiragana. Script, not Script_Extensions, so U+3099 stays out.
        SetFlag("Scripts.txt", "Han", TrieValueLayout.IdeographicFlag);
        SetFlag("Scripts.txt", "Hiragana", TrieValueLayout.IdeographicFlag);

        GenerateTrieClass("WordBreak", BuildTrie(values, (uint)WordBreakClass.Other));

        void SetFlag(string fileName, string property, uint flag)
            => ForEachRange(fileName, (start, end, value) =>
            {
                if (value == property)
                {
                    for (int i = start; i <= end; i++)
                    {
                        values[i] |= flag;
                    }
                }
            });
    }

    /// <summary>
    /// Generates the UnicodeTrie for the Sentence_Break property.
    /// </summary>
    private static void GenerateSentenceBreakTrie()
    {
        uint[] values = new uint[CodePointCount];

        ForEachRange("SentenceBreakProperty.txt", (start, end, value)
            => values.AsSpan(start, end - start + 1).Fill((uint)Enum.Parse<SentenceBreakClass>(value)));

        GenerateTrieClass("SentenceBreak", BuildTrie(values, (uint)SentenceBreakClass.Other));
    }

    /// <summary>
    /// Generates the UnicodeTrie for the bidi class and paired bracket of every code point.
    /// </summary>
    private static void GenerateBidiTrie()
    {
        uint[] values = new uint[CodePointCount];

        // The @missing lines give the default class of each range, which unassigned code points take.
        // A later line overrides an earlier one. The data lines give every other class.
        var missing = new Regex(@"^# @missing: ([0-9A-F]+)\.\.([0-9A-F]+); (\w+)", RegexOptions.None, TimeSpan.FromSeconds(1));
        using (StreamReader sr = GetStreamReader("DerivedBidiClass.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = missing.Match(line);
                if (match.Success)
                {
                    var type = Enum.Parse<BidiCharacterType>(match.Groups[3].Value.Replace("_", string.Empty));
                    FillBidiClass(values, ParseHexInt(match.Groups[1].Value), ParseHexInt(match.Groups[2].Value), type);
                }
            }
        }

        ForEachRange("DerivedBidiClass.txt", (start, end, value)
            => FillBidiClass(values, start, end, UnicodeTypeMaps.BidiCharacterTypeMap[value]));

        var regex = new Regex(@"^([0-9A-F]+);\s([0-9A-F]+);\s([ocn])");
        using (StreamReader sr = GetStreamReader("BidiBrackets.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);
                if (match.Success)
                {
                    int point = ParseHexInt(match.Groups[1].Value);
                    int otherPoint = ParseHexInt(match.Groups[2].Value);

                    _ = BidiPairedBracketTypeMap.TryGetValue(match.Groups[3].Value, out BidiPairedBracketType kind);

                    values[point] |= (uint)otherPoint | ((uint)kind << 16);
                }
            }
        }

        GenerateTrieClass("Bidi", BuildTrie(values, 0u));
    }

    private static void FillBidiClass(uint[] values, int start, int end, BidiCharacterType type)
        => values.AsSpan(start, end - start + 1).Fill((uint)type << 24);

    /// <summary>
    /// Generates the UnicodeTrie for the Bidi Brackets code points.
    /// </summary>
    private static void GenerateBidiMirrorTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+);\s([0-9A-F]+)\s#");
        var builder = new UnicodeTrieBuilder(0u);

        using (StreamReader sr = GetStreamReader("BidiMirroring.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);
                if (match.Success)
                {
                    int point = ParseHexInt(match.Groups[1].Value);
                    int otherPoint = ParseHexInt(match.Groups[2].Value);
                    builder.Set(point, (uint)otherPoint);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("BidiMirror", trie);
    }

    /// <summary>
    /// Generates the UnicodeTrie for the LineBreak code point ranges.
    /// </summary>
    private static void GenerateLineBreakTrie()
    {
        uint[] values = new uint[CodePointCount];
        values.AsSpan().Fill((uint)LineBreakClass.XX);

        ForEachRange("LineBreak.txt", (start, end, value)
            => values.AsSpan(start, end - start + 1).Fill((uint)Enum.Parse<LineBreakClass>(value)));

        ForEachRange("EastAsianWidth.txt", (start, end, value) =>
        {
            if (value is "F" or "W" or "H")
            {
                for (int i = start; i <= end; i++)
                {
                    values[i] |= TrieValueLayout.EastAsianWidthFlag;
                }
            }
        });

        GenerateTrieClass("LineBreak", BuildTrie(values, (uint)LineBreakClass.XX));
    }

    /// <summary>
    /// Calls <paramref name="action"/> with the range and the value of each data line of a rule file.
    /// </summary>
    /// <param name="fileName">The name of the rule file.</param>
    /// <param name="action">The action that takes the first and last code point and the value.</param>
    private static void ForEachRange(string fileName, Action<int, int, string> action)
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");

        using StreamReader sr = GetStreamReader(fileName);
        string? line;
        while ((line = sr.ReadLine()) != null)
        {
            Match match = regex.Match(line);
            if (match.Success)
            {
                int start = ParseHexInt(match.Groups[1].Value);
                int end = match.Groups[2].Success ? ParseHexInt(match.Groups[2].Value) : start;
                action(start, end, match.Groups[3].Value);
            }
        }
    }

    /// <summary>
    /// Builds a trie that holds the value of every code point.
    /// </summary>
    /// <param name="values">The value of each code point.</param>
    /// <param name="initialValue">The value of the trie for a code point it does not set.</param>
    /// <returns>The trie.</returns>
    private static UnicodeTrie BuildTrie(uint[] values, uint initialValue)
    {
        var builder = new UnicodeTrieBuilder(initialValue);
        int start = 0;
        for (int i = 1; i <= values.Length; i++)
        {
            if (i == values.Length || values[i] != values[start])
            {
                if (values[start] != initialValue)
                {
                    builder.SetRange(start, i - 1, values[start], true);
                }

                start = i;
            }
        }

        return builder.Freeze();
    }

    /// <summary>
    /// Generates the UnicodeTrie for the general category code point ranges.
    /// </summary>
    private static UnicodeTrie GenerateUnicodeCategoryTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");
        var builder = new UnicodeTrieBuilder((uint)UnicodeCategory.OtherNotAssigned);

        using (StreamReader sr = GetStreamReader("DerivedGeneralCategory.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string point = match.Groups[3].Value;

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)UnicodeCategoryMap[point], true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("UnicodeCategory", trie);
        return trie;
    }

    /// <summary>
    /// Generates the UnicodeTrie for the script code point ranges.
    /// </summary>
    private static void GenerateScriptTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");
        var builder = new UnicodeTrieBuilder((uint)ScriptClass.Unknown);

        // TODO: Figure out how to map to shared categories via ScripExtensions.txt
        using (StreamReader sr = GetStreamReader("Scripts.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string script = match.Groups[3].Value;

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)ScriptMap[script], true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("Script", trie);
    }

    /// <summary>
    /// Generates the UnicodeTrie for the script code point ranges.
    /// </summary>
    private static UnicodeTrie GenerateArabicShapingTrie()
    {
        // A schematic name can have a hyphen, as in PHAGS-PA KA and SOGDIAN RESH-AYIN.
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;[^;]+;\s*([A-Z]+);\s*([\w\s]+)", RegexOptions.None, TimeSpan.FromSeconds(1));
        const uint initial = ((int)ArabicJoiningType.NonJoining) | (((int)ArabicJoiningGroup.NoJoiningGroup) << 16);
        var builder = new UnicodeTrieBuilder(initial);

        using (StreamReader sr = GetStreamReader("ArabicShaping.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string type = match.Groups[3].Value;
                    string group = match.Groups[4].Value.Replace(" ", "_");

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    ArabicJoiningType jt = JoiningTypeMap[type];
                    ArabicJoiningGroup jg = JoiningGroupMap[group];

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)((int)jt | ((int)jg << 16)), true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("ArabicShaping", trie);
        return trie;
    }

    private static void GenerateVerticalOrientationTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");
        var builder = new UnicodeTrieBuilder((uint)VerticalOrientationType.Rotate);

        using (StreamReader sr = GetStreamReader("VerticalOrientation.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string script = match.Groups[3].Value;

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)VerticalOrientationTypeMap[script], true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("VerticalOrientation", trie);
    }

    /// <summary>
    /// Generates the UnicodeTrie for the indic syllabic category code point ranges.
    /// </summary>
    private static UnicodeTrie GenerateIndicSyllabicCategoryTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");
        var builder = new UnicodeTrieBuilder((uint)IndicSyllabicCategory.Other);

        using (StreamReader sr = GetStreamReader("IndicSyllabicCategory.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string point = match.Groups[3].Value;

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)IndicSyllabicCategoryMap[point], true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("IndicSyllabicCategory", trie);
        return trie;
    }

    /// <summary>
    /// Generates the UnicodeTrie for the indic syllabic category code point ranges.
    /// </summary>
    private static UnicodeTrie GenerateIndicPositionalCategoryTrie()
    {
        var regex = new Regex(@"^([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*(.*?)\s*#");
        var builder = new UnicodeTrieBuilder((uint)IndicPositionalCategory.NA);

        using (StreamReader sr = GetStreamReader("IndicPositionalCategory.txt"))
        {
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                Match match = regex.Match(line);

                if (match.Success)
                {
                    string start = match.Groups[1].Value;
                    string end = match.Groups[2].Value;
                    string point = match.Groups[3].Value;

                    if (string.IsNullOrEmpty(end))
                    {
                        end = start;
                    }

                    builder.SetRange(ParseHexInt(start), ParseHexInt(end), (uint)IndicPositionalCategoryMap[point], true);
                }
            }
        }

        UnicodeTrie trie = builder.Freeze();
        GenerateTrieClass("IndicPositionalCategory", trie);
        return trie;
    }

    /// <summary>
    /// Generates the trie class.
    /// </summary>
    /// <param name="name">The name of the class.</param>
    /// <param name="trie">The Unicode trie.</param>
    private static void GenerateTrieClass(string name, UnicodeTrie trie)
    {
        using FileStream fileStream = GetStreamWriter($"{name}Trie.Generated.cs");
        using var writer = new StreamWriter(fileStream);

        writer.WriteLine("// Copyright (c) Six Labors.");
        writer.WriteLine("// Copyright (c) PinataLabs.");
        writer.WriteLine("// Licensed under the Apache License, Version 2.0.");
        writer.WriteLine();
        writer.WriteLine("// <auto-generated />");
        writer.WriteLine("using System;");
        writer.WriteLine();
        writer.WriteLine("namespace PinataLabs.Typography.Unicode.Resources;");
        writer.WriteLine();
        writer.WriteLine($"internal static class {name}Trie");
        writer.WriteLine("{");
        WriteDeflatedProperty(writer, "DeflatedData", trie.Save);
        writer.WriteLine("}");
    }

    /// <summary>
    /// Writes a property that returns the bytes that <paramref name="write"/> writes, compressed with deflate.
    /// </summary>
    /// <param name="writer">The writer of the class.</param>
    /// <param name="name">The name of the property.</param>
    /// <param name="write">Writes the uncompressed bytes.</param>
    private static void WriteDeflatedProperty(StreamWriter writer, string name, Action<Stream> write)
    {
        using MemoryStream stream = new();
        using (DeflateStream deflate = new(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            write(deflate);
        }

        writer.WriteLine($"    public static ReadOnlySpan<byte> {name} => new byte[]");
        writer.WriteLine("    {");

        stream.Position = 0;

        writer.Write("        ");

        long length = stream.Length;
        while (true)
        {
            int b = stream.ReadByte();

            if (b == -1)
            {
                break;
            }

            writer.Write(b.ToString());

            if (stream.Position % 100 > 0 && stream.Position != length)
            {
                writer.Write(", ");
            }
            else
            {
                writer.Write(',');
                writer.Write(Environment.NewLine);

                if (stream.Position != length)
                {
                    writer.Write("        ");
                }
            }
        }

        writer.WriteLine("    };");
    }

    private static StreamReader GetStreamReader(string path)
    {
        string filename = Path.Combine(GeneratorPaths.GetRulesDirectory(SolutionDirectoryFullPath), path);
        return File.OpenText(filename);
    }

    private static FileStream GetStreamWriter(string path)
    {
        string filename = Path.Combine(GeneratorPaths.GetResourcesDirectory(SolutionDirectoryFullPath), path);
        return File.Create(filename);
    }

    private static string GetSolutionDirectoryFullPathImpl()
    {
        string assemblyLocation = typeof(Generator).Assembly.Location;
        string notFoundMessage = $"Unable to find the PinataLabs.Typography solution directory from {assemblyLocation}!";

        var assemblyFile = new FileInfo(assemblyLocation);

        DirectoryInfo directory = assemblyFile.Directory
            ?? throw new DirectoryNotFoundException(notFoundMessage);

        while (!directory.EnumerateFiles(SolutionFileName).Any())
        {
            DirectoryInfo? parent;
            try
            {
                parent = directory.Parent;
            }
            catch (Exception ex)
            {
                throw new DirectoryNotFoundException(
                    $"Unable to find the PinataLabs.Typography solution directory from {assemblyLocation} because of {ex.GetType().Name}!",
                    ex);
            }

            directory = parent ?? throw new DirectoryNotFoundException(notFoundMessage);
        }

        return directory.FullName;
    }

    private static int ParseHexInt(string value)
        => int.Parse(value, NumberStyles.HexNumber);
}
