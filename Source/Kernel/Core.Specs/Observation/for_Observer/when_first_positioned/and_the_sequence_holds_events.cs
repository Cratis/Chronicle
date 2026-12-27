// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_the_sequence_holds_events : given.a_new_client_observer
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));

    [Theory]
    [InlineData(ObserverType.Reactor)]
    [InlineData(ObserverType.Reducer)]
    async Task should_record_the_start_after_it_is_saved(ObserverType type)
    {
        var countedBeforeSave = -1;
        var loggedBeforeSave = -1;
        _snapshots.BeforeWrite = () =>
        {
            countedBeforeSave = _measurements.SumOf(Counter);
            loggedBeforeSave = FirstPositions.Count();
            _snapshots.BeforeWrite = () => Task.CompletedTask;
            return Task.CompletedTask;
        };

        await Subscribe(type);

        countedBeforeSave.ShouldEqual(0);
        loggedBeforeSave.ShouldEqual(0);
        _measurements.SumOf(Counter).ShouldEqual(1);
        _measurements.For(Counter).Single().Tags.Keys.Order().SequenceEqual(["EventSequenceId", "EventStore", "Namespace", "ObserverId"]).ShouldBeTrue();
        var first = FirstPositions.Single();
        first["ObserverId"].ShouldEqual(_observerId);
        first["ObserverType"].ShouldEqual(type);
        first["StartPosition"].ShouldEqual(EventSequenceNumber.First.Value);
        first["Tail"].ShouldEqual(100UL);
    }
}
