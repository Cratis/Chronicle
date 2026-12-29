// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Moves parked futures back to pending.
/// </content>
public partial class ProjectionFutures
{
    const int MaxReadmitBatchesPerCall = 10;

    int _readmitPosition;

    /// <inheritdoc/>
    public async Task<ReadmitResult> Readmit(IEnumerable<ProjectionFutureId> futureIds, EventSequenceId current)
    {
        var requested = futureIds.Distinct().ToArray();
        var readmission = await StartReadmission(int.MaxValue, current);
        if (Persisted is { } persisted && !readmission.IsFull)
        {
            using var scope = _logger.BeginParkingScope(MetricsKey);
            foreach (var parked in await persisted.GetParkedByIds(MetricsKey.ProjectionId, requested))
            {
                if (readmission.IsFull)
                {
                    break;
                }

                await Check(parked, readmission);
            }

            await MoveToPending(readmission, ReadmitSource.Operator);
        }

        var result = await CompleteReadmission(readmission);

        // The caller asked for these futures, so those the call did not reach count as well.
        return result with { Skipped = requested.Length - readmission.Readmitted };
    }

    /// <inheritdoc/>
    public async Task<ReadmitResult> ReadmitNext(int max, ReadmitSource source, EventSequenceId current)
    {
        var readmission = await StartReadmission(max, current);
        if (Persisted is not null && !readmission.IsFull)
        {
            using var scope = _logger.BeginParkingScope(MetricsKey);
            await ReadmitPages(readmission, source);
        }

        return await CompleteReadmission(readmission);
    }

    /// <summary>Checks whether the content of a parked future was removed. A waiting child always has a parent key until then.</summary>
    /// <param name="future">The parked future to check.</param>
    /// <returns>True when the content was removed; otherwise false.</returns>
    static bool IsStripped(ProjectionFuture future) =>
        !future.Event.Context.EventSourceId.IsSpecified && future.CanonicalParentKey is null && future.ParentKey.Value is null;

    async Task<Readmission> StartReadmission(int max, EventSequenceId current)
    {
        EnsureIndexes();
        await RefreshParkedCount();
        var room = IsParkingActive ? _options.PendingCap - State.Futures.Count : int.MaxValue;
        return new(current, Math.Min(Math.Min(max, _options.ReadmitBatchSize), room), _options.ReadmitBatchSize, new(_clock));
    }

    async Task<ReadmitResult> CompleteReadmission(Readmission readmission)
    {
        if (readmission.IsUncertain)
        {
            await TryReconcileFutures();
        }

        return new(readmission.Readmitted, readmission.Skipped, _parkedCount);
    }

    async Task ReadmitPages(Readmission readmission, ReadmitSource source)
    {
        // Every parked future is visited at most once, starting after those an earlier call left parked, so they cannot hold up the rest.
        // The number visited is limited as well, because the grain answers nothing else while it reads them.
        var unvisited = (int)Math.Min(_parkedCount, (long)_options.ReadmitBatchSize * MaxReadmitBatchesPerCall);
        var position = _readmitPosition < _parkedCount ? _readmitPosition : 0;
        int? firstPostponed = null;
        while (unvisited > 0 && !readmission.IsFull)
        {
            var page = (await Persisted!.GetParked(MetricsKey.ProjectionId, position, Math.Min(_options.ReadmitBatchSize, unvisited))).ToArray();
            if (page.Length == 0)
            {
                if (position == 0)
                {
                    break;
                }

                position = 0;
                continue;
            }

            foreach (var parked in page)
            {
                if (readmission.IsFull)
                {
                    break;
                }

                unvisited--;
                var check = await Check(parked, readmission);
                if (check == ReadmissionCheck.Postponed)
                {
                    firstPostponed ??= position;
                }

                // Futures that leave the parked ones move the later ones forward.
                if (check is ReadmissionCheck.Postponed or ReadmissionCheck.Stays)
                {
                    position++;
                }
            }

            await MoveToPending(readmission, source);
        }

        _readmitPosition = firstPostponed ?? position;
    }

    async Task<ReadmissionCheck> Check(ParkedProjectionFuture parked, Readmission readmission)
    {
        var future = parked.Future;
        if (_byId.ContainsKey(future.Id))
        {
            // A stale pending index entry for this parked row is not a second, durable copy.
            await ReconcileFutures();
        }

        if (parked.Reason != ParkReason.SubjectErased && HasPendingCopy(future))
        {
            await RemoveParked(future.Id);
            readmission.Skipped++;
            return ReadmissionCheck.Removed;
        }

        // Without content there is nothing to examine, and it must not use up the examinations of the others.
        if (!future.IsReference && parked.Reason != ParkReason.SubjectErased && !IsStripped(future))
        {
            if (!readmission.TryTakeExamination())
            {
                return ReadmissionCheck.Postponed;
            }

            // Content is never made pending again: it is replaced by a reference, removed, or stays parked.
            var (reference, isRemoved) = await ReplaceContent(future, readmission);
            if (isRemoved)
            {
                readmission.Skipped++;
                return ReadmissionCheck.Removed;
            }

            future = reference ?? future;
        }

        if (!future.IsReference || future.EventSequenceId != readmission.Current)
        {
            readmission.Skipped++;
            return ReadmissionCheck.Stays;
        }

        readmission.Admitted.Add(future);
        return ReadmissionCheck.Admitted;
    }

    bool HasPendingCopy(ProjectionFuture parked)
    {
        var context = parked.Event.Context;
        var identity = new ParkedFutureReference(parked.Id, context.EventType, parked.EventSequenceId, parked.IsReference, context.EventSourceId);

        // Readmission does not know the projection's generation delivery mode. Different pinned generations can both be pending.
        return _bySequenceNumber.TryGetValue(context.SequenceNumber, out var pending) &&
            pending.Exists(future => future.Event.Context.EventType == context.EventType && IsParkedEvent(identity, future));
    }

    async Task<(ProjectionFuture? Reference, bool IsRemoved)> ReplaceContent(ProjectionFuture future, Readmission readmission)
    {
        var sequenceNumber = future.Event.Context.SequenceNumber;
        InlineFutureExamination? examination;
        try
        {
            examination = await Examine(future, readmission.Current, readmission.Examinations);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _logger.FailedExaminingFuture(future.Id, sequenceNumber, exception.GetType().Name);
            return (null, false);
        }

        var persisted = Persisted!;
        var projectionId = MetricsKey.ProjectionId;
        try
        {
            switch (examination?.Outcome)
            {
                case InlineFutureOutcome.Redacted:
                    await persisted.Remove(projectionId, future.Id);
                    _parkedCount--;
                    _logger.RemovedRedactedFuture(future.Id, sequenceNumber);
                    return (null, true);

                case InlineFutureOutcome.Erased or InlineFutureOutcome.PossiblyRedacted:
                    readmission.IsUncertain |= await persisted.StripAndPark(projectionId, future.Id, examination.Reason!, _clock.GetUtcNow()) == 0;
                    return (null, false);

                case InlineFutureOutcome.Verified when ProjectionFutureReferenceFloor.IsReached(ServiceProvider.GetService<IClusterReleases>()):
                    if (await persisted.ConvertToReference(projectionId, examination.Reference!) > 0)
                    {
                        return (examination.Reference, false);
                    }

                    readmission.IsUncertain = true;
                    return (null, false);

                default:
                    readmission.IsUncertain |= examination is null;
                    return (null, false);
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _logger.FailedWritingParkingState(future.Id, sequenceNumber, exception.GetType().Name);
            readmission.IsUncertain = true;
            readmission.Examinations.Stop();
            return (null, false);
        }
    }

    async Task MoveToPending(Readmission readmission, ReadmitSource source)
    {
        var admitted = readmission.Admitted;
        if (admitted.Count == 0)
        {
            return;
        }

        var key = MetricsKey;
        var at = _clock.GetUtcNow();
        int affected;
        try
        {
            affected = await Persisted!.Readmit(key.ProjectionId, admitted.Select(future => future.Id).ToArray(), at);
        }
        catch
        {
            await TryReconcileFutures();
            throw;
        }

        EnsureIndexes();
        if (affected == admitted.Count)
        {
            foreach (var future in admitted.Where(future => !_byId.ContainsKey(future.Id)))
            {
                var pending = WithKeyContext(future with { Created = at }, key);
                State.Futures.Add(pending);
                Index(pending);
            }

            _parkedCount -= affected;
            _version++;
        }
        else
        {
            await TryReconcileFutures();
        }

        foreach (var future in admitted.Where(future => _byId.ContainsKey(future.Id)))
        {
            _logger.ReadmittedFuture(future.Id, future.Event.Context.SequenceNumber, source);
        }

        readmission.Complete(affected);
    }
}
