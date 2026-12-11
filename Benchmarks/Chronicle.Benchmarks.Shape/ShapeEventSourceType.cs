// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A source group with related event types and a shared pool of entities.
/// </summary>
/// <param name="Index">The zero-based group index.</param>
/// <param name="Name">The synthetic group name.</param>
/// <param name="IsExplicit">Whether events use the group name as their source type.</param>
/// <param name="StreamType">The named stream type, or null for default streams.</param>
/// <param name="CarriesSubjects">Whether events carry subjects.</param>
/// <param name="EventTypeIds">The event type IDs available to emit.</param>
public sealed record ShapeEventSourceType(
    int Index,
    string Name,
    bool IsExplicit,
    string? StreamType,
    bool CarriesSubjects,
    ImmutableArray<string> EventTypeIds);
