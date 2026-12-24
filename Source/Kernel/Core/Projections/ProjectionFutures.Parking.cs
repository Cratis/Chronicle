// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Parks futures and keeps what the grain holds in line with storage.
/// </content>
public partial class ProjectionFutures
{
    /// <summary>The pending futures whose last examination failed. The others are tried before them.</summary>
    readonly HashSet<ProjectionFutureId> _failedExaminations = [];
    IEventStoreNamespaceStorage? _namespaceStorage;
    int _parkedCount;
    long? _capExaminationFailedAt;

    IProjectionFuturesStorage? Persisted => _namespaceStorage?.ProjectionFutures;

    bool IsParkingActive =>
        _options.ParkingEnabled && Persisted is not null && ProjectionFutureParkingFloor.IsReached(ServiceProvider.GetService<IClusterReleases>());

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        await base.OnActivateAsync(cancellationToken);
        var key = MetricsKey;
        _namespaceStorage = ServiceProvider?.GetService<IStorage>()?.GetEventStore(key.EventStore)?.GetNamespace(key.Namespace);
        await RefreshParkedCount();
        StartErasureCheck();
    }

    /// <inheritdoc/>
    public async Task<bool> ReportRetryFailed(ProjectionFutureId futureId, EventSequenceId current)
    {
        EnsureIndexes();
        return _byId.TryGetValue(futureId, out var future) &&
            _clock.GetUtcNow() - future.Created >= _options.ParkAge &&
            await ParkReported(future, ParkReason.RetryFailedAfterAge, current);
    }

    /// <inheritdoc/>
    public async Task<bool> ReportNotApplicable(ProjectionFutureId futureId, ParkReason reason, EventSequenceId current)
    {
        EnsureIndexes();
        return _byId.TryGetValue(futureId, out var future) && await ParkReported(future, reason, current);
    }

    /// <inheritdoc/>
    public async Task<int> EnforcePendingCap(EventSequenceId current)
    {
        var excess = Math.Min(State.Futures.Count - _options.PendingCap, _options.ReadmitBatchSize);
        if (excess <= 0 || !IsParkingActive)
        {
            return State.Futures.Count;
        }

        EnsureIndexes();
        var canExamine = _capExaminationFailedAt is not { } failedAt || _clock.GetElapsedTime(failedAt) >= _options.ReprobeInterval;
        var candidates = State.Futures
            .Where(future => future.IsReference || canExamine)
            .OrderBy(future => _failedExaminations.Contains(future.Id))
            .ThenBy(future => future.Created)
            .ThenBy(future => future.Event.Context.SequenceNumber.Value)
            .ToArray();

        using var scope = _logger.BeginParkingScope(MetricsKey);
        var examinations = new InlineFutureExaminations(_clock);
        var isUncertain = false;
        foreach (var future in candidates)
        {
            if (excess == 0)
            {
                break;
            }

            if (!future.IsReference && !examinations.CanContinue)
            {
                continue;
            }

            var outcome = await Park(future, ParkReason.PendingCapExceeded, current, examinations);
            if (outcome == ParkOutcome.Uncertain)
            {
                // The next write would most likely fail as well, and the grain answers nothing else while it waits for it.
                isUncertain = true;
                break;
            }

            if (outcome == ParkOutcome.Settled)
            {
                excess--;
            }
        }

        if (examinations.HasFailed)
        {
            _capExaminationFailedAt = _clock.GetTimestamp();
        }

        if (isUncertain)
        {
            await TryReconcileFutures();
        }

        return State.Futures.Count;
    }

    /// <inheritdoc/>
    public async Task<int> GetParkedCount()
    {
        await RefreshParkedCount();
        return _parkedCount;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureListing>> GetParked(int skip, int take)
    {
        if (Persisted is not { } persisted)
        {
            return [];
        }

        var parked = await persisted.GetParked(MetricsKey.ProjectionId, skip, take);
        return parked.Select(row => new ParkedFutureListing(
            row.Future.Id,
            row.Future.Event.Context.SequenceNumber,
            row.Future.Event.Context.EventType,
            row.Future.EventSequenceId,
            row.Reason,
            row.ParkedAt,
            row.Future.Created)).ToArray();
    }

    static bool IsParkedEvent(ParkedFutureReference parked, ProjectionFuture future)
    {
        if (!CanBeFromSameSequence((parked.EventSequenceId, parked.IsReference), (future.EventSequenceId, future.IsReference)))
        {
            return false;
        }

        // The same number in another sequence is another event, and only its type and event source can tell them apart when a sequence is not known.
        var isEitherSequenceUnknown = parked.EventSequenceId is null || future.EventSequenceId is null;
        var context = future.Event.Context;
        return !isEitherSequenceUnknown || (parked.EventType.Id == context.EventType.Id && parked.EventSourceId == context.EventSourceId);
    }

    async Task<bool> ParkReported(ProjectionFuture future, ParkReason reason, EventSequenceId current)
    {
        if (!IsParkingActive)
        {
            return false;
        }

        using var scope = _logger.BeginParkingScope(MetricsKey);
        if (await Park(future, reason, current, new(_clock)) == ParkOutcome.Uncertain)
        {
            await TryReconcileFutures();
        }

        return !_byId.ContainsKey(future.Id);
    }

    async Task<ParkOutcome> Park(ProjectionFuture future, ParkReason reason, EventSequenceId current, InlineFutureExaminations examinations)
    {
        InlineFutureExamination? examination = null;
        if (!future.IsReference)
        {
            try
            {
                examination = await Examine(future, current, examinations);
                _failedExaminations.Remove(future.Id);
            }
            catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
            {
                // Content that cannot be read again must never be lost to a read that failed or was cancelled.
                _failedExaminations.Add(future.Id);
                _logger.FailedExaminingFuture(future.Id, future.Event.Context.SequenceNumber, exception.GetType().Name);
                return ParkOutcome.Unchanged;
            }

            if (examination is null)
            {
                return ParkOutcome.Uncertain;
            }
        }

        try
        {
            return await WriteParked(future, examination, examination?.Reason ?? reason);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _logger.FailedWritingParkingState(future.Id, future.Event.Context.SequenceNumber, exception.GetType().Name);
            return ParkOutcome.Uncertain;
        }
    }

    async Task<ParkOutcome> WriteParked(ProjectionFuture future, InlineFutureExamination? examination, ParkReason reason)
    {
        var persisted = Persisted!;
        var projectionId = MetricsKey.ProjectionId;
        if (examination?.Outcome == InlineFutureOutcome.Redacted)
        {
            await persisted.Remove(projectionId, future.Id);
            DropPending(future);
            _logger.RemovedRedactedFuture(future.Id, future.Event.Context.SequenceNumber);
            return ParkOutcome.Settled;
        }

        // A stop after the conversion leaves a pending reference, which is resolved or parked like any other.
        if (examination?.Reference is { } reference && await persisted.ConvertToReference(projectionId, reference) == 0)
        {
            return ParkOutcome.Uncertain;
        }

        var at = _clock.GetUtcNow();
        var affected = examination?.Outcome == InlineFutureOutcome.Erased
            ? await persisted.StripAndPark(projectionId, future.Id, reason, at)
            : await persisted.Park(projectionId, future.Id, reason, at);
        if (affected == 0)
        {
            return ParkOutcome.Uncertain;
        }

        DropPending(future);
        _parkedCount++;
        _logger.ParkedFuture(future.Id, future.Event.Context.SequenceNumber, reason);
        return ParkOutcome.Settled;
    }

    Task<InlineFutureExamination?> Examine(ProjectionFuture future, EventSequenceId current, InlineFutureExaminations examinations) =>
        examinations.Run(() => CreateExaminer().Examine(future, current));

    InlineFutureExaminer CreateExaminer() =>
        new(_namespaceStorage!, ServiceProvider.GetRequiredService<IEncryptionKeyStorage>, MetricsKey);

    void DropPending(ProjectionFuture future)
    {
        State.Futures.Remove(future);
        Unindex(future);
        _version++;
    }

    async Task<bool> IsParkedDuplicate(ProjectionFuture future, bool pinned)
    {
        if (_parkedCount == 0 || Persisted is not { } persisted)
        {
            return false;
        }

        var context = future.Event.Context;
        var parked = await persisted.GetParkedIdsForEvent(MetricsKey.ProjectionId, context.SequenceNumber);
        return parked.Any(other =>
            !other.IsStripped &&
            (!pinned || (other.EventType.Id == context.EventType.Id && other.EventType.Generation == context.EventType.Generation)) &&
            IsParkedEvent(other, future));
    }

    async Task RemoveParked(ProjectionFutureId futureId)
    {
        if (Persisted is { } persisted)
        {
            await persisted.Remove(MetricsKey.ProjectionId, futureId);

            // The future can have been neither pending nor parked, so storage tells whether one left.
            var count = await persisted.CountParked(MetricsKey.ProjectionId);
            if (count < _parkedCount)
            {
                LeaveParked(_parkedCount - count);
            }
            else
            {
                HoldParkedCount(count);
            }
        }
    }

    /// <summary>
    /// Records that futures are no longer parked. The later ones move forward, so the erasure check moves back to not pass over any.
    /// </summary>
    /// <param name="count">The number of futures that left.</param>
    void LeaveParked(int count)
    {
        _parkedCount -= count;
        _erasureCheckPosition = Math.Max(0, _erasureCheckPosition - count);
    }

    async Task RefreshParkedCount() =>
        HoldParkedCount(Persisted is { } persisted ? await persisted.CountParked(MetricsKey.ProjectionId) : 0);

    void HoldParkedCount(int count)
    {
        if (count != _parkedCount)
        {
            // Something else changed the parked futures. Starting over at every refresh instead could keep the check from ever finishing.
            _erasureCheckPosition = 0;
        }

        _parkedCount = count;
    }

    async Task TryReconcileFutures()
    {
        var key = MetricsKey;
        try
        {
            var pending = await Persisted!.GetForProjection(key.ProjectionId);
            await RefreshParkedCount();
            _erasureCheckPosition = 0;
            State = new() { Futures = pending.Select(future => WithKeyContext(future, key)).ToList() };
            EnsureIndexes();
            _version++;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Storage decides what is pending. A new activation reads it before it answers anything.
            _logger.FailedReconcilingFutures(exception.GetType().Name);
            DeactivateOnIdle();
        }
    }
}
