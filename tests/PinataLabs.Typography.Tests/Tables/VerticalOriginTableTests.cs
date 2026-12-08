// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Threading.Tasks;
using PinataLabs.Typography.Tables.Cff;

namespace PinataLabs.Typography.Tests.Tables;

public class VerticalOriginTableTests
{
    // Version 1.0, a default origin of 880, and the records glyph 2 at 900 and glyph 5 at -20.
    private static readonly byte[] Table = [0, 1, 0, 0, 0x03, 0x70, 0, 2, 0, 2, 0x03, 0x84, 0, 5, 0xFF, 0xEC];

    [Test]
    [Arguments((ushort)2, (short)900)]
    [Arguments((ushort)5, (short)-20)]
    [Arguments((ushort)3, (short)880)]
    public async Task GivesTheOriginOfTheRecordOrElseTheDefault(ushort glyphId, short expected)
        => await Assert.That(VerticalOriginTable.Parse(Table)!.GetOriginY(glyphId)).IsEqualTo(expected);

    [Test]
    public async Task GivesNoTableWhenItEndsBeforeItsLastRecord()
        => await Assert.That(VerticalOriginTable.Parse(Table[..^1])).IsNull();

    [Test]
    public async Task GivesNoTableForAnotherMajorVersion()
    {
        byte[] table = (byte[])Table.Clone();
        table[1] = 2;
        await Assert.That(VerticalOriginTable.Parse(table)).IsNull();
    }
}
