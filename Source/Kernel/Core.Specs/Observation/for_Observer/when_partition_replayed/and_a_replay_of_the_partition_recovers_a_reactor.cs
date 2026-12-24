// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_a_replay_of_the_partition_recovers_a_reactor : given.a_partition_only_a_replay_recovers
{
    [Theory]
    [InlineData(Observer.LostCatchUpReason)]
    [InlineData(Observer.InterruptedReplayReason)]
    public async Task should_resolve_the_failure_and_catch_up_what_was_held_back(string failure)
    {
        GivenObserver(ObserverType.Reactor, failure);

        await CompleteReplay();

        PartitionIsFailed.ShouldBeFalse();
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        CheckStartedCatchupJob(_lastHandledEventSequenceNumber);
    }
}
