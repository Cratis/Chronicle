// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_everything_while_a_partition_is_held : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _sink.GetLastHandledPosition(_partition).Returns(Task.FromResult(LastHandledPosition.Unknown));

    async Task Because()
    {
        await RouteAndRepair();
        await _observer.Replay();
        await _observer.Replayed(50UL);
    }

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
