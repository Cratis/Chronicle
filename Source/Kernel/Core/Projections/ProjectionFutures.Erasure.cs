// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Removes parked content whose subject was erased after it was parked.
/// </content>
public partial class ProjectionFutures
{
    const int MaxFailedErasureAttempts = 3;

    static readonly TimeSpan _erasureCheckInterval = TimeSpan.FromSeconds(1);

    IGrainTimer? _erasureCheck;
    TimeSpan _erasureCheckPeriod;
    int _erasureCheckPosition;
    ProjectionFutureId? _failedErasureFuture;
    int _failedErasureLookups;
    int _failedErasurePageReads;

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
            StripErasedBatch,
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

    async Task StripErasedBatch()
    {
        using var scope = _logger.BeginParkingScope(MetricsKey);
        if (await ReadErasurePage() is not { } page)
        {
            return;
        }

        var examinations = new InlineFutureExaminations(_clock);
        foreach (var parked in page)
        {
            var holdsContent = !parked.Future.IsReference && parked.Reason != ParkReason.SubjectErased;
            if (holdsContent && !examinations.CanContinue)
            {
                ContinueErasureCheckAfter(_erasureCheckInterval);
                return;
            }

            if (holdsContent && !await TryStripWhenErased(parked.Future, examinations))
            {
                // One future that cannot be checked must not keep the content of the others.
                if (HasNoErasureAttemptsLeft(parked.Future.Id))
                {
                    _erasureCheckPosition++;
                }

                ContinueErasureCheckAfter(_options.ReprobeInterval);
                return;
            }

            _erasureCheckPosition++;
        }

        if (page.Length < _options.ReadmitBatchSize)
        {
            StopErasureCheck();
            return;
        }

        ContinueErasureCheckAfter(_erasureCheckInterval);
    }

    async Task<ParkedProjectionFuture[]?> ReadErasurePage()
    {
        try
        {
            var expectedCount = _parkedCount;
            var page = (await Persisted!.GetParked(MetricsKey.ProjectionId, _erasureCheckPosition, _options.ReadmitBatchSize)).ToArray();

            // Counted after the read, so a future that left unnoticed before it cannot have moved another one out of the page.
            await RefreshParkedCount();
            _failedErasurePageReads = 0;
            if (_parkedCount != expectedCount)
            {
                ContinueErasureCheckAfter(_erasureCheckInterval);
                return null;
            }

            return page;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _failedErasurePageReads++;
            if (_failedErasurePageReads < MaxFailedErasureAttempts)
            {
                ContinueErasureCheckAfter(_options.ReprobeInterval);
                return null;
            }

            // The next activation or re-admission checks again.
            _logger.FailedCheckingErasure(exception.GetType().Name);
            StopErasureCheck();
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
