// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_replaying_a_partition_from_a_held_back_event : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly Key _partition = "A";
    protected static readonly EventSequenceNumber _heldBack = 45UL;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 44UL, NextEventSequenceNumber = _heldBack };
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(_heldBack, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)"A").Returns(_heldBack);
    }

    protected void ReplayJobStartFails(StartJobError error, Action<ReplayObserverPartitionRequest>? onStart = null) =>
        _jobsManager
            .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                onStart?.Invoke(call.Arg<ReplayObserverPartitionRequest>());
                return Task.FromResult(Result<JobId, StartJobError>.Failed(error));
            });
}
