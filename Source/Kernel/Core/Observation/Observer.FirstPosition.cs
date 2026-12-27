// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    static readonly TimeSpan _initialPositionTailReadLimit = TimeSpan.FromSeconds(1);

    FirstObserverPosition? _pendingFirstPosition;

    async Task CaptureInitialPosition<TObserverSubscriber>(bool storageWasReset, ObserverType type)
        where TObserverSubscriber : IObserverSubscriber
    {
        if (!storageWasReset || type is not (ObserverType.Reactor or ObserverType.Reducer)) return;
        if (GetOwner<TObserverSubscriber>() != ObserverOwner.Client) return;

        Task<EventSequenceNumber>? tailRead = null;
        try
        {
            tailRead = _eventSequence.GetTailSequenceNumber();
            var tail = await tailRead.WaitAsync(_initialPositionTailReadLimit, _clock);
            RememberInitialPosition(type, tail);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            if (tailRead is not null && exception is TimeoutException)
            {
                // Only observe a late failure; a late value must never become a first position.
                _ = tailRead.ContinueWith(static task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            try
            {
                logger.InitialPositionTailReadSkipped(_observerId, _initialPositionTailReadLimit, exception);
            }
            catch (Exception loggingException) when (ObservationOnlyFailures.CanBeContained(loggingException))
            {
                // The diagnostic, including its log, must not change the subscription outcome.
            }
        }
    }

    void RememberInitialPosition(ObserverType type, EventSequenceNumber tail)
    {
        if (!tail.IsActualValue) return;
        if (!_continuationLifetime.IsCurrent || _removed) return;
        _pendingFirstPosition = new(type, State.NextEventSequenceNumber, tail);
    }

    void PublishSavedInitialPosition(FirstObserverPosition? captured, bool savedCapturedPosition)
    {
        if (captured is null || !ReferenceEquals(captured, _pendingFirstPosition)) return;
        _pendingFirstPosition = null;
        if (!savedCapturedPosition) return;

        try
        {
            logger.ObserverFirstPositioned(_observerId, captured.Type, captured.Position.Value, captured.Tail.Value);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // A logging failure cannot change the outcome of a confirmed save.
        }

        try
        {
            _metrics?.FirstPositioned();
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // A failing metric listener cannot change the outcome either.
        }
    }

    sealed record FirstObserverPosition(ObserverType Type, EventSequenceNumber Position, EventSequenceNumber Tail);
}
