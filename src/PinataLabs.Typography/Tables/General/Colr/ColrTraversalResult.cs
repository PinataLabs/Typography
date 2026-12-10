// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// What a traversal did.
/// </summary>
/// <param name="HasPaint">Whether the glyph has a paint graph that the traversal could start from.</param>
/// <param name="Edges">The number of edges that the traversal charged, which is at most <see cref="ColrPaintTraversal.MaxEdges"/>.</param>
/// <param name="IsTruncated">Whether the traversal stopped at the depth limit or the edge budget before the graph ended.</param>
internal readonly record struct ColrTraversalResult(bool HasPaint, int Edges, bool IsTruncated);
