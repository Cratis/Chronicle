// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Records on a failed partition of a reducer that a replay of it was started.
/// </content>
/// <remarks>
/// A replay that can not rebuild the read model folds onto the stored one. A late report from an older replay that did
/// rebuild it must then not clear the failure. The mark makes the failure newer than every replay started before it, and it
/// is stored before the job is started, so it is there however that job ends (#7227).
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// The text of the attempt that records the start of a replay. It is stored with the failure and is what identifies the attempt, so it must never change.
    /// </summary>
    internal const string ReplayStartedReason = "A replay of this partition was started. Until a replay has rebuilt the read model, it can be wrong. If this failure remains when the replay has ended, replay the whole observer.";

    static bool IsReplayStartMark(FailedPartitionAttempt attempt) => attempt.Messages.SequenceEqual([ReplayStartedReason]);

    /// <summary>
    /// Gets the time a replay must be newer than to clear a failure.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <param name="isTrackedReplay">Whether the reporting job is the replay that was started last.</param>
    /// <returns>When the last attempt that counts for the replay occurred.</returns>
    /// <remarks>
    /// The mark a replay left itself is not held against it: the job's creation time can come from a silo with a slower clock.
    /// </remarks>
    static DateTimeOffset FailedBeforeReplay(FailedPartition failure, bool isTrackedReplay) =>
        isTrackedReplay && IsReplayStartMark(failure.LastAttempt)
            ? (failure.Attempts.LastOrDefault(_ => !IsReplayStartMark(_)) ?? failure.LastAttempt).Occurred
            : failure.LastAttempt.Occurred;

    /// <summary>
    /// Stores that a replay of a partition is about to start, when a late report from an older replay could clear its failure.
    /// </summary>
    /// <param name="partition">The partition that will be replayed.</param>
    /// <returns>Awaitable task.</returns>
    async Task MarkReplayStart(Key partition)
    {
        if (Definition.Type != ObserverType.Reducer) return;

        await _alertMutationLock.WaitAsync();
        try
        {
            if (!Failures.TryGet(partition, out var failure) || !HasLostItsCatchUp(failure)) return;

            var attempts = failure.Attempts.ToArray();
            var attemptsBeforeBudgetReset = failure.AttemptsBeforeBudgetReset;
            var last = failure.LastAttempt;
            var mark = new FailedPartitionAttempt
            {
                Occurred = _clock.GetUtcNow(),
                SequenceNumber = last.SequenceNumber,
                Messages = [ReplayStartedReason],
                Kind = last.Kind,

                // A timeout is restored as a delivery hold, so the mark must name the same delivery and deadline.
                DeliveryFence = last.DeliveryFence
            };

            // Attempts in the current retry budget are never trimmed, so repeated replays must not pile up marks.
            if (IsReplayStartMark(last))
            {
                failure.Attempts = [.. attempts[..^1], mark];
            }
            else
            {
                failure.AddAttempt(mark);
            }

            try
            {
                await SaveFailedPartition(partition);
            }
            catch
            {
                failure.Attempts = attempts;
                failure.AttemptsBeforeBudgetReset = attemptsBeforeBudgetReset;
                throw;
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }
}
