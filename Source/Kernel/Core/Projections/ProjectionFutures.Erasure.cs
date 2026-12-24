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
    const int MaxFailedErasureLookupsInRow = 3;

    static readonly TimeSpan _erasureCheckInterval = TimeSpan.FromSeconds(1);

    IGrainTimer? _erasureCheck;
    int _erasureCheckPosition;
    int _failedErasureLookupsInRow;

    void StartErasureCheck()
    {
        if (_parkedCount == 0)
        {
            return;
        }

        // One batch at a time, so an activation with many parked futures still answers its callers in between.
        _erasureCheck = this.RegisterGrainTimer(
            StripErasedBatch,
            new GrainTimerCreationOptions
            {
                DueTime = TimeSpan.Zero,
                Period = _erasureCheckInterval,
                Interleave = false,
                KeepAlive = true
            });
    }

    async Task StripErasedBatch()
    {
        using var scope = _logger.BeginParkingScope(MetricsKey);
        try
        {
            var page = (await Persisted!.GetParked(MetricsKey.ProjectionId, _erasureCheckPosition, _options.ReadmitBatchSize)).ToArray();
            foreach (var parked in page.Where(parked => !parked.Future.IsReference && parked.Reason != ParkReason.SubjectErased))
            {
                await StripWhenErased(parked.Future);
                if (_failedErasureLookupsInRow == MaxFailedErasureLookupsInRow)
                {
                    StopErasureCheck();
                    return;
                }
            }

            _erasureCheckPosition += page.Length;
            if (page.Length < _options.ReadmitBatchSize)
            {
                StopErasureCheck();
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // The next activation or re-admission checks again.
            _logger.FailedCheckingErasure(exception.GetType().Name);
            StopErasureCheck();
        }
    }

    async Task StripWhenErased(ProjectionFuture future)
    {
        var sequenceNumber = future.Event.Context.SequenceNumber;
        try
        {
            var examination = await CreateExaminer().ExamineSubject(future.Id);
            _failedErasureLookupsInRow = 0;
            if (examination?.Outcome == InlineFutureOutcome.Erased &&
                await Persisted!.StripAndPark(MetricsKey.ProjectionId, future.Id, ParkReason.SubjectErased, _clock.GetUtcNow()) > 0)
            {
                _logger.StrippedErasedFuture(future.Id, sequenceNumber);
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // One future that cannot be checked must not keep the content of the others.
            _failedErasureLookupsInRow++;
            _logger.FailedExaminingFuture(future.Id, sequenceNumber, exception.GetType().Name);
        }
    }

    void StopErasureCheck()
    {
        _erasureCheck?.Dispose();
        _erasureCheck = null;
    }
}
