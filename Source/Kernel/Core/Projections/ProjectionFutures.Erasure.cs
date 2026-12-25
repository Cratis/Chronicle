// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Removes parked content whose subject was erased after it was parked.
/// </content>
public partial class ProjectionFutures
{
    const int MaxFailedErasureAttempts = 3;

    static readonly TimeSpan _erasureCheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>The futures the sweep passed without an answer. Each is checked again until it has one.</summary>
    readonly Queue<ProjectionFutureId> _unansweredErasures = new();
    IGrainTimer? _erasureCheck;
    TimeSpan _erasureCheckPeriod;
    bool _isErasureSweepDone;
    ProjectionFutureId? _lastSweptFuture;
    ProjectionFutureId? _failedErasureFuture;
    int _failedErasureLookups;
    int _failedErasurePageReads;

    static bool HoldsContent(ParkedProjectionFuture parked) => !parked.Future.IsReference && parked.Reason != ParkReason.SubjectErased;

    void StartErasureCheck()
    {
        if (_parkedCount > 0)
        {
            RegisterErasureCheck(TimeSpan.Zero, _erasureCheckInterval);
        }
    }

    void RegisterErasureCheck(TimeSpan dueTime, TimeSpan period)
    {
        // One batch at a time, so an activation with many parked futures still answers its callers in between.
        _erasureCheckPeriod = period;
        _erasureCheck = this.RegisterGrainTimer(
            CheckErasures,
            new GrainTimerCreationOptions
            {
                DueTime = dueTime,
                Period = period,
                Interleave = false,
                KeepAlive = true
            });
    }

    void ContinueErasureCheckAfter(TimeSpan period)
    {
        if (_erasureCheckPeriod != period)
        {
            StopErasureCheck();
            RegisterErasureCheck(period, period);
        }
    }

    async Task CheckErasures()
    {
        using var scope = _logger.BeginParkingScope(MetricsKey);
        if (_isErasureSweepDone)
        {
            await CheckUnansweredErasures();
        }
        else
        {
            await SweepErasures();
        }
    }

    async Task SweepErasures()
    {
        if (await ReadParkedForErasure(persisted => persisted.GetParkedAfter(MetricsKey.ProjectionId, _lastSweptFuture, _options.ReadmitBatchSize)) is not { } page)
        {
            return;
        }

        var examinations = new InlineFutureExaminations(_clock);
        foreach (var parked in page)
        {
            var futureId = parked.Future.Id;
            if (HoldsContent(parked))
            {
                if (!examinations.CanContinue)
                {
                    ContinueErasureCheckAfter(_erasureCheckInterval);
                    return;
                }

                if (!await TryStripWhenErased(parked.Future, examinations))
                {
                    // One future that cannot be checked must not keep the content of the others.
                    if (HasNoErasureAttemptsLeft(futureId))
                    {
                        _unansweredErasures.Enqueue(futureId);
                        _lastSweptFuture = futureId;
                    }

                    ContinueErasureCheckAfter(_options.ReprobeInterval);
                    return;
                }
            }

            _lastSweptFuture = futureId;
        }

        if (page.Length < _options.ReadmitBatchSize)
        {
            _isErasureSweepDone = true;
            StopOrContinueWithUnansweredErasuresAfter(_options.ReprobeInterval);
            return;
        }

        ContinueErasureCheckAfter(_erasureCheckInterval);
    }

    async Task CheckUnansweredErasures()
    {
        var futureIds = _unansweredErasures.Take(_options.ReadmitBatchSize).ToArray();
        if (await ReadParkedForErasure(persisted => persisted.GetParkedByIds(MetricsKey.ProjectionId, futureIds)) is not { } page)
        {
            return;
        }

        var parkedById = page.ToDictionary(parked => parked.Future.Id);
        var examinations = new InlineFutureExaminations(_clock);
        foreach (var futureId in futureIds)
        {
            // A future that is no longer parked, or no longer holds content, has nothing left to check.
            if (parkedById.TryGetValue(futureId, out var parked) && HoldsContent(parked))
            {
                if (!examinations.CanContinue)
                {
                    break;
                }

                if (!await TryStripWhenErased(parked.Future, examinations))
                {
                    // The others are checked before this one is checked again, so it cannot hold them up.
                    _unansweredErasures.Enqueue(_unansweredErasures.Dequeue());
                    ContinueErasureCheckAfter(_options.ReprobeInterval);
                    return;
                }
            }

            _unansweredErasures.Dequeue();
        }

        StopOrContinueWithUnansweredErasuresAfter(_erasureCheckInterval);
    }

    void StopOrContinueWithUnansweredErasuresAfter(TimeSpan period)
    {
        if (_unansweredErasures.Count == 0)
        {
            StopErasureCheck();
            return;
        }

        ContinueErasureCheckAfter(period);
    }

    async Task<ParkedProjectionFuture[]?> ReadParkedForErasure(Func<IProjectionFuturesStorage, Task<IEnumerable<ParkedProjectionFuture>>> read)
    {
        try
        {
            var page = (await read(Persisted!)).ToArray();
            _failedErasurePageReads = 0;
            return page;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Giving up would leave the content of an erased subject until the next activation, so the check only slows down.
            _failedErasurePageReads++;
            if (_failedErasurePageReads == MaxFailedErasureAttempts)
            {
                _logger.FailedCheckingErasure(exception.GetType().Name);
            }

            ContinueErasureCheckAfter(_options.ReprobeInterval);
            return null;
        }
    }

    async Task<bool> TryStripWhenErased(ProjectionFuture future, InlineFutureExaminations examinations)
    {
        var sequenceNumber = future.Event.Context.SequenceNumber;
        try
        {
            var examination = await examinations.Run(() => CreateExaminer().ExamineSubject(future.Id));
            if (examination?.Outcome == InlineFutureOutcome.Erased &&
                await Persisted!.StripAndPark(MetricsKey.ProjectionId, future.Id, ParkReason.SubjectErased, _clock.GetUtcNow()) > 0)
            {
                _logger.StrippedErasedFuture(future.Id, sequenceNumber);
            }

            return true;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _logger.FailedExaminingFuture(future.Id, sequenceNumber, exception.GetType().Name);
            return false;
        }
    }

    bool HasNoErasureAttemptsLeft(ProjectionFutureId futureId)
    {
        _failedErasureLookups = _failedErasureFuture == futureId ? _failedErasureLookups + 1 : 1;
        _failedErasureFuture = futureId;
        if (_failedErasureLookups < MaxFailedErasureAttempts)
        {
            return false;
        }

        _failedErasureFuture = null;
        return true;
    }

    void StopErasureCheck()
    {
        _erasureCheck?.Dispose();
        _erasureCheck = null;
    }
}
