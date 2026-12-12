// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Findings for one audit candidate on one provider.</summary>
/// <param name="Id">Audit label.</param>
/// <param name="Name">Index or proposed key.</param>
/// <param name="Kind">Audit classification.</param>
/// <param name="Applicable">Whether the fixture can evaluate the candidate.</param>
/// <param name="Status">Evidence status.</param>
/// <param name="Note">Provider or fixture caveat.</param>
/// <param name="IndexNames">Resolved physical index names.</param>
/// <param name="Shapes">Shape-level evidence.</param>
/// <param name="SizeBytes">Measured candidate index bytes.</param>
/// <param name="UsageDelta">Observed counters by index.</param>
internal sealed record CandidateEvidence(
    string Id,
    string Name,
    CandidateKind Kind,
    bool Applicable,
    string Status,
    string? Note,
    string[] IndexNames,
    IReadOnlyList<ShapeComparison> Shapes,
    long? SizeBytes = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, long>>? UsageDelta = null);
