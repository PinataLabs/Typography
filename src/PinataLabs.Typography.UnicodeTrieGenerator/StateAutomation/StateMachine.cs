// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PinataLabs.Typography;
using PinataLabs.Typography.Unicode;

namespace UnicodeTrieGenerator.StateAutomation;

internal class StateMachine
{
    private const int InitialState = 1;
    private const int FailState = 0;

    /// <summary>
    /// Initializes a new instance of the <see cref="StateMachine"/> class.
    /// </summary>
    /// <param name="stateTable">The state table.</param>
    /// <param name="accepting">The accepting states.</param>
    /// <param name="tags">The tags.</param>
    public StateMachine(int[][] stateTable, bool[] accepting, string[][] tags)
    {
        this.StateTable = stateTable;
        this.Accepting = accepting;
        this.Tags = tags;
    }

    /// <summary>
    /// Gets the state table.
    /// </summary>
    public int[][] StateTable { get; }

    /// <summary>
    /// Gets the accepting states.
    /// </summary>
    public bool[] Accepting { get; }

    /// <summary>
    /// Gets the tags.
    /// </summary>
    public string[][] Tags { get; }

    /// <summary>
    /// Reads a state machine that <see cref="Write(BinaryWriter)"/> wrote and deflate compressed.
    /// </summary>
    /// <param name="deflatedData">The compressed state machine.</param>
    /// <returns>The <see cref="StateMachine"/>.</returns>
    public static StateMachine FromDeflated(ReadOnlySpan<byte> deflatedData)
    {
        using BinaryReader reader = Deflated.OpenReader(deflatedData);

        int stateCount = reader.ReadInt32();
        int symbolCount = reader.ReadInt32();

        int[][] stateTable = new int[stateCount][];
        for (int i = 0; i < stateCount; i++)
        {
            int[] row = new int[symbolCount];
            for (int j = 0; j < symbolCount; j++)
            {
                row[j] = reader.ReadUInt16();
            }

            stateTable[i] = row;
        }

        bool[] accepting = new bool[stateCount];
        for (int i = 0; i < stateCount; i++)
        {
            accepting[i] = reader.ReadBoolean();
        }

        string[] distinctTags = new string[reader.ReadInt32()];
        for (int i = 0; i < distinctTags.Length; i++)
        {
            distinctTags[i] = reader.ReadString();
        }

        string[][] tags = new string[stateCount][];
        for (int i = 0; i < stateCount; i++)
        {
            int count = reader.ReadInt32();
            string[] stateTags = count == 0 ? [] : new string[count];
            for (int j = 0; j < count; j++)
            {
                stateTags[j] = distinctTags[reader.ReadUInt16()];
            }

            tags[i] = stateTags;
        }

        return new StateMachine(stateTable, accepting, tags);
    }

    /// <summary>
    /// Returns an iterable object that yields pattern matches over the input sequence.
    /// </summary>
    /// <param name="input">The input sequence.</param>
    /// <returns>The <see cref="IEnumerable{StateMatch}"/>.</returns>
    public IEnumerable<StateMatch> Match(ReadOnlySpan<int> input)
    {
        int state = InitialState;
        int? startRun = null;
        int? lastAccepting = null;

        // A match ends at the last accepting state, which can be before the state that failed.
        string[] lastAcceptingTags = [];

        List<StateMatch> matches = new(input.Length);

        for (int i = 0; i < input.Length; i++)
        {
            int c = input[i];

            state = this.StateTable[state][c];

            if (state == FailState)
            {
                // yield the last match if any.
                if (startRun != null && lastAccepting != null && lastAccepting >= startRun)
                {
                    matches.Add(new StateMatch()
                    {
                        StartIndex = startRun.Value,
                        EndIndex = lastAccepting.Value,
                        Tags = lastAcceptingTags
                    });
                }

                // reset the state as if we started over from the initial state
                state = this.StateTable[InitialState][c];
                startRun = null;
            }

            // start a run if not in the failure state
            if (state != FailState && startRun == null)
            {
                startRun = i;
            }

            // if accepting, mark the potential match end
            if (this.Accepting[state])
            {
                lastAccepting = i;
                lastAcceptingTags = this.Tags[state];
            }

            // reset the state to the initial state if we get into the failure state
            if (state == FailState)
            {
                state = InitialState;
            }
        }

        // yield the last match if any.
        if (startRun != null && lastAccepting != null && lastAccepting >= startRun)
        {
            matches.Add(new StateMatch()
            {
                StartIndex = startRun.Value,
                EndIndex = lastAccepting.Value,
                Tags = lastAcceptingTags
            });
        }

        return matches;
    }

    /// <summary>
    /// Writes the state machine in the form that <see cref="FromDeflated(ReadOnlySpan{byte})"/> reads once it is
    /// deflate compressed. Each state is a ushort and each tag is written once.
    /// </summary>
    /// <param name="writer">The writer.</param>
    public void Write(BinaryWriter writer)
    {
        int symbolCount = this.StateTable[0].Length;
        if (this.StateTable.Any(row => row.Length != symbolCount) || this.Accepting.Length != this.StateTable.Length || this.Tags.Length != this.StateTable.Length)
        {
            throw new InvalidOperationException("Every state needs one row of the same length, an accepting flag and tags.");
        }

        writer.Write(this.StateTable.Length);
        writer.Write(symbolCount);

        foreach (int[] row in this.StateTable)
        {
            foreach (int state in row)
            {
                writer.Write(checked((ushort)state));
            }
        }

        foreach (bool accepting in this.Accepting)
        {
            writer.Write(accepting);
        }

        string[] distinctTags = this.Tags.SelectMany(t => t).Distinct().ToArray();
        writer.Write(distinctTags.Length);
        foreach (string tag in distinctTags)
        {
            writer.Write(tag);
        }

        foreach (string[] stateTags in this.Tags)
        {
            writer.Write(stateTags.Length);
            foreach (string tag in stateTags)
            {
                writer.Write(checked((ushort)Array.IndexOf(distinctTags, tag)));
            }
        }
    }

    /// <summary>
    /// For each match over the input sequence, action functions matching
    /// the tag definitions in the input pattern are called with the startIndex,
    /// length, and the sequence to be sliced.
    /// </summary>
    /// <param name="input">The input sequence.</param>
    /// <param name="actions">The collection of actions.</param>
    public void Apply(int[] input, Dictionary<string, Action<int, int, ArraySlice<int>>> actions)
    {
        foreach (StateMatch match in this.Match(input))
        {
            foreach (string tag in match.Tags)
            {
                if (actions.TryGetValue(tag, out Action<int, int, ArraySlice<int>>? action))
                {
                    action(match.StartIndex, match.EndIndex, new ArraySlice<int>(input, match.StartIndex, match.EndIndex + 1 - match.StartIndex));
                }
            }
        }
    }
}

internal class StateMatch : IEquatable<StateMatch?>
{
    public int StartIndex { get; set; }

    public int EndIndex { get; set; }

    public IList<string> Tags { get; set; } = Array.Empty<string>();

    public override bool Equals(object? obj) => this.Equals(obj as StateMatch);

    public bool Equals(StateMatch? other)
        => other is not null
        && this.StartIndex == other.StartIndex
        && this.EndIndex == other.EndIndex
        && this.Tags.SequenceEqual(other.Tags);

    public override int GetHashCode()
        => HashCode.Combine(this.StartIndex, this.EndIndex, this.Tags);
}
