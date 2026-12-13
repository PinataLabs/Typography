// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;

namespace PinataLabs.Typography;

/// <summary>
/// The exception that a reader limited to its table throws for a read past the end of the table. The loader of the table
/// catches it, and the font loads as one without the table, as HarfBuzz drops a table that fails to sanitize.
/// </summary>
internal sealed class TableOverrunException : Exception
{
    public TableOverrunException()
        : base("A structure of the table does not fit within it.")
    {
    }
}
