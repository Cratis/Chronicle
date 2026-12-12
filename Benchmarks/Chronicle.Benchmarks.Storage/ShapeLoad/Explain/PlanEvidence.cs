// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Comparable metrics from a single engine plan. Null metrics are unavailable.</summary>
/// <param name="Indexes">Named indexes in the winning plan.</param>
/// <param name="Scan">Winning operator names.</param>
/// <param name="ExaminedKeys">Index keys examined.</param>
/// <param name="ExaminedRows">Rows or documents examined.</param>
/// <param name="ReturnedRows">Rows returned by the root operator.</param>
/// <param name="Buffers">PostgreSQL shared blocks or SQL Server logical reads.</param>
/// <param name="ElapsedMilliseconds">Advisory elapsed time.</param>
/// <param name="RawPlanPath">Provider-relative path to the unabridged plan.</param>
internal sealed record PlanEvidence(
    string[] Indexes,
    string Scan,
    long? ExaminedKeys = null,
    long? ExaminedRows = null,
    long? ReturnedRows = null,
    long? Buffers = null,
    double? ElapsedMilliseconds = null,
    string? RawPlanPath = null);
