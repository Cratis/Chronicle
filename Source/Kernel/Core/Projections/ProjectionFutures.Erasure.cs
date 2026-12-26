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

    IGrainTimer? _erasureCheck;
    TimeSpan _erasureCheckPeriod;
    bool _erasurePassFoundContent;
    ProjectionFutureId? _lastSweptFuture;
    int _failedErasurePageReads;

    static bool HoldsContent(ParkedProjectionFuture parked) => !parked.Future.IsReference && parked.Reason != ParkReason.SubjectErased;

    void StartErasureCheck()
    {
        if (_parkedCount == 0)
        {
            return;
        }

        if (_erasureCheck is null)
        {
            RegisterErasureCheck(TimeSpan.Zero, _erasureCheckInterval);
        }
        else
        {
            // A newly parked id may sort before the current cursor. Make sure we start over.
            _erasurePassFoundContent = true;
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
                KeepAlive = false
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
        if (await ReadParkedForErasure() is not { } page)
        {
            return;
        }

        var started = _clock.GetTimestamp();
        foreach (var parked in page)
        {
            if (HoldsContent(parked))
            {
                if (_clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(5))
                {
                    return;
                }

                _erasurePassFoundContent = true;
                await TryStripWhenErased(parked.Future);
            }

            _lastSweptFuture = parked.Future.Id;
        }

        if (page.Length < _options.ReadmitBatchSize)
        {
            _lastSweptFuture = null;
            if (!_erasurePassFoundContent)
            {
                StopErasureCheck();
                return;
            }

            _erasurePassFoundContent = false;
            ContinueErasureCheckAfter(_options.ReprobeInterval);
        }
    }

    async Task<ParkedProjectionFuture[]?> ReadParkedForErasure()
    {
        try
        {
            var page = (await Persisted!.GetParkedAfter(MetricsKey.ProjectionId, _lastSweptFuture, _options.ReadmitBatchSize)).ToArray();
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

    async Task TryStripWhenErased(ProjectionFuture future)
    {
        var sequenceNumber = future.Event.Context.SequenceNumber;
        try
        {
            var examination = await CreateExaminer().ExamineSubject(future.Id);
            if (examination?.Outcome == InlineFutureOutcome.Erased &&
                await Persisted!.StripAndPark(MetricsKey.ProjectionId, future.Id, ParkReason.SubjectErased, _clock.GetUtcNow()) > 0)
            {
                _logger.StrippedErasedFuture(future.Id, sequenceNumber);
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            _logger.FailedExaminingFuture(future.Id, sequenceNumber, exception.GetType().Name);
        }
    }

    void StopErasureCheck()
    {
        _erasureCheck?.Dispose();
        _erasureCheck = null;
    }
}
