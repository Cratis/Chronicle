// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_it_subscribes_again : given.a_new_client_observer
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));

    async Task Because()
    {
        await Subscribe();
        await Subscribe();
        await Crash();
        await Subscribe();
    }

    [Fact] void should_not_report_the_existing_observer_again() => FirstPositions.Count().ShouldEqual(1);
    [Fact] void should_not_count_the_existing_observer_again() => _measurements.SumOf(Counter).ShouldEqual(1);
}
