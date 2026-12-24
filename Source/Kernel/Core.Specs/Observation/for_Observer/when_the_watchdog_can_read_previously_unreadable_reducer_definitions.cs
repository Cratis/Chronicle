// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_the_watchdog_can_read_previously_unreadable_reducer_definitions : given.an_observer_with_an_ownerless_partition_replay
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_record_a_failure_after_the_sink_position_and_release_the_hold(bool ownDefinitionWasUnreadable)
    {
        var reducer = new ReducerDefinition(_observerId.Value, EventSequenceId.Log, [], _readModel, true, []);
        var readable = false;
        if (ownDefinitionWasUnreadable)
        {
            _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(_ => readable
                ? Task.FromResult(reducer)
                : Task.FromException<ReducerDefinition>(new InvalidOperationException()));
        }
        else
        {
            _eventStoreStorage.Reducers.GetAll().Returns(_ => readable
                ? Task.FromResult<IEnumerable<ReducerDefinition>>([reducer])
                : Task.FromException<IEnumerable<ReducerDefinition>>(new InvalidOperationException()));
        }

        await RouteAndRepair();
        _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
        Failed.ShouldBeEmpty();
        _recommendationsManager.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == "Add").ShouldBeFalse();

        readable = true;
        await _observer.RunWatchdogAsync();

        Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    }
}
