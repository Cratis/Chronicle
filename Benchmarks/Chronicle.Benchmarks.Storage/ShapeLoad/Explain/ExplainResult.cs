// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Evidence and restoration status for one provider.</summary>
/// <param name="Provider">The fixture engine.</param>
/// <param name="Location">The observed fixture target.</param>
/// <param name="LogicalPayloadBytes">Uncompressed fixture event-content bytes.</param>
/// <param name="Candidates">All audit rows, including inapplicable rows.</param>
/// <param name="Controls">Read-only control plans.</param>
/// <param name="Stats">Initial size and usage metrics.</param>
/// <param name="StateRestored">Whether all index states matched their initial snapshots.</param>
internal sealed record ExplainResult(
    StorageProvider Provider,
    string Location,
    long LogicalPayloadBytes,
    IReadOnlyList<CandidateEvidence> Candidates,
    IReadOnlyList<ShapeComparison> Controls,
    IndexStats Stats,
    bool StateRestored);
