// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_routing_when_quarantine_is_requested : an_observer_with_subscription_for_specific_event_type
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    static readonly Key _partition = "recovered-partition";
    static readonly EventSequenceNumber _recovered = 45UL;

    readonly TaskCompletionSource _routingEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<EventSequenceNumber> _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.AddFailedPartition(_partition, _recovered);
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(new Observers { QuarantineOnFailedPartitionCount = 1 });
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(_recovered.Next(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition.ToString())
            .Returns(GetSequenceNumberError.StorageError);
        _eventSequence.GetTailSequenceNumber().Returns(_ =>
        {
            _routingEntered.TrySetResult();
            return _tail.Task;
        });
    }

    protected async Task RequestQuarantineWhileRouting(Func<Task>? requestNextTransition = null)
    {
        var routing = _observer.TransitionTo<Routing>();
        Task? nextTransition = null;
        try
        {
            await _routingEntered.Task.WaitAsync(_timeout, TimeProvider.System);
            await _observer.FailedPartitionRecovered(_partition, _recovered).WaitAsync(_timeout, TimeProvider.System);
            nextTransition = requestNextTransition?.Invoke();
        }
        finally
        {
            _tail.SetResult(_recovered);
        }

        await routing.WaitAsync(_timeout, TimeProvider.System);
        if (nextTransition is not null)
        {
            await nextTransition.WaitAsync(_timeout, TimeProvider.System);
        }
    }

    protected async Task ShouldStayQuarantined()
    {
        (await _observer.IsObserverQuarantined()).ShouldBeTrue();
        _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);
    }
}
