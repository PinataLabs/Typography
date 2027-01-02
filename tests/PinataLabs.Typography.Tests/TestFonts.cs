// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace PinataLabs.Typography.Tests;

public static class TestFonts
{
    private static readonly ConcurrentDictionary<string, byte[]> Cache = new();

    public static string TwemojiMozillaFile => GetFullPath("Twemoji Mozilla.ttf");

    public static string SegoeuiEmojiFile => GetFullPath("seguiemj-win11.ttf");

    public static string CarterOneFile => GetFullPath("Carter_One/CarterOne.ttf");

    public static string WendyOneFile => GetFullPath("Wendy_One/WendyOne-Regular.ttf");

    public static string TekoVariableFile => GetFullPath("Teko/Teko-Variable.ttf");

    // A face of the Matching Sans family, built by tests/tools/generate_font_matching_fonts.py.
    // The face is the file name without "MatchingSans-" and ".ttf", such as "Light" or "CondensedBold".
    public static string MatchingSansFile(string face) => GetFullPath($"Matching/MatchingSans-{face}.ttf");

    // Font from: https://google-webfonts-helper.herokuapp.com/fonts/open-sans?subsets=cyrillic,cyrillic-ext,greek,greek-ext,hebrew,latin,latin-ext,vietnamese
    public static string OpenSansFile => GetFullPath("OpenSans-Regular.ttf");

    public static string OpenSansFileWoff1 => GetFullPath("OpenSans-Regular.woff");

    public static string OpenSansFileWoff2 => GetFullPath("OpenSans-Regular.woff2");

    public static string SimpleFontFile => GetFullPath("SixLaborsSampleAB.ttf");

    public static string SimpleFontFileWoff => GetFullPath("SixLaborsSampleAB.woff");

    // Built by tests/tools/generate_deleted_run_font.py.
    public static string DeletedRunFile => GetFullPath("DeletedRun.ttf");

    // Built by tests/tools/generate_gsub_lookup_order_font.py.
    public static string GsubLookupOrderFile => GetFullPath("GsubLookupOrder.ttf");

    // Built by tests/tools/generate_short_metrics_font.py, which also writes the fontTools reference.
    public static string ShortMetricsFile => GetFullPath("ShortMetrics.ttf");

    public static string ShortMetricsFontToolsReference => GetFullPath("ShortMetrics.fonttools.json");

    // Built by tests/tools/generate_caret_positions_fonts.py. The two fonts have the same ligatures, and only the first has
    // GDEF ligature carets.
    public static string CaretPositionsFile => GetFullPath("CaretPositions.ttf");

    public static string CaretPositionsNoCaretsFile => GetFullPath("CaretPositionsNoCarets.ttf");

    // Built by tests/tools/generate_missing_os2_fonts.py, which also writes the HarfBuzz reference.
    // The face is the file name without "NoOs2-", such as "Regular.ttf".
    public static string NoOs2File(string face) => GetFullPath($"NoOs2-{face}");

    public static string NoOs2HarfBuzzReference => GetFullPath("NoOs2.harfbuzz.json");

    // Built by tests/tools/generate_gpos_lookup_order_font.py, which also writes the HarfBuzz reference.
    public static string GposLookupOrderFile => GetFullPath("GposLookupOrder.ttf");

    public static string GposLookupOrderHarfBuzzReference => GetFullPath("GposLookupOrder.harfbuzz.json");

    // Built by tests/tools/generate_chain_backtrack_reference.py, which also writes the HarfBuzz reference.
    public static string ChainBacktrackFile => GetFullPath("ChainBacktrack.ttf");

    public static string ChainBacktrackHarfBuzzReference => GetFullPath("ChainBacktrack.harfbuzz.json");

    // Built by tests/tools/generate_indic_reordering_reference.py, which also writes the HarfBuzz reference.
    public static string IndicReorderingFile => GetFullPath("IndicReordering.ttf");

    public static string IndicReorderingHarfBuzzReference => GetFullPath("IndicReordering.harfbuzz.json");

    // Built by tests/tools/generate_indic_old_spec_reference.py, which also writes the HarfBuzz reference.
    public static string IndicOldSpecFile => GetFullPath("IndicOldSpec.ttf");

    public static string IndicOldSpecHarfBuzzReference => GetFullPath("IndicOldSpec.harfbuzz.json");

    // Written by tests/tools/generate_per_syllable_reference.py, with the PerSyllable fonts.
    public static string PerSyllableHarfBuzzReference => GetFullPath("PerSyllable.harfbuzz.json");

    // Built by tests/tools/generate_lookup_flags_reference.py, which also writes the HarfBuzz reference.
    public static string LookupFlagsFile => GetFullPath("LookupFlags.ttf");

    public static string LookupFlagsHarfBuzzReference => GetFullPath("LookupFlags.harfbuzz.json");

    // Written by tests/tools/generate_default_langsys_reference.py.
    public static string DefaultLangSysHarfBuzzReference => GetFullPath("DefaultLangSys.harfbuzz.json");

    // Written by tests/tools/generate_feature_list_reference.py, with FeatureList.ttf and FeatureListHostile.ttf.
    public static string FeatureListHarfBuzzReference => GetFullPath("FeatureList.harfbuzz.json");

    // Written by tests/tools/derive_harfbuzz_script_tags.py, with ScriptTags.ttf.
    public static string ScriptTagsHarfBuzzReference => GetFullPath("ScriptTags.harfbuzz.json");

    // Written by tests/tools/generate_normalization_reference.py, with the Normalization fonts.
    public static string NormalizationHarfBuzzReference => GetFullPath("Normalization.harfbuzz.json");

    // Written by tests/tools/generate_universal_shaper_reference.py, with the UniversalShaper fonts.
    public static string UniversalShaperHarfBuzzReference => GetFullPath("UniversalShaper.harfbuzz.json");

    // Written by tests/tools/generate_shaper_choice_reference.py, with the ShaperChoice fonts.
    public static string ShaperChoiceHarfBuzzReference => GetFullPath("ShaperChoice.harfbuzz.json");

    // Written by tests/tools/generate_cluster_reference.py, with the Clusters fonts.
    public static string ClustersHarfBuzzReference => GetFullPath("Clusters.harfbuzz.json");

    // Written by tests/tools/generate_default_ignorable_reference.py, with the DefaultIgnorables fonts.
    public static string DefaultIgnorablesHarfBuzzReference => GetFullPath("DefaultIgnorables.harfbuzz.json");

    // Written by tests/tools/generate_joiners_reference.py, with Joiners.ttf.
    public static string JoinersHarfBuzzReference => GetFullPath("Joiners.harfbuzz.json");

    // Written by tests/tools/generate_mongolian_lookups_reference.py, with MongolianLookups.ttf.
    public static string MongolianLookupsHarfBuzzReference => GetFullPath("MongolianLookups.harfbuzz.json");

    // Written by tests/tools/generate_text_run_context_reference.py.
    public static string TextRunContextHarfBuzzReference => GetFullPath("TextRunContext.harfbuzz.json");

    // Built by tests/tools/generate_script_run_context_reference.py, which also writes the HarfBuzz reference.
    public static string ScriptRunContextFile => GetFullPath("ScriptRunContext.ttf");

    public static string ScriptRunContextHarfBuzzReference => GetFullPath("ScriptRunContext.harfbuzz.json");

    // Built by tests/tools/generate_nesting_limit_reference.py, which also writes the HarfBuzz reference.
    public static string NestingLimitFile => GetFullPath("NestingLimit.ttf");

    public static string NestingLimitHarfBuzzReference => GetFullPath("NestingLimit.harfbuzz.json");

    // Built by tests/tools/generate_operation_budget_reference.py, which also writes the HarfBuzz reference.
    public static string OperationBudgetFile => GetFullPath("OperationBudget.ttf");

    public static string OperationBudgetHarfBuzzReference => GetFullPath("OperationBudget.harfbuzz.json");

    // Built by tests/tools/generate_lookup_iteration_reference.py, which also writes the HarfBuzz reference.
    public static string LookupIterationFile => GetFullPath("LookupIteration.ttf");

    public static string LookupIterationHarfBuzzReference => GetFullPath("LookupIteration.harfbuzz.json");

    // Built by tests/tools/generate_font_run_context_reference.py, which also writes the HarfBuzz reference.
    public static string FontRunContextFile => GetFullPath("FontRunContext.ttf");

    public static string FontRunContextFallbackFile => GetFullPath("FontRunContextFallback.ttf");

    public static string FontRunContextHarfBuzzReference => GetFullPath("FontRunContext.harfbuzz.json");

    // Built by tests/tools/generate_vertical_marks_reference.py, which also writes the HarfBuzz references.
    public static string VerticalMarksWithoutGposFile => GetFullPath("VerticalMarksWithoutGpos.ttf");

    public static string VerticalMarksWithoutGposHarfBuzzReference => GetFullPath("VerticalMarksWithoutGpos.harfbuzz.json");

    // Written by tests/tools/generate_font_fallback_cluster_reference.py, with the FontFallbackCluster fonts.
    public static string FontFallbackClusterHarfBuzzReference => GetFullPath("FontFallbackCluster.harfbuzz.json");

    // Written by tests/tools/generate_thai_pua_reference.py, with the ThaiPua fonts.
    public static string ThaiPuaHarfBuzzReference => GetFullPath("ThaiPua.harfbuzz.json");

    // Written by tests/tools/generate_universal_forms_reference.py, with UniversalForms.ttf.
    public static string UniversalFormsHarfBuzzReference => GetFullPath("UniversalForms.harfbuzz.json");

    // Written by tests/tools/generate_khmer_reference.py.
    public static string KhmerHarfBuzzReference => GetFullPath("Khmer.harfbuzz.json");

    // Written by tests/tools/generate_item_variation_store_reference.py, from the two variable test fonts.
    public static string ItemVariationStoreFontToolsReference => GetFullPath("ItemVariationStore.fonttools.json");

    // Built by tests/tools/generate_font_variations_reference.py, which also writes the fontTools reference.
    // VariationAxes has the axes wght, wdth, opsz, ital and a hidden GRAD, and VariationSlant has wght and slnt.
    public static string VariationAxesFile => GetFullPath("Variations/VariationAxes.ttf");

    public static string VariationSlantFile => GetFullPath("Variations/VariationSlant.ttf");

    public static string FontVariationsFontToolsReference => GetFullPath("Variations/FontVariations.fonttools.json");

    public static string FontDescriptorFontToolsReference => GetFullPath("FontDescriptor.fonttools.json");

    // Written by tests/tools/generate_cff2_outline_reference.py, from SourceSans3VF-Upright.otf.
    public static string Cff2OutlinesFontToolsReference => GetFullPath("Variations/Cff2Outlines.fonttools.json");

    // Built by tests/tools/generate_metrics_variation_reference.py, which also writes the fontTools reference. Both fonts have
    // the axes wght and wdth, HVAR with mappings of the side bearings, vhea, vmtx, VVAR, and an MVAR for every metric that the
    // library reads. The hhea, typo and win metrics differ. VariationMetricsTypo has USE_TYPO_METRICS set, and the other does not.
    public static string VariationMetricsFile => GetFullPath("Variations/VariationMetrics.ttf");

    public static string VariationMetricsTypoFile => GetFullPath("Variations/VariationMetricsTypo.ttf");

    public static string MetricsVariationsFontToolsReference => GetFullPath("Variations/MetricsVariations.fonttools.json");

    // Built by tests/tools/generate_metrics_variation_reference.py, which also writes the fontTools reference. Both are CFF2 fonts
    // with the axis wght, vhea, vmtx and a VVAR with advance heights. The tops of their glyphs move with wght. VariationCff2Vertical
    // maps no top side bearing, and VariationCff2VerticalTsb has a map.
    public static string Cff2VerticalOriginsFontToolsReference => GetFullPath("Variations/Cff2VerticalOrigins.fonttools.json");

    // Built by tests/tools/generate_hinted_variable_font.py, which also writes the reference. The font has the axes wght and wdth, the
    // tables fpgm, prep, cvt, cvar and gvar, and glyphs whose hinting depends on the control values and on the coordinates.
    public static string HintedVariableFile => GetFullPath("Variations/HintedVariable.ttf");

    public static string HintedVariableFontToolsReference => GetFullPath("Variations/HintedVariable.fonttools.json");

    // Built by the same script: HintedVariable.ttf with the glyphs R and T, which go to the phantom points, and with 'HVAR' and 'VVAR' tables
    // whose advances and side bearings are not the deltas of the phantom points.
    public static string HintedVariableMetricsTablesFile => GetFullPath("Variations/HintedVariableMetricsTables.ttf");

    public static string HintedVariableMetricsTablesReference => GetFullPath("Variations/HintedVariableMetricsTables.fonttools.json");

    // Written by tests/tools/generate_gvar_reference.py, from Teko-Variable.ttf.
    public static string GvarFontToolsReference => GetFullPath("Variations/Gvar.fonttools.json");

    // Written by tests/tools/generate_hebrew_marks_reference.py, with HebrewKernMark.ttf.
    public static string HebrewMarksHarfBuzzReference => GetFullPath("HebrewMarks.harfbuzz.json");

    // Written by tests/tools/generate_use_syllable_reference.py, with the Syllables fonts.
    public static string SyllablesHarfBuzzReference => GetFullPath("Syllables.harfbuzz.json");

    public static string ArabicFontFile => GetFullPath("Dubai-Regular.ttf");

    public static string Anchor2FontFile => GetFullPath("DejaVuSans.ttf");

    public static string SegeouiFontFile => GetFullPath("Segoeui.ttf");

    public static string TimesNewRomanFile => GetFullPath("TimesNewRoman.ttf");

    // Noto Sans (OFL-1.1): https://github.com/notofonts/notofonts.github.io/tree/main/fonts
    public static string NotoSansOghamFile => GetFullPath("Noto/NotoSansOgham-Regular.ttf");

    public static string NotoSansRunicFile => GetFullPath("Noto/NotoSansRunic-Regular.ttf");

    // Noto Sans Myanmar (OFL-1.1, licence in NotoSansMyanmar/OFL.txt): https://github.com/notofonts/myanmar
    public static string NotoSansMyanmarRegular => GetFullPath("NotoSansMyanmar/NotoSansMyanmar-Regular.ttf");

    // Source Sans 3 variable, upright, CFF2 outlines (OFL-1.1, see SourceSans3/OFL.txt), unmodified:
    // https://github.com/adobe-fonts/source-sans/blob/release/VF/SourceSans3VF-Upright.otf
    // Default instance is wght=200 (ExtraLight).
    public static string SourceSans3VariableCff2File => GetFullPath("SourceSans3/SourceSans3VF-Upright.otf");

    // FdSelect format 0: https://github.com/adobe-fonts/fdarray-test/
    public static string FDArrayTest257File => GetFullPath("FDArrayTest257.otf");

    /// <summary>
    /// Gets a gsub test font file which has the following substitution for unit tests:
    /// - Single Substitution: A -> B
    /// - Multiple Substitution: C -> D
    /// - Alternate Substitution: E -> F
    /// </summary>
    public static string GSubTestFontFile1 => GetFullPath("GsubTestFont1.ttf");

    /// <summary>
    /// Gets a gsub test font file which has the following substitution for unit tests:
    /// - Chained Context Substitution, Format 3: x=y -> x>y
    /// - Reverse Chaining Contextual Single Substitution: X89 -> XYZ
    /// </summary>
    public static string GSubTestFontFile2 => GetFullPath("GsubTestFont2.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Chained Context Substitution, Format 2:
    /// "\u1361\u136B\u1361" -> The character in the middle should be replaced with the final form.
    /// </summary>
    public static string GSubTestFontFile3 => GetFullPath("TestShapeEthi.ttf");

    /// <summary>
    /// Gets a gsub test file specifically crafted to intiate a billion laughs attack.
    /// </summary>
    public static string GSubLookupType2BillionLaughs => GetFullPath("TestGSUBThree.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Context Substitution Format 1:
    /// "6566" ("\u0041\u0042") -> "6576"
    /// </summary>
    public static string GSubLookupType5Format1 => GetFullPath("GsubLookupType5Format1.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Context Substitution Format 3:
    /// "65666768" ("\u0041\u0042\u0043\u0044") -> "657678"
    /// </summary>
    public static string GSubLookupType5Format3 => GetFullPath("GsubLookupType5Format3.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Context Substitution Format 2:
    /// "6566" ("\u0041\u0042") -> "6576"
    /// </summary>
    public static string GSubLookupType5Format2 => GetFullPath("GsubLookupType5Format2.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Chained Contexts Substitution Subtable Format 1:
    /// "20212223" ("\u0014\u0015\u0016\u0017") -> "20636423"
    /// </summary>
    public static string GSubLookupType6Format1 => GetFullPath("GsubLookupType6Format1.ttf");

    /// <summary>
    /// Gets a gsub test font file (from harfbuzz tests) which has the following substitution for unit tests:
    /// - Chained Contexts Substitution Subtable Format 2:
    /// "20212223" ("\u0014\u0015\u0016\u0017") -> "20216423"
    /// </summary>
    public static string GSubLookupType6Format2 => GetFullPath("GsubLookupType6Format2.ttf");

    /// <summary>
    /// Gets a gsub test font file which has the following substitution for unit tests:
    /// - Chained Context Substitution, Format 3: [bovw] -> [a-z]
    /// Script from FontForge example: https://fontforge.org/docs/ui/dialogs/contextchain.html
    /// </summary>
    public static string FormalScript => GetFullPath("FormalScript.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Single Adjustment Positioning, Format 1: "\u0012" and "\u0014" XPlacement minus 200.
    /// </summary>
    public static string GposLookupType1Format1 => GetFullPath("GposLookupType1Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Single Adjustment Positioning, Format 2: "\u0012" XPlacement minus 200 and "\u0014" XPlacement minus 300.
    /// </summary>
    public static string GposLookupType1Format2 => GetFullPath("GposLookupType1Format2.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Pair Adjustment Positioning, Format 1: "\u0012\u0014" first XPlacement minus 300 and second YPlacement minus 400.
    /// </summary>
    public static string GposLookupType2Format1 => GetFullPath("GposLookupType2Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Cursive Attachment Positioning, Format 1: "\u0012\u0012" characters should overlap.
    /// </summary>
    public static string GposLookupType3Format1 => GetFullPath("GposLookupType3Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Mark-to-Base Attachment Positioning, Format 1: "\u0012\u0013" Base 100, 150; Mark 200, 230
    /// </summary>
    public static string GposLookupType4Format1 => GetFullPath("GposLookupType4Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Mark-to-Ligature Attachment Positioning, Format 1: "\u0012\u0013" Ligature 100, 150; Mark 200, 230
    /// </summary>
    public static string GposLookupType5Format1 => GetFullPath("GposLookupType5Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Mark-to-Mark Attachment Positioning, Format 1: "\u0012\u0013" FirstMark 100, 150; SecondMark 200, 230
    /// </summary>
    public static string GposLookupType6Format1 => GetFullPath("GposLookupType6Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Contextual Positioning Subtables, Format 1: "\u0014\u0015\u0016" XPlacement plus 20.
    /// </summary>
    public static string GposLookupType7Format1 => GetFullPath("GposLookupType7Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Contextual Positioning Subtables, Format 2: "\u0014\u0015\u0016" XPlacement plus 20.
    /// </summary>
    public static string GposLookupType7Format2 => GetFullPath("GposLookupType7Format2.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Contextual Positioning Subtables, Format 3: "\u0014\u0015\u0016" XPlacement plus 20.
    /// </summary>
    public static string GposLookupType7Format3 => GetFullPath("GposLookupType7Format3.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Chained Contexts Positioning, Format 1:
    /// "\u0014\u0015\u0016\u0017" backtrack:\u0014, input:\u0015\u0016, lookahead:u0017 -> XPlacement plus 200.
    /// </summary>
    public static string GposLookupType8Format1 => GetFullPath("GposLookupType8Format1.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Chained Contexts Positioning, Format 2:
    /// "\u0014\u0015\u0016\u0017" backtrack:\u0014, input:\u0015\u0016, lookahead:u0017 -> XPlacement plus 200.
    /// </summary>
    public static string GposLookupType8Format2 => GetFullPath("GposLookupType8Format2.ttf");

    /// <summary>
    /// Gets a gpos test font file which has the following substitution for unit tests:
    /// - Chained Contexts Positioning, Format 3:
    /// "\u0014\u0015\u0016\u0017" backtrack:\u0014, input:\u0015\u0016, lookahead:u0017 -> XPlacement plus 200.
    /// </summary>
    public static string GposLookupType8Format3 => GetFullPath("GposLookupType8Format3.ttf");

    /// <summary>
    /// Gets the eb-garamond font, which can be used to test old style figures feature.
    /// </summary>
    public static string EbGaramond => GetFullPath("EBGaramond-Regular.ttf");

    public static string RobotoRegular => GetFullPath("Roboto-Regular.ttf");

    public static string SimpleTrueTypeCollection => GetFullPath("Sample.ttc");

    public static string WhitneyBookFile => GetFullPath("whitney-book.ttf");

    public static string Version1Font => GetFullPath("Font-Version1.ttf");

    public static string NotoSansSCThinFile => GetFullPath("NotoSansSC-Thin.ttf");

    public static string NotoSansKRRegular => GetFullPath("NotoSansKR-Regular.otf");

    /// <summary>
    /// Gets an asymmetric-metric font built by tests/tools/central_baseline/build_font.py.
    /// </summary>
    public static string CentralBaselineTestFile => GetFullPath("CentralBaselineTest.ttf");

    public static string NotoSansBalineseRegular => GetFullPath("NotoSansBalinese-Regular.ttf");

    public static string NotoSansBengaliRegular => GetFullPath("NotoSansBengali-Regular.ttf");

    public static string NotoSansDevanagariRegular => GetFullPath("NotoSansDevanagari-Regular.ttf");

    public static string NotoSerifKannadaRegular => GetFullPath("NotoSerifKannada-Regular.ttf");

    public static string NotoSansTeluguRegular => GetFullPath("NotoSansTelugu-Regular.ttf");

    public static string NotoSansTamilRegular => GetFullPath("NotoSansTamil-Regular.ttf");

    public static string NotoSansKannadaRegular => GetFullPath("NotoSansKannada-Regular.ttf");

    public static string NotoSansGurmukhiRegular => GetFullPath("NotoSansGurmukhi-Regular.ttf");

    public static string NotoSansGujaratiRegular => GetFullPath("NotoSansGujarati-Regular.ttf");

    public static string NotoSansMalayalamRegular => GetFullPath("NotoSansMalayalam-Regular.ttf");

    public static string NotoSansOriyaRegular => GetFullPath("NotoSansOriya-Regular.ttf");

    public static string NotoSansKhmerRegular => GetFullPath("NotoSansKhmer-Regular.ttf");

    public static string HelveticaTTCFile => GetFullPath("Helvetica.ttc");

    public static string MeQuranFile => GetFullPath("me_quran_volt_newmet.ttf");

    public static string PMINGLIUFile => GetFullPath("PMINGLIU.ttf");

    public static string AliceFrancesHMKRegularFile => GetFullPath("AliceFrancesHMK-Regular.ttf");

    public static string SumanaRegularFile => GetFullPath("Sumana-Regular.ttf");

    public static string DFKaiSBFile => GetFullPath("kaiu.ttf");

    public static Stream TwemojiMozillaData() => OpenStream(TwemojiMozillaFile);

    public static Stream SegoeuiEmojiData() => OpenStream(SegoeuiEmojiFile);

    public static Stream WendyOneFileData() => OpenStream(WendyOneFile);

    public static Stream CarterOneFileData() => OpenStream(CarterOneFile);

    public static Stream SimpleFontFileData() => OpenStream(SimpleFontFile);

    public static Stream ArabicFontFileData() => OpenStream(ArabicFontFile);

    public static Stream OpenSansTtfData() => OpenStream(OpenSansFile);

    public static Stream OpensSansWoff1Data() => OpenStream(OpenSansFileWoff1);

    public static Stream OpensSansWoff2Data() => OpenStream(OpenSansFileWoff2);

    public static Stream SimpleFontFileWoffData() => OpenStream(SimpleFontFileWoff);

    public static Stream SSimpleTrueTypeCollectionData() => OpenStream(SimpleTrueTypeCollection);

    public static class Issues
    {
        public static string Issue96File => GetFullPath("Issues/Issue96.fuzz");

        public static string Issue97File => GetFullPath("Issues/Issue97.fuzz");

        public static string Issue298File => GetFullPath("Issues/StyleScript.ttf");
    }

    /// <summary>
    /// Gets the full path of a file under the Fonts directory.
    /// </summary>
    public static string GetPath(string relativePath) => GetFullPath(relativePath);

    // Each call gets its own read-only stream over a shared byte array that is never
    // mutated, so tests that run in parallel never share a stream position.
    private static Stream OpenStream(string path)
        => new MemoryStream(Cache.GetOrAdd(path, File.ReadAllBytes), writable: false);

    private static string GetFullPath(string path)
    {
        string root = Path.GetDirectoryName(typeof(TestFonts).GetTypeInfo().Assembly.Location)
            ?? throw new DirectoryNotFoundException("could not find the test assembly directory");

        string[] paths = new[]
        {
            "Fonts",
            @"..\..\Fonts",
            @"..\..\..\..\Fonts",
            @"..\..\..\..\..\Fonts"
        };

        IEnumerable<string> fullPaths = paths.Select(x => Path.GetFullPath(Path.Combine(root, x)));
        string? rootPath = fullPaths.FirstOrDefault(Directory.Exists);

        if (rootPath == null)
        {
            throw new DirectoryNotFoundException($"could not find the font folder in any of these location, \n{string.Join("\n", fullPaths)}");
        }

        return Path.Combine(rootPath, path);
    }
}
