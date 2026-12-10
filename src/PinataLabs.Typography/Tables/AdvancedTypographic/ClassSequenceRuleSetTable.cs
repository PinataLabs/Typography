// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

internal sealed class ClassSequenceRuleSetTable
{
    private ClassSequenceRuleSetTable(ClassSequenceRuleTable[] sequenceRuleTables)
        => this.SequenceRuleTables = sequenceRuleTables;

    public ClassSequenceRuleTable[] SequenceRuleTables { get; }

    /// <summary>
    /// Gets the rule set of a NULL offset, which has no rules.
    /// </summary>
    public static ClassSequenceRuleSetTable Empty { get; } = new([]);

    /// <summary>
    /// Loads the class sequence rule set table.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">Offset from beginning of the ClassSequenceRuleSet table.</param>
    /// <returns>A class sequence rule set table.</returns>
    public static ClassSequenceRuleSetTable Load(BigEndianBinaryReader reader, long offset)
    {
        // ClassSequenceRuleSet
        // +----------+----------------------------------------+---------------------------------------+
        // | Type     | Name                                   | Description                           |
        // +==========+========================================+=======================================+
        // | uint16   | classSeqRuleCount                      | Number of ClassSequenceRule tables.   |
        // +----------+----------------------------------------+---------------------------------------+
        // | Offset16 | classSeqRuleOffsets[classSeqRuleCount] | Array of offsets to ClassSequenceRule |
        // |          |                                        | tables, from beginning of             |
        // |          |                                        | ClassSequenceRuleSet table.           |
        // +----------+----------------------------------------+---------------------------------------+
        reader.Seek(offset, SeekOrigin.Begin);
        ushort seqRuleCount = reader.ReadUInt16();

        using Buffer<ushort> seqRuleOffsetsBuffer = new(seqRuleCount);
        Span<ushort> seqRuleOffsets = seqRuleOffsetsBuffer.GetSpan();
        reader.ReadUInt16Array(seqRuleOffsets);

        var subRules = new ClassSequenceRuleTable[seqRuleCount];
        for (int i = 0; i < subRules.Length; i++)
        {
            subRules[i] = ClassSequenceRuleTable.Load(reader, offset + seqRuleOffsets[i]);
        }

        return new ClassSequenceRuleSetTable(subRules);
    }
}
