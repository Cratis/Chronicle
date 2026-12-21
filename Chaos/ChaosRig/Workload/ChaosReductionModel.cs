// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Materialized reducer count and sum for one event source.
/// </summary>
/// <param name="Count">Number of contributions.</param>
/// <param name="Sum">Total contribution.</param>
/// <param name="HandledSequences">The ledger sequence numbers already applied to this source.</param>
public sealed record ChaosReductionModel(int Count, long Sum, IReadOnlyList<ulong> HandledSequences);
