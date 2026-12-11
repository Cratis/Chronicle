// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Bytes reported by an engine for a table or collection.</summary>
/// <param name="Name">Relation name.</param>
/// <param name="LogicalBytes">Uncompressed engine data bytes, when available.</param>
/// <param name="PhysicalBytes">On-disk data bytes excluding secondary indexes.</param>
/// <param name="TotalBytes">On-disk bytes including indexes.</param>
internal sealed record RelationSize(string Name, long? LogicalBytes, long? PhysicalBytes, long? TotalBytes);
