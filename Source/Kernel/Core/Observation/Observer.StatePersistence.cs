// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.Storage;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly ObserverContinuationLifetime _continuationLifetime = new();
    bool _snapshotWriteRejected;

    bool HasWritableSnapshot => _observerExists && !_snapshotWriteRejected;

    /// <inheritdoc/>
    protected override Task WriteStateAsync() => WriteStateAsync(ObserverStateWriteCause.Other);

    static bool SnapshotWriteRejected(Exception error) =>
        error is InconsistentStateException or ObserverStateSaveOutcomeUnknown ||
        error.InnerException is InconsistentStateException or ObserverStateSaveOutcomeUnknown;

    static void ObserveAbandonedWrite(Task write) =>
        _ = write.ContinueWith(static task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    async Task WriteSnapshotWithinBound(ObserverStateWriteCause cause)
    {
        var bound = ResponseTimeout();
        RefreshPageWriteLimit();
        var page = _settlingPage;
        var next = page is null ? null : ObserverStateGrainStorageProvider.AsStored(State).NextEventSequenceNumber;
        var write = base.WriteStateAsync();

        // Compare exceptions because the write may complete after WaitAsync times out but before we resume.
        try
        {
            await write.WaitAsync(bound, _clock);
            if (page is not null && ReferenceEquals(_settlingPage, page) && next is { } stored)
            {
                var current = ObserverStateGrainStorageProvider.AsStored(State).NextEventSequenceNumber;
                page.LastStoredNext = stored < current ? stored : current;
            }
        }
        catch (TimeoutException timeout) when (!ReferenceEquals(timeout, write.Exception?.InnerException))
        {
            ObserveAbandonedWrite(write);
            logger.ObserverStateWriteStalled(cause, bound);
            throw new ObserverStateSaveOutcomeUnknown(_observerId, timeout);
        }
    }

    async Task WriteStateAsync(ObserverStateWriteCause cause)
    {
        var checkpoint = _continuationLifetime.Capture();
        if (!checkpoint.IsCurrent || CannotWriteState()) return;
        FirstObserverPosition? firstPosition = null;
        var savedCapturedPosition = false;
        await _stateWriteLock.WaitAsync();
        try
        {
            // Acquisition must establish release ownership before checking the captured lifetime.
            checkpoint.ThrowIfInvalidated();
            if (!CanContinueStateWrite()) return;
            PrepareStateWrite();
            var recordRemovals = _recordRemovals;
            var revision = _alertRevision;
            var ledgerVersion = _heldBackLedgerVersion;
            if (!await PersistStateWithOwnershipRecovery(checkpoint, WriteSnapshot)) return;
            _recordRemovalsPersisted = Math.Max(_recordRemovalsPersisted, recordRemovals);
            PublishSavedInitialPosition(firstPosition, savedCapturedPosition);
            await CompleteStateWrite(checkpoint, revision);
            _heldBackLedgerPersistedVersion = Math.Max(_heldBackLedgerPersistedVersion, ledgerVersion);
        }
        catch (Exception error) when (SnapshotWriteRejected(error))
        {
            // The caller may catch the failure. Seal before requesting deactivation so it cannot
            // publish another snapshot, even from a queued continuation or deactivation itself.
            _snapshotWriteRejected = true;
            DeactivateOnIdle();
            throw;
        }
        catch (ObserverContinuationInvalidated)
        {
            // Disposal discards this direct continuation, not the operation we have already joined.
        }
        finally
        {
            _stateWriteLock.Release();
        }

        Task WriteSnapshot() => ObserverStateWriteMetrics.Write(cause, () =>
        {
            // Sample for the actual attempt, not an earlier in-flight write or an ownership retry's first attempt.
            firstPosition = _pendingFirstPosition;
            savedCapturedPosition = firstPosition is not null && State.NextEventSequenceNumber == firstPosition.Position;
            return WriteSnapshotWithinBound(cause);
        });
    }

    bool CanContinueStateWrite() => !_removed && !CannotWriteState();

    void PrepareStateWrite()
    {
        // The activation's quarantine outranks a reloaded snapshot's running state.
        if (IsQuarantined)
        {
            State = State with { RunningState = ObserverRunningState.Quarantined };
            _runningStateChangedAt = _quarantineRunningStateChangedAt;
        }

        // OnEnter may return an earlier record after a job callback advanced source-owned metadata.
        var shadowClaims = ShadowClaimsSnapshot();
        State = State with
        {
            AlertLifecycleId = _alertLifecycleId,
            AlertRevision = _alertRevision,
            AlertDisposition = _alertDisposition,
            QuarantineEpisodeId = _quarantineEpisodeId,
            WebhookProbe = _webhookProbe,
            WebhookRetirement = _webhookRetirement,
            DeliveryFences = DeliveryFenceSnapshot(),
            HeldBackDeliveries = HeldBackSnapshot(),
            DurableSubscription = DurableSubscriptionToWrite(),
            PartitionClaims = shadowClaims.Claims,
            ObserverWideClaim = shadowClaims.Wide,
            OwnershipRevision = shadowClaims.Revision
        };
    }

    async Task<bool> PersistStateWithOwnershipRecovery(ObserverContinuationCheckpoint checkpoint, Func<Task> writeSnapshot)
    {
        try
        {
            await checkpoint.Await(writeSnapshot);
        }
        catch (ObserverKeyDoesNotMatchDefinition) when (checkpoint.IsCurrent)
        {
            if (await checkpoint.Await(RelinquishOwnershipIfMoved)) return false;
            if (!CanContinueStateWrite()) return false;
            await checkpoint.Await(() => ObserverStateStorage.ClaimOwnership(_observerId, _observerKey.EventSequenceId));
            if (!CanContinueStateWrite()) return false;
            return await RetryStateWrite(checkpoint, writeSnapshot);
        }
        return CanContinueStateWrite();
    }

    async Task<bool> RetryStateWrite(ObserverContinuationCheckpoint checkpoint, Func<Task> writeSnapshot)
    {
        try
        {
            await checkpoint.Await(writeSnapshot);
        }
        catch (ObserverKeyDoesNotMatchDefinition) when (checkpoint.IsCurrent)
        {
            if (await checkpoint.Await(RelinquishOwnershipIfMoved)) return false;
            throw;
        }
        return CanContinueStateWrite();
    }

    async Task CompleteStateWrite(ObserverContinuationCheckpoint checkpoint, long revision)
    {
        if (_runningStateChangedAtPending) await PersistRunningStateChangedAt(checkpoint);
        checkpoint.ThrowIfInvalidated();
        if (!CanContinueStateWrite()) return;
        RecordPersistedState(revision);
        ShareBindingWithSupervisor();
    }

    void RecordPersistedState(long revision)
    {
        _persistedStateWrites++;
        _forgottenDurableSubscriptionIsPending = false;
        PublishRunningStateGauge();
        if (revision == _alertRevision) _alertStateNeedsPersistence = false;
        _debouncedProgressWrites = 0;
    }
}
