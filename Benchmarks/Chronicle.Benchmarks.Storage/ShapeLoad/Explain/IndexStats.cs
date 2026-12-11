// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Available engine metrics for the fixture target.</summary>
/// <param name="IndexSizes">Physical bytes per index, if supported.</param>
/// <param name="IndexUsage">Usage counters per index, if supported.</param>
/// <param name="Relations">Table or collection sizes.</param>
/// <param name="Note">Interpretation caveats.</param>
/// <param name="TotalIndexBytes">Aggregate index bytes, if separately reported by the engine.</param>
internal sealed record IndexStats(
    IReadOnlyDictionary<string, long>? IndexSizes,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, long>>? IndexUsage,
    IReadOnlyList<RelationSize> Relations,
    string Note,
    long? TotalIndexBytes = null);
