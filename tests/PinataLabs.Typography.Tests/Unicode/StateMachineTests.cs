// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.Unicode.Resources;
using UnicodeTrieGenerator.StateAutomation;

namespace PinataLabs.Typography.Tests.Unicode;

public class StateMachineTests
{
    private static readonly Dictionary<string, StateMachine> ShapingMachines = new()
    {
        ["indic"] = new(IndicShapingData.StateTable, IndicShapingData.AcceptingStates, IndicShapingData.Tags),
        ["khmer"] = new(KhmerShapingData.StateTable, KhmerShapingData.AcceptingStates, KhmerShapingData.Tags),
        ["use"] = new(UniversalShapingData.StateTable, UniversalShapingData.AcceptingStates, UniversalShapingData.Tags),
    };

    public static IEnumerable<string> ShapingMachineNames => ShapingMachines.Keys;

    [Test]
    [MethodDataSource(nameof(ShapingMachineNames))]
    public async Task MatchesAsTheScanThatRestartsAfterEachMatch(string name)
    {
        StateMachine machine = ShapingMachines[name];
        Random random = new(237);
        string? firstDifference = null;
        for (int run = 0; run < 2000 && firstDifference is null; run++)
        {
            int[] input = RandomWalk(machine, random, random.Next(0, 80));
            StateMatch[] expected = RestartingScan(machine, input);
            StateMatch[] actual = machine.Match(input).ToArray();
            if (!actual.SequenceEqual(expected))
            {
                firstDifference = $"[{string.Join(", ", input)}]: expected {Format(expected)}, got {Format(actual)}";
            }
        }

        await Assert.That(firstDifference).IsNull();
    }

    [Test]
    [NotInParallel]
    public async Task MatchTimeGrowsLinearlyWithAJoinerRunAfterAConsonant()
    {
        StateMachine machine = ShapingMachines["indic"];
        int[] small = ConsonantAndJoiners(2000);
        int[] large = ConsonantAndJoiners(32000);
        double fastestSmall = double.MaxValue;
        double fastestLarge = double.MaxValue;
        int largeMatches = 0;

        // Interleaved rounds, so that both inputs get the same JIT tier at their fastest.
        for (int round = 0; round < 3; round++)
        {
            fastestSmall = Math.Min(fastestSmall, Time(() => machine.Match(small).Count()));
            fastestLarge = Math.Min(fastestLarge, Time(() => largeMatches = machine.Match(large).Count()));
        }

        await Assert.That(largeMatches).IsGreaterThan(0);

        // Sixteen times the input costs sixteen times as much when each state is read at each position once, and
        // 256 times as much when the scan reads the joiners again after each match. The bound sits between the two
        // with a wide margin either side, because a shared CI runner is noisy.
        await Assert.That(fastestLarge).IsLessThan(64 * fastestSmall);
    }

    private static int[] ConsonantAndJoiners(int joiners)
    {
        int[] input = new int[joiners + 1];
        input[0] = IndicCategory(0x0915);
        input.AsSpan(1).Fill(IndicCategory(0x200D));
        return input;
    }

    private static int IndicCategory(uint codePoint) => UnicodeData.GetIndicShapingProperties(codePoint) >> 8;

    // Mostly symbols that the machine can read from where it is, so that inputs reach long matches and runs that
    // the machine reads past its last accepting state.
    private static int[] RandomWalk(StateMachine machine, Random random, int length)
    {
        int symbolCount = machine.StateTable[0].Length;
        int[] input = new int[length];
        int state = 1;
        for (int i = 0; i < length; i++)
        {
            int[] next = machine.StateTable[state];
            int[] readable = Enumerable.Range(0, symbolCount).Where(s => next[s] != 0).ToArray();
            int symbol = readable.Length > 0 && random.NextDouble() < 0.9
                ? readable[random.Next(readable.Length)]
                : random.Next(symbolCount);

            input[i] = symbol;
            state = next[symbol] == 0 ? 1 : next[symbol];
        }

        return input;
    }

    private static StateMatch[] RestartingScan(StateMachine machine, int[] input)
    {
        List<StateMatch> matches = [];
        int start = 0;
        while (start < input.Length)
        {
            int state = 1;
            int lastAccepting = -1;
            string[] tags = [];
            for (int i = start; i < input.Length; i++)
            {
                state = machine.StateTable[state][input[i]];
                if (state == 0)
                {
                    break;
                }

                if (machine.Accepting[state])
                {
                    lastAccepting = i;
                    tags = machine.Tags[state];
                }
            }

            if (lastAccepting < 0)
            {
                start++;
                continue;
            }

            matches.Add(new StateMatch() { StartIndex = start, EndIndex = lastAccepting, Tags = tags });
            start = lastAccepting + 1;
        }

        return [.. matches];
    }

    private static string Format(StateMatch[] matches)
        => string.Join(" ", matches.Select(m => $"{m.StartIndex}-{m.EndIndex}:{string.Join("|", m.Tags)}"));

    private static double Time(Action action)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        action();
        return stopwatch.Elapsed.TotalMilliseconds;
    }
}
