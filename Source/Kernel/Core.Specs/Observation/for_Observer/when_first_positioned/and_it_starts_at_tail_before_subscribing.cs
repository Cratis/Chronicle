// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_it_starts_at_tail_before_subscribing : given.a_new_client_observer
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));

    async Task Because()
    {
        await _observer.StartAtTailWhenNew();
        await Subscribe();
    }

    [Fact] void should_record_only_the_saved_tail_position() => FirstPositions.Single()["StartPosition"].ShouldEqual(101UL);
    [Fact] void should_only_count_once() => _measurements.SumOf(Counter).ShouldEqual(1);
}
