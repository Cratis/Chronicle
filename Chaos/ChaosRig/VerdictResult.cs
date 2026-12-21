// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Reports consistency failures and their diagnostic details.
/// </summary>
/// <param name="Lost">The missing acknowledged event count.</param>
/// <param name="Duplicated">The duplicate event count.</param>
/// <param name="Gaps">The sequence gap count.</param>
/// <param name="ObserversBehind">The observer progress failure count.</param>
/// <param name="ProjectionsBehind">The projection mismatch count.</param>
/// <param name="ReducersBehind">The reducer mismatch count.</param>
/// <param name="FailedPartitions">The failed partition count.</param>
/// <param name="ReactorDuplicates">The informational at-least-once reactor redelivery count.</param>
/// <param name="Violations">The diagnostic violations.</param>
internal sealed record VerdictResult(int Lost, int Duplicated, int Gaps, int ObserversBehind, int ProjectionsBehind, int ReducersBehind, int FailedPartitions, int ReactorDuplicates, IReadOnlyList<string> Violations)
{
    /// <summary>
    /// Gets why the snapshot could not establish a stable drain.
    /// </summary>
    public string InconclusiveReason { get; init; } = string.Empty;

    /// <summary>Gets the deadlines that had not elapsed when settling ended.</summary>
    public IReadOnlyList<RecoveryDeadline> PendingRecovery { get; init; } = [];

    /// <summary>Gets the liveness diagnostics before recovery has become eligible.</summary>
    public IReadOnlyList<string> UnresolvedLiveness { get; init; } = [];

    /// <summary>Gets the count of verified recoveries from expected single-writer fencing.</summary>
    public int ExpectedFencingRecoveries { get; init; }

    /// <summary>
    /// Gets whether an invariant failed, excluding redelivery and liveness observations awaiting recovery.
    /// </summary>
    public bool HasFindings => Lost + Duplicated + Gaps + Violations.Count + ScoredLivenessFindings != 0;

    /// <summary>
    /// Gets whether every invariant passed and the durable progress window was observed.
    /// </summary>
    public bool IsClean => !HasFindings && InconclusiveReason.Length == 0;

    /// <summary>
    /// Gets zero for clean, one for actual findings, or two for an inconclusive stability window.
    /// </summary>
    public int ExitCode => (HasFindings, IsClean) switch
    {
        (true, _) => 1,
        (_, true) => 0,
        _ => 2
    };

    int ScoredLivenessFindings => PendingRecovery.Count == 0 ? ObserversBehind + ProjectionsBehind + ReducersBehind + FailedPartitions : 0;
}
