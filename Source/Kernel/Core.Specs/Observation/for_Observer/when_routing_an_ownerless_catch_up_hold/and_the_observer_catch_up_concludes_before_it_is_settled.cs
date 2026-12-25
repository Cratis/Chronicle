// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// The observer-wide catch-up starts from the shared cursor, past what the held partition still waits for, so its
/// conclusion must not release the hold.
/// </summary>
public class and_the_observer_catch_up_concludes_before_it_is_settled : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        await RestoreStoredHold(_grantPosition, _partition);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(GetSequenceNumberError.StorageError);
        await RouteAndSettle();
    }

    Task Because() => _observer.CaughtUp(JobId.New(), 150UL);

    [Fact] void should_keep_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
}
