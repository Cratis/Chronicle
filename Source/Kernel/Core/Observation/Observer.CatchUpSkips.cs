// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    CatchUpSkipRound? _catchUpSkipRound;
    JobId? _lastSettledIncompleteCatchUp;

    enum PartitionCatchUpStart
    {
        Deferred = 0,
        OwnedByReplay = 1,
        Started = 2,
        Failed = 3,
    }

    /// <summary>
    /// Forgets skipped events when the observer is taken out of use or the events will be read from the beginning.
    /// </summary>
    internal void ClearCatchUpSkips() => _catchUpSkipRound = null;

    static EventSequenceNumber FirstUnsettledEvent(CatchUpSkipRound round, CatchUpSkip skip) => skip.Reach?.Next() ?? skip.Start ?? round.From;

    /// <summary>Checks whether the concluding job carries individual exclusions to settle.</summary>
    /// <param name="job">The stored job, if read.</param>
    /// <returns>Whether an exclusion list is present and usable.</returns>
    static bool HasSavedCatchUpExclusions(JobStateWithLastHandledEvent? job) =>
        job is { IncompletePartitionsOverflowed: false, IncompletePartitions.Count: > 0 };

    CatchUpSkipRound BeginRecordingCatchUpSkips(EventSequenceNumber from)
    {
        var round = new CatchUpSkipRound(from);
        _catchUpSkipRound = round;
        foreach (var failure in Failures.Partitions)
        {
            round.Skips.TryAdd(failure.Partition, default);
        }

        return round;
    }

    Task AbandonCatchUpSkipRound(CatchUpSkipRound? round) => FinishCatchUpSkips(round);

    bool HasCatchUpSkip(Key partition) => _catchUpSkipRound?.Skips.GetValueOrDefault(partition).HandedOut == true;

    HashSet<Key> CatchUpCoverageExclusions() => _catchUpSkipRound is { } round
        ? [.. round.Skips.Where(_ => _.Value.HandedOut).Select(_ => _.Key), .. round.ExcludedForOwnCatchUp]
        : [];

    /// <summary>
    /// Gets the partitions a catch-up over every partition leaves to their own replay.
    /// </summary>
    /// <returns>The partitions, or none when no round is there to settle what the walk leaves out.</returns>
    /// <remarks>
    /// The replay goes on from its own position when it ends. Only the round knows about events the walk passes after that,
    /// so without one the walk has to read the partition itself.
    /// </remarks>
    IEnumerable<Key> ReplaysLeftOutOfCatchUp() =>
        _catchUpSkipRound is { Concluding: false } && !IsOwnedByObserverReplay() ? State.ReplayingPartitions : [];

    /// <summary>
    /// Gets the partitions already owed by the current catch-up, including retries that read past its start.
    /// </summary>
    /// <returns>Keys the catch-up must leave to its own settlement.</returns>
    IEnumerable<Key> PartitionsOwedByCatchUp() =>
        _catchUpSkipRound is { Concluding: false } round && !IsOwnedByObserverReplay() && State.RunningState != ObserverRunningState.Replaying
            ? round.Skips.Where(_ => _.Value.HandedOut || _.Value.Reach is not null).Select(_ => _.Key)
            : [];

    /// <summary>
    /// Remembers the partitions handed out to be left out while catch-up is preparing or running.
    /// </summary>
    /// <param name="excluded">The partitions the round will leave out.</param>
    void RecordCatchUpSkips(IEnumerable<Key> excluded)
    {
        if (_catchUpSkipRound is not { Concluding: false } round) return;
        foreach (var partition in excluded)
        {
            var skip = round.Skips.GetValueOrDefault(partition);
            round.Skips[partition] = skip with { HandedOut = true };
            round.ExcludedForOwnCatchUp.Remove(partition);
        }
    }

    /// <summary>
    /// Remembers exclusions for which a partition catch-up, not this round, owns the unread events.
    /// </summary>
    /// <param name="partitions">The partitions with unsettled catch-ups.</param>
    void RecordOwnCatchUpExclusions(IEnumerable<Key> partitions)
    {
        if (_catchUpSkipRound is not { Concluding: false } round) return;
        round.ExcludedForOwnCatchUp.UnionWith(partitions.Where(partition => !HasCatchUpSkip(partition)));
    }

    void RememberCatchUpSkipOwner(Key partition)
    {
        if (_catchUpSkipRound is { Concluding: false } round) round.Skips.TryAdd(partition, default);
    }

    /// <summary>Reads the job state only when there is no in-memory round.</summary>
    /// <param name="jobId">The job registering its scope.</param>
    /// <returns>The stored job, if it is needed and exists.</returns>
    Task<JobStateWithLastHandledEvent?> ReadCatchUpJobForSkipRound(JobId jobId) =>
        _catchUpSkipRound is null && jobId != JobId.NotSet ? TryReadCatchUpExclusions(jobId) : Task.FromResult<JobStateWithLastHandledEvent?>(null);

    async Task<JobStateWithLastHandledEvent?> TryReadCatchUpExclusions(JobId jobId)
    {
        try
        {
            return await ReadConcludingCatchUpJob(jobId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException && ObservationOnlyFailures.CanBeContained(exception))
        {
            // Registration knows its scope without this list, and a complete conclusion only gets here when its in-memory round has the exclusions.
            logger.CatchUpExclusionsCouldNotBeRead(jobId, _observerKey, exception);
            return null;
        }
    }

    /// <summary>Seeds a new round from the saved exclusions, including keys that have not recovered yet.</summary>
    /// <param name="job">The stored job.</param>
    void RestoreCatchUpSkipRound(JobStateWithLastHandledEvent? job)
    {
        if (_catchUpSkipRound is not null || job is not { Request: CatchUpObserverRequest request, IncompletePartitions: { } excluded }) return;
        BeginRecordingCatchUpSkips(request.FromEventSequenceNumber);
        RecordCatchUpSkips(excluded.Select(_ => _.Partition));
    }

    /// <summary>Merges saved keys into the concluding round without taking work owned by another job.</summary>
    /// <param name="jobId">The concluding job.</param>
    /// <param name="job">The stored state, if read.</param>
    /// <returns>The round with merged keys, or null if there was no list to merge.</returns>
    CatchUpSkipRound? MergeSavedCatchUpExclusions(JobId jobId, JobStateWithLastHandledEvent? job)
    {
        if (job is not { IncompletePartitionsOverflowed: false, IncompletePartitions: { Count: > 0 } incomplete }) return null;
        var from = (job.Request as CatchUpObserverRequest)?.FromEventSequenceNumber ?? incomplete.Min(partition => partition.StartEventSequenceNumber)!;
        return AddIncompleteCatchUpPartitions(jobId, from, incomplete);
    }

    CatchUpSkipRound? AddIncompleteCatchUpPartitions(JobId job, EventSequenceNumber from, IList<IncompletePartition> partitions)
    {
        if (_lastSettledIncompleteCatchUp == job) return _catchUpSkipRound;
        var round = _catchUpSkipRound ??= new(from);
        if (round.IncompleteJob == job) return round;
        round.IncompleteJob = job;
        foreach (var partition in partitions)
        {
            var key = partition.Partition;
            if (round.ExcludedForOwnCatchUp.Contains(key) || CatchUpSkipHasOwner(key, releasedOwnClaim: false) || _shadowClaims.ClaimFor(key) is not null) continue;
            var alreadyInRound = round.Skips.TryGetValue(key, out var skip);
            var handled = partition.LastHandledEventSequenceNumber;
            var reach = handled.IsActualValue && (skip.Reach is null || handled > skip.Reach) ? handled : skip.Reach;
            var start = alreadyInRound && skip.HandedOut ? skip.Start ?? round.From : partition.StartEventSequenceNumber;
            round.Skips[key] = new(reach, HandedOut: true, start.IsActualValue ? start : null);
        }

        return round;
    }

    void RecordCatchUpSkipReach(Key partition, EventSequenceNumber reach)
    {
        if (reach.IsActualValue && _catchUpSkipRound is { } round &&
            round.Skips.TryGetValue(partition, out var skip) && (skip.Reach is null || reach > skip.Reach))
        {
            round.Skips[partition] = skip with { Reach = reach };
        }
    }

    async Task FinishCatchUpSkips(CatchUpSkipRound? round, EventSequenceNumber? through = null)
    {
        if (round is null || !ReferenceEquals(round, _catchUpSkipRound)) return;

        var settlement = round.Settlement ??= SettleCatchUpSkips(round, through);
        try
        {
            await settlement;
        }
        finally
        {
            // A failed or interrupted settlement leaves its remaining keys for the next conclusion attempt.
            if (ReferenceEquals(round.Settlement, settlement)) round.Settlement = null;
        }
    }

    async Task SettleCatchUpSkips(CatchUpSkipRound round, EventSequenceNumber? through)
    {
        round.Concluding = true;
        var remainingStarts = round.Skips.Count == 0 ? 0 : (await configurationProvider.GetFor(_observerKeyText)).MaxConcurrentPartitions;
        bool TakeStartSlot() => remainingStarts-- > 0;
        foreach (var partition in round.Skips.Keys.ToArray())
        {
            if (!CanSettleCatchUpSkips() || !ReferenceEquals(round, _catchUpSkipRound)) return;
            await SettleCatchUpSkip(round, partition, through, TakeStartSlot);
            if (!CanSettleCatchUpSkips()) return;
            round.Skips.Remove(partition);
        }

        if (ReferenceEquals(round, _catchUpSkipRound))
        {
            if (round.IncompleteJob is { } job) _lastSettledIncompleteCatchUp = job;
            ClearCatchUpSkips();
        }
    }

    EventSequenceNumber PendingCatchUpSkip(CatchUpSkipRound round, Key partition, EventSequenceNumber? through, bool releasedOwnClaim = false)
    {
        if (!CanSettleCatchUpSkips() || !ReferenceEquals(round, _catchUpSkipRound) ||
            !round.Skips.TryGetValue(partition, out var skip) || !skip.HandedOut || CatchUpSkipHasOwner(partition, releasedOwnClaim))
        {
            return EventSequenceNumber.Unavailable;
        }

        var from = FirstUnsettledEvent(round, skip);

        return IsPassedByObserver(from, through) ? from : EventSequenceNumber.Unavailable;
    }

    /// <summary>
    /// Checks whether nothing but a settlement will read a position of a skipped partition.
    /// </summary>
    /// <param name="position">The position to check.</param>
    /// <param name="through">The furthest event the round read, if it concluded with one.</param>
    /// <returns>True if the round read past the position, or if other work moved the observer past it.</returns>
    /// <remarks>
    /// A round that ends at a fixed event can conclude behind a cursor that live delivery of other partitions has moved on, and
    /// an abandoned round does not move the cursor at all.
    /// </remarks>
    bool IsPassedByObserver(EventSequenceNumber position, EventSequenceNumber? through) =>
        (through is { IsActualValue: true } end && position <= end) ||
        (State.NextEventSequenceNumber.IsActualValue && position < State.NextEventSequenceNumber);

    async Task SettleCatchUpSkip(CatchUpSkipRound round, Key partition, EventSequenceNumber? through, Func<bool> takeStartSlot)
    {
        while (PendingCatchUpSkip(round, partition, through) is { IsActualValue: true } from)
        {
            string[] messages;
            var stackTrace = string.Empty;
            var starting = false;
            var waitingForClient = false;
            var claimed = false;
            ulong? ownershipEpoch = null;
            try
            {
                var next = await NextEventForPartitionCatchUp(partition, from);
                if (PendingCatchUpSkip(round, partition, through) != from) continue;
                if (next.TryGetResult(out var first))
                {
                    if (!first.IsActualValue || !IsPassedByObserver(first, through)) return;
                    if (!takeStartSlot())
                    {
                        waitingForClient = true;
                        messages = [];
                    }
                    else
                    {
                        starting = true;
                        var result = await TryStartCatchupJob(partition, from, epoch =>
                        {
                            claimed = true;
                            ownershipEpoch = epoch;
                        });
                        if (result is PartitionCatchUpStart.Started or PartitionCatchUpStart.OwnedByReplay) return;

                        // Both refusal and deferral are rechecked for an owner below. Deferral alone is not
                        // evidence that a job was refused, or that the client is missing.
                        waitingForClient = IsWithoutClient;
                        messages = result == PartitionCatchUpStart.Deferred
                            ? ["Catch-up could not start yet for a partition skipped by the catch-up walk"]
                            : ["Could not start catch-up for a partition skipped by the catch-up walk"];
                    }
                }
                else
                {
                    if (next.TryGetError(out var error) && error == GetSequenceNumberError.NotFound) return;
                    messages = ["Could not look up events for a partition skipped by the catch-up walk"];
                }
            }
            catch (Exception exception)
            {
                waitingForClient = starting && IsWithoutClient;
                messages = [exception.Message];
                stackTrace = exception.StackTrace ?? string.Empty;
            }

            if (!CanSettleCatchUpSkips() || !ReferenceEquals(round, _catchUpSkipRound)) return;
            if (starting)
            {
                if (Failures.IsFailed(partition) || IsPartitionReplaying(partition)) return;
                if (claimed && !TryReleaseSkipCatchUp(partition, ownershipEpoch)) return;
            }

            if (PendingCatchUpSkip(round, partition, through, releasedOwnClaim: claimed) != from) continue;
            if (waitingForClient)
            {
                await DeferSkippedPartition(round, partition, from, through, claimed ? ownershipEpoch : null, claimed);
                return;
            }

            // Use the same guarded failure-write path as missed-delivery repair.
            await RecordPartitionFailure(partition, from, messages, stackTrace, FailureKind.Unknown, null, null, default, settlesCatchUpSkip: true);

            // A replay can call back through its subscriber. Its start must not hold the conclusion open.
            if (_pendingPartitionReplays.ContainsKey(partition))
            {
                this.ScheduleInSeparateTurn(() => DrainCatchUpPartitionReplay(partition, from));
            }

            return;
        }
    }

    /// <summary>
    /// Releases the hold and claim a settlement took for a catch-up that did not start.
    /// </summary>
    /// <param name="partition">The skipped partition.</param>
    /// <param name="epoch">The epoch of the claim the settlement took.</param>
    /// <returns>False if a newer catch-up claims the partition, which then keeps both.</returns>
    bool TryReleaseSkipCatchUp(Key partition, ulong? epoch)
    {
        // The ledger has a newer claim before the write that saves it, so the state alone can not tell.
        if (IsHeldByNewerClaim(partition, epoch) ||
            (_shadowClaims.ClaimFor(partition) is { Holder: ClaimHolderKind.PartitionCatchUp } current && current.Epoch.Value > epoch))
        {
            return false;
        }

        ShadowHandOverPartition(partition, ClaimHolderKind.PartitionCatchUp);

        // A failed write leaves the claim in the state too, where a retried conclusion would take it for an owner.
        State = State with
        {
            PartitionClaims = State.PartitionClaims?.Where(_ => _.Partition != partition || _.Holder != ClaimHolderKind.PartitionCatchUp).ToArray()
        };
        ReleaseCatchUpHold(partition);
        return true;
    }

    async Task DeferSkippedPartition(
        CatchUpSkipRound round,
        Key partition,
        EventSequenceNumber from,
        EventSequenceNumber? through,
        ulong? releasedEpoch,
        bool releasedOwnClaim)
    {
        var config = await GetRetryConfiguration();
        var now = DateTimeOffset.UtcNow;
        var delay = TimeSpan.FromSeconds(Math.Max(config.MaximumBackoffDelay, _minimumRetryReminderPeriod.TotalSeconds));
        await RecordPartitionDeferral(
            partition,
            new(Guid.NewGuid(), PartitionDeferralReason.WaitingForClient, now, now + delay, ResumeFrom: from),
            null,
            null,
            default,
            false,
            pendingCatchUpSkip: () => IsHeldByNewerClaim(partition, releasedEpoch)
                ? EventSequenceNumber.Unavailable
                : PendingCatchUpSkip(round, partition, through, releasedOwnClaim));
    }

    /// <summary>
    /// Remembers what is held of a partition's failure before a settlement changes it.
    /// </summary>
    /// <param name="partition">The skipped partition.</param>
    /// <returns>Puts the failure back as it was, or removes one the settlement added.</returns>
    Action RememberFailureBeforeSettlement(Key partition)
    {
        var count = State.FailedPartitionCount;
        if (!Failures.TryGet(partition, out var failure))
        {
            return () =>
            {
                if (Failures.TryGet(partition, out var added)) _pendingRetryReminders.Remove(added.Id);
                Failures.Remove(partition);
                State = State with { FailedPartitionCount = count };
                ChangeAlertState();
            };
        }

        var attempts = failure.Attempts.ToArray();
        var attemptsBeforeBudgetReset = failure.AttemptsBeforeBudgetReset;
        var retryStart = failure.RetryStart;
        var recoveryCursor = failure.RecoveryCursor;
        var deferral = failure.Deferral;
        var isQuarantined = failure.IsQuarantined;
        var webhookDisposition = failure.WebhookDisposition;
        var webhookRecoveryId = failure.WebhookRecoveryId;
        return () =>
        {
            failure.Attempts = attempts;
            failure.AttemptsBeforeBudgetReset = attemptsBeforeBudgetReset;
            failure.RetryStart = retryStart;
            failure.RecoveryCursor = recoveryCursor;
            failure.Deferral = deferral;
            failure.IsQuarantined = isQuarantined;
            failure.WebhookDisposition = webhookDisposition;
            failure.WebhookRecoveryId = webhookRecoveryId;
            ChangeAlertState();
        };
    }

    void ThrowIfSkippedPartitionRecoveryWasNotStored(Key partition, bool stored)
    {
        // An observer that lost its definition stops the conclusion itself; the new owner reads the events.
        if (!stored && CanSettleCatchUpSkips()) throw new SkippedPartitionRecoveryNotStored(partition, _observerKey);
    }

    bool CanSettleCatchUpSkips() => IsObserverLive() && KeyOwnsDefinition && !_isFastForwarding && !IsOwnedByObserverReplay();

    bool CatchUpSkipHasOwner(Key partition, bool releasedOwnClaim) =>
        Failures.IsFailed(partition) || State.CatchingUpPartitions.Contains(partition) || (!releasedOwnClaim && HasPartitionCatchUpClaim(partition)) ||
        IsOwnedByObserverReplay() || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    readonly record struct CatchUpSkip(EventSequenceNumber? Reach, bool HandedOut, EventSequenceNumber? Start = null);

    sealed class CatchUpSkipRound(EventSequenceNumber from)
    {
        public EventSequenceNumber From { get; } = from;

        public Dictionary<Key, CatchUpSkip> Skips { get; } = [];

        /// <summary>Gets keys left solely to their own catch-up by this activation.</summary>
        public HashSet<Key> ExcludedForOwnCatchUp { get; } = [];

        /// <summary>Gets a value indicating whether the walk left out any partition.</summary>
        public bool HasExclusions => ExcludedForOwnCatchUp.Count > 0 || Skips.Values.Any(_ => _.HandedOut);

        public JobId? IncompleteJob { get; set; }

        public bool Concluding { get; set; }

        public Task? Settlement { get; set; }
    }
}
