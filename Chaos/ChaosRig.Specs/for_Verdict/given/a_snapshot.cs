// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Jobs;
using Cratis.Specifications;

namespace Cratis.Chronicle.Chaos.for_Verdict.given;

/// <summary>
/// Provides a complete acknowledged event and its settled consumers.
/// </summary>
public class a_snapshot : Specification
{
    /// <summary>
    /// Gets a settled snapshot with one acknowledged contribution.
    /// </summary>
    private protected VerdictInput Input { get; } = new()
    {
        Ledger = [new("one", "source", 7, "acked")],
        Events = [new("one", "source", 0, 7)],
        Observers = [new("observer", 0, true)],
        ExpectedObservers = ["observer"],
        FailedPartitions = 0,
        InFlightPartitions = 0,
        Jobs = [],
        Projections = [new("source", 1, 7)],
        Reductions = [new("source", 1, 7)],
        SideLedger = ["one"],
        ExpectedStateDocuments = 1
    };

    /// <summary>Gets an unfinished job with observed step progress.</summary>
    private protected JobValue RunningJob { get; } = new(Guid.Empty, JobStatus.Running, new() { TotalSteps = 2, SuccessfulSteps = 1 });
}
