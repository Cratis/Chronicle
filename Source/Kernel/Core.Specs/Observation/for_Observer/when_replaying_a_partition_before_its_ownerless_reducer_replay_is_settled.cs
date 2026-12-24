// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_replaying_a_partition_before_its_ownerless_reducer_replay_is_settled : given.an_observer_with_an_ownerless_partition_replay
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_the_replay_once_when_the_hold_is_removed(bool sharesItsReadModel)
    {
        if (sharesItsReadModel)
        {
            _eventStoreStorage.Reducers.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>(
                [new ReducerDefinition("another-reducer", EventSequenceId.Log, [], _readModel, true, [])]));
        }

        await _observer.ReplayPartition(_partition);
        await RouteAndRepair();

        await _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(
            Arg.Is<ReplayObserverPartitionRequest>(_ => _.Key == _partition));
    }
}
