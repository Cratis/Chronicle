// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_it_is_a_projection : given.a_new_client_observer
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));

    Task Because() => Subscribe(ObserverType.Projection);

    [Fact] void should_not_report_initial_positioning() => FirstPositions.ShouldBeEmpty();
    [Fact] void should_not_count_initial_positioning() => _measurements.SumOf(Counter).ShouldEqual(0);
}
