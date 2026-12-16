// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Checks current running state and start and OOM history without treating a healthy replacement as recovery.</summary>
internal static class RecoveryLifecycle
{
    /// <summary>Returns a failure verdict, or null when both kernels match the expected transitions.</summary>
    /// <param name="before">The baseline evidence.</param>
    /// <param name="after">The current evidence.</param>
    /// <param name="expectedFirst">Expected new starts of A.</param>
    /// <param name="expectedSecond">Expected new starts of B.</param>
    /// <returns>A failure if a kernel is stopped or the evidence does not prove the expected starts.</returns>
    internal static RecoveryResult? Verify(RecoverySnapshot before, RecoverySnapshot after, int expectedFirst, int expectedSecond)
    {
        var first = Check(before.First, after.First, expectedFirst);
        var second = Check(before.Second, after.Second, expectedSecond);
        if (first == RecoveryStatus.Violation || second == RecoveryStatus.Violation)
        {
            return new(RecoveryStatus.Violation, "An OOM kill or unexpected kernel restart was observed.");
        }
        if (after.First.Container is { Running: false } || after.Second.Container is { Running: false })
        {
            return new(RecoveryStatus.Violation, "A kernel was not running at the recovery fence.");
        }
        if (first == RecoveryStatus.Incomplete || second == RecoveryStatus.Incomplete)
        {
            return new(RecoveryStatus.Incomplete, "Kernel lifecycle evidence did not prove the expected transitions.");
        }
        return null;
    }

    static RecoveryStatus Check(KernelRecoveryEvidence before, KernelRecoveryEvidence after, int expectedStarts)
    {
        var startDelta = after.Starts - before.Starts;
        if (before.OomKills > 0 || after.OomKills > 0 || after.Container is { OOMKilled: true } || startDelta > expectedStarts)
        {
            return RecoveryStatus.Violation;
        }
        if (before.Container is not { } initial || after.Container is not { } current) return RecoveryStatus.Incomplete;
        if (UnexpectedStart(initial, current, expectedStarts)) return RecoveryStatus.Violation;
        return startDelta == expectedStarts && before.OomKills == 0 && after.OomKills == 0 && ConfirmsStart(initial, current, expectedStarts)
            ? RecoveryStatus.Recovered
            : RecoveryStatus.Incomplete;
    }

    static bool UnexpectedStart(KernelContainerEvidence before, KernelContainerEvidence after, int expectedStarts) =>
        after.RestartCount > before.RestartCount || (expectedStarts == 0 && after.StartedAt > before.StartedAt);

    static bool ConfirmsStart(KernelContainerEvidence before, KernelContainerEvidence after, int expectedStarts) =>
        after.RestartCount == before.RestartCount &&
        (expectedStarts == 0 ? after.StartedAt == before.StartedAt : after.StartedAt > before.StartedAt);
}
