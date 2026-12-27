// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.SqlClustering;

/// <summary>
/// The outcome of removing and recreating one namespace across the SQL cluster.
/// </summary>
/// <param name="Round">The round index.</param>
/// <param name="RemovedThrough">The silo that received the removal request.</param>
/// <param name="RecreatedThrough">The silo that received the first request after removal.</param>
/// <param name="Failure">The failure and its context, if any.</param>
/// <param name="StartedEmpty">Whether the first read after removal saw an empty log.</param>
/// <param name="RecreatedValue">The protected value appended after removal.</param>
/// <param name="EventsSeenBySilo">The events that each silo read after recreation.</param>
public record NamespaceRecreationRound(
    int Round,
    int RemovedThrough,
    int RecreatedThrough,
    string? Failure,
    bool StartedEmpty,
    string RecreatedValue,
    IReadOnlyDictionary<int, IReadOnlyList<(ulong SequenceNumber, string Value)>> EventsSeenBySilo);
