// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// An observer whose first catch-up has handled the events 0 and 1, while event 2 is waiting behind them. The write of its
/// handover can be held, so that another catch-up is asked for before the handover has finished.
/// </summary>
public class an_observer_with_a_concluding_catch_up : an_observer_behind_with_recorded_catch_up_jobs
{
    protected static readonly EventSequenceNumber _lastHandledByFirstJob = 1UL;
    protected static readonly EventSequenceNumber _waitingEvent = 2UL;
    protected readonly controlled_observer_state_storage _writes = new();
    protected readonly TaskCompletionSource _heldWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _writing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected bool _firstJobRegistered;

    public an_observer_with_a_concluding_catch_up() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _writes : null!;

    void Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns(_waitingEvent);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => call.Arg<EventSequenceNumber>() <= _waitingEvent ? call.Arg<EventSequenceNumber>() : EventSequenceNumber.Unavailable);

        _turns.Complete(CatchUp());
        _firstJobRegistered = RegisterWithItsClaim(0);
    }

    protected Task ConcludeFirstJob() =>
        _turns.Call(() => _observer.CaughtUp(_started[0].Job, _lastHandledByFirstJob, _lastHandledByFirstJob));

    /// <summary>
    /// Concludes the first job up to where its handover writes the state, which waits until the held write is released.
    /// </summary>
    /// <returns>The task representing the handover.</returns>
    protected Task ConcludeFirstJobUntilItWrites()
    {
        _writes.BeforeWrite = () =>
        {
            _writes.BeforeWrite = () => Task.CompletedTask;
            _writing.SetResult();
            return _heldWrite.Task;
        };
        var handover = ConcludeFirstJob();
        _turns.Complete(_writing.Task);
        return handover;
    }

    /// <summary>
    /// Registers the latest started job and, when it is accepted, reports the waiting event as handled by it.
    /// </summary>
    /// <returns>Whether the registration was accepted.</returns>
    protected bool RegisterAndConcludeLatestJob()
    {
        var latest = _started.Count - 1;
        if (!RegisterWithItsClaim(latest)) return false;
        _turns.Complete(_turns.Call(() => _observer.CaughtUp(_started[latest].Job, _waitingEvent, _waitingEvent)));
        return true;
    }

    protected EventSequenceNumber StartOf(int index) => _started[index].Request.FromEventSequenceNumber;
}
