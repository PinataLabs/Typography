// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Fuzz;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// Runs the oracle of the fuzz harness for the COLR reader and the paint traversal over the committed corpus, and over a few
/// thousand mutations of its seeds made with a fixed seed. The traversal follows offsets and counts from untrusted data, so it
/// must never throw, close every group and clip it opens, stay within the edge budget, and finish in time.
/// </summary>
public class ColrPaintMutationTests
{
    // An input takes milliseconds when the budgets hold, and the traversal that the stop budget replaced took half a minute on
    // the gradient seed. The limit is far above the first, because the test project runs thousands of tests in parallel.
    private static readonly TimeSpan MaxInputTime = TimeSpan.FromSeconds(10);

    [Test]
    public async Task EveryCorpusInputMeetsTheContract()
    {
        List<string> failures = [];
        string[] files = CorpusFiles();
        foreach (string file in files)
        {
            Check(File.ReadAllBytes(file), Path.GetFileName(file), failures);
        }

        await Assert.That(files.Length).IsGreaterThan(5);
        await Assert.That(failures).IsEmpty();
    }

    [Test]
    public async Task EverySeedIsReadAndPaintsAGlyph()
    {
        // A seed that is rejected, or that paints nothing, would fuzz nothing.
        List<string> idle = [];
        foreach (string file in CorpusFiles())
        {
            string outcome = ColrPaintOracle.Run(File.ReadAllBytes(file));
            if (outcome.Contains(" 0 painted", StringComparison.Ordinal) || outcome == "rejected")
            {
                idle.Add($"{Path.GetFileName(file)}: {outcome}");
            }
        }

        await Assert.That(idle).IsEmpty();
    }

    [Test]
    [Arguments("self-reference", "1 painted, 1 edges")]
    [Arguments("mutual-cycle", "2 painted")]
    [Arguments("ancestor-offset", "1 painted")]
    [Arguments("doubling-60", "16384 edges, truncated")]
    [Arguments("layer-fan-out", "16384 edges, truncated")]
    [Arguments("transform-chain-70", "truncated")]
    [Arguments("deep-sibling", "1 painted, 65 edges, truncated")]
    [Arguments("gradient-fan-out", "1 painted, 19 edges, truncated")]
    public async Task AHostileSeedEndsHowItShould(string seed, string expected)
    {
        string outcome = ColrPaintOracle.Run(File.ReadAllBytes(Path.Combine(CorpusDirectory(), $"seed-{seed}.bin")));

        await Assert.That(outcome).Contains(expected);
    }

    [Test]
    [Arguments(3000, 128)]
    [Arguments(3000, 129)]
    public async Task MutatedSeedsMeetTheContract(int mutations, int seed)
    {
        byte[][] seeds = [.. CorpusFiles().Where(file => Path.GetFileName(file).StartsWith("seed-", StringComparison.Ordinal)).Select(File.ReadAllBytes)];
        Mutator mutator = new(seed);
        List<string> failures = [];
        for (int i = 0; i < mutations && failures.Count < 10; i++)
        {
            byte[] parent = seeds[i % seeds.Length];
            Check(mutator.Mutate(parent, seeds, 2 * parent.Length), $"mutation {i} of seed {i % seeds.Length}", failures);
        }

        await Assert.That(failures).IsEmpty();
    }

    private static string CorpusDirectory() => Path.Combine(AppContext.BaseDirectory, "FuzzCorpus", ColrPaintOracle.Target);

    private static string[] CorpusFiles()
        => [.. Directory.GetFiles(CorpusDirectory()).OrderBy(file => file, StringComparer.Ordinal)];

    // A failure names the input in base 64, so it can be saved into the corpus and replayed.
    private static void Check(byte[] input, string name, List<string> failures)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            ColrPaintOracle.Run(input);
        }
        catch (FuzzFindingException e)
        {
            failures.Add($"{name}: {e.Message} {e.InnerException}\n{Convert.ToBase64String(input)}");
            return;
        }

        if (stopwatch.Elapsed > MaxInputTime)
        {
            failures.Add($"{name}: took {stopwatch.ElapsedMilliseconds} ms\n{Convert.ToBase64String(input)}");
        }
    }
}
