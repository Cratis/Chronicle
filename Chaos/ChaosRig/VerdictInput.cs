// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Collects the independent observations used by the consistency oracle.
/// </summary>
internal sealed record VerdictInput
{
    /// <summary>Gets the durable append intentions.</summary>
    public required IReadOnlyList<LedgerEntry> Ledger { get; init; }

    /// <summary>Gets the persisted event log.</summary>
    public required IReadOnlyList<ObservedEvent> Events { get; init; }

    /// <summary>Gets the reported observer progress.</summary>
    public required IReadOnlyList<ObserverValue> Observers { get; init; }

    /// <summary>Gets the required observer identifiers.</summary>
    public required IReadOnlyList<string> ExpectedObservers { get; init; }

    /// <summary>Gets the failed partition count.</summary>
    public required int FailedPartitions { get; init; }

    /// <summary>Gets the persisted in-flight partition count.</summary>
    public required int InFlightPartitions { get; init; }

    /// <summary>Gets the job status and progress observations.</summary>
    public required IReadOnlyList<JobValue> Jobs { get; init; }

    /// <summary>Gets the projection model states.</summary>
    public required IReadOnlyList<ModelValue> Projections { get; init; }

    /// <summary>Gets the reducer model states.</summary>
    public required IReadOnlyList<ModelValue> Reductions { get; init; }

    /// <summary>Gets the reactor delivery identifiers.</summary>
    public required IReadOnlyList<string> SideLedger { get; init; }

    /// <summary>Gets the persisted observer document count.</summary>
    public required int ExpectedStateDocuments { get; init; }

    /// <summary>Gets whether repeated clean snapshots established a stable drain.</summary>
    public bool Settled { get; init; } = true;

    /// <summary>Gets the deadlines seen in the kernel's recovery state.</summary>
    public IReadOnlyList<RecoveryDeadline> RecoveryDeadlines { get; init; } = [];

    /// <summary>Gets the actual settle cutoff when the stable observation window was not reached.</summary>
    public DateTimeOffset? SettleCutoff { get; init; }

    /// <summary>Gets the kernel exits checked during fault recovery.</summary>
    public IReadOnlyList<KernelExit> KernelExits { get; init; } = [];

    /// <summary>Gets the number of non-terminal jobs.</summary>
    public int PendingJobs => Jobs.Count(job => job.IsOutstanding);
}
