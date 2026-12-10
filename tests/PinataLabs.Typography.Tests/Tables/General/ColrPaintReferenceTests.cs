// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.General;
using PinataLabs.Typography.Tables.General.Colr;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// The COLR paint traversal emits what HarfBuzz paints for each glyph of ColrPaint.ttf, which has every paint format.
/// tests/tools/generate_colr_paint_reference.py writes the font and the reference, and says what the reference holds.
/// </summary>
public class ColrPaintReferenceTests
{
    // A coordinate or an angle may differ by 1/64, the tolerance of ADR 0002. A color is in 8 bits, where HarfBuzz and
    // the traversal may round a product of alphas to neighbouring values.
    private const double Tolerance = 1.0 / 64;
    private const double ColorTolerance = 1.5;

    private static readonly JsonDocument Reference = JsonDocument.Parse(File.ReadAllText(TestFonts.GetPath("ColrPaint.harfbuzz.json")));

    // HarfBuzz paints nothing for a bare fill outside any clip, and the traversal emits it. That is issue #310, and the
    // bounds of the glyph are tested in ColrPaintBoundsTests.
    public static IEnumerable<Func<string>> Glyphs()
        => Reference.RootElement.GetProperty("glyphs").EnumerateObject()
            .Where(glyph => glyph.Value.GetProperty("name").GetString() != "noclip_bare_solid")
            .Select<JsonProperty, Func<string>>(glyph => () => glyph.Name);

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task EachGlyphIsPaintedAsHarfBuzzPaintsIt(string glyphId)
    {
        JsonElement expected = Reference.RootElement.GetProperty("glyphs").GetProperty(glyphId);
        int[][] palette = [.. Reference.RootElement.GetProperty("palette").EnumerateArray().Select(color => color.EnumerateArray().Select(c => c.GetInt32()).ToArray())];

        using Stream stream = File.OpenRead(TestFonts.GetPath("ColrPaint.ttf"));
        FontReader reader = new(stream);
        ColrTable table = reader.GetTable<ColrTable>();
        RecordingColrPainter painter = new(palette);

        ColrTraversalResult result = ColrPaintTraversal.Paint(table, ushort.Parse(glyphId), reader.GetTable<MaximumProfileTable>().GlyphCount, painter);

        List<string> differences = [];
        JsonElement events = expected.GetProperty("events");
        if (events.GetArrayLength() != painter.Events.Count)
        {
            differences.Add($"{painter.Events.Count} events, and HarfBuzz has {events.GetArrayLength()}");
        }
        else
        {
            for (int i = 0; i < painter.Events.Count; i++)
            {
                Compare(painter.Events[i], events[i], $"event {i}", differences);
            }
        }

        await Assert.That(differences).IsEmpty();
        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(painter.Open).IsEqualTo(0);
    }

    private static void Compare(object actual, JsonElement expected, string path, List<string> differences)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.String:
                if ((string)actual != expected.GetString())
                {
                    differences.Add($"{path}: {actual}, and HarfBuzz has {expected.GetString()}");
                }

                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                if ((bool)actual != expected.GetBoolean())
                {
                    differences.Add($"{path}: {actual}, and HarfBuzz has {expected.GetBoolean()}");
                }

                break;
            case JsonValueKind.Number:
                double tolerance = path.EndsWith("color", StringComparison.Ordinal) ? ColorTolerance : Tolerance;
                if (Math.Abs(Convert.ToDouble(actual) - expected.GetDouble()) > tolerance)
                {
                    differences.Add($"{path}: {actual}, and HarfBuzz has {expected.GetDouble()}");
                }

                break;
            case JsonValueKind.Array:
                object[] items = (object[])actual;
                if (items.Length != expected.GetArrayLength())
                {
                    differences.Add($"{path}: {items.Length} items, and HarfBuzz has {expected.GetArrayLength()}");
                    break;
                }

                // An array that starts with a bool is a color.
                bool isColor = expected.GetArrayLength() > 0 && expected[0].ValueKind is JsonValueKind.True or JsonValueKind.False;
                for (int i = 0; i < items.Length; i++)
                {
                    Compare(items[i], expected[i], isColor && i > 0 ? $"{path}.color" : $"{path}[{i}]", differences);
                }

                break;
            default:
                differences.Add($"{path}: the reference has {expected.ValueKind}");
                break;
        }
    }
}
