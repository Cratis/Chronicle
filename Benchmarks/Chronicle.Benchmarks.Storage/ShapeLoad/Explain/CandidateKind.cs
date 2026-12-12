// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Original classification in the index audit.</summary>
internal enum CandidateKind
{
    /// <summary>Existing index proposed for removal.</summary>
    Drop = 0,

    /// <summary>Proposed addition or backfill.</summary>
    Add = 1
}
