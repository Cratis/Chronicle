// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions;

/// <summary>
/// Compares failed-partition snapshots structurally so SQL live queries emit only real changes.
/// </summary>
public sealed class FailedPartitionEqualityComparer :
    IEqualityComparer<Concepts.Observation.FailedPartition>,
    IEqualityComparer
{
    /// <summary>
    /// Gets the shared comparer instance.
    /// </summary>
    public static readonly FailedPartitionEqualityComparer Instance = new();

    /// <inheritdoc/>
    public bool Equals(Concepts.Observation.FailedPartition? x, Concepts.Observation.FailedPartition? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;

        return SameFailure(x, y) && SameRecovery(x, y) && AttemptsEqual(x.Attempts, y.Attempts);
    }

    /// <inheritdoc/>
    public int GetHashCode(Concepts.Observation.FailedPartition obj) => obj.Id.GetHashCode();

    /// <inheritdoc/>
    bool IEqualityComparer.Equals(object? x, object? y) =>
        Equals(x as Concepts.Observation.FailedPartition, y as Concepts.Observation.FailedPartition);

    /// <inheritdoc/>
    int IEqualityComparer.GetHashCode(object obj) => GetHashCode((Concepts.Observation.FailedPartition)obj);

    static bool SameFailure(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        SameIdentity(x, y) && SameStatus(x, y);

    static bool SameIdentity(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        x.Id == y.Id && x.ObserverId == y.ObserverId && x.Partition == y.Partition;

    static bool SameStatus(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        x.IsResolved == y.IsResolved && x.IsQuarantined == y.IsQuarantined && x.WebhookDisposition == y.WebhookDisposition;

    static bool SameRecovery(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        SameRecoveryCursor(x, y) && SameRetryBudget(x, y);

    static bool SameRecoveryCursor(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        x.RecoveryCursor == y.RecoveryCursor && x.RecoveryOwner == y.RecoveryOwner && x.Hold == y.Hold && x.RetryStart == y.RetryStart;

    static bool SameRetryBudget(Concepts.Observation.FailedPartition x, Concepts.Observation.FailedPartition y) =>
        x.WebhookRecoveryId == y.WebhookRecoveryId && Equals(x.ReplayEpoch, y.ReplayEpoch) && x.ReplayUpTo == y.ReplayUpTo && x.AttemptsBeforeBudgetReset == y.AttemptsBeforeBudgetReset && x.Deferral == y.Deferral;

    static bool AttemptsEqual(
        IEnumerable<Concepts.Observation.FailedPartitionAttempt> left,
        IEnumerable<Concepts.Observation.FailedPartitionAttempt> right) =>
        left.Zip(right, (leftAttempt, rightAttempt) =>
            leftAttempt.Occurred == rightAttempt.Occurred &&
            leftAttempt.SequenceNumber == rightAttempt.SequenceNumber &&
            leftAttempt.Kind == rightAttempt.Kind &&
            leftAttempt.Messages.SequenceEqual(rightAttempt.Messages, StringComparer.Ordinal) &&
            string.Equals(leftAttempt.StackTrace, rightAttempt.StackTrace, StringComparison.Ordinal))
            .All(_ => _) &&
        left.Count() == right.Count();
}
