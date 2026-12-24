// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_the_events_can_not_be_read : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        await RestoreStoredHold(_grantPosition, _partition);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(GetSequenceNumberError.StorageError);
    }

    Task Because() => RouteAndSettle();

    [Fact] void should_keep_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();
}
