// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_only_a_replay_of_the_whole_observer_recovers_it : given.a_partition_only_a_replay_recovers
{
    [Theory]
    [InlineData(ObserverType.Projection, Observer.LostCatchUpReason)]
    [InlineData(ObserverType.Projection, Observer.InterruptedReplayReason)]
    [InlineData(ObserverType.Reducer, Observer.LostCatchUpReason)]
    [InlineData(ObserverType.Reducer, Observer.InterruptedReplayReason)]
    public async Task should_release_the_replay_but_keep_the_partition_quarantined(ObserverType type, string failure)
    {
        GivenObserver(type, failure);

        await CompleteReplay();

        _failedPartitionsStorage.State.TryGet(_partition, out var failed).ShouldBeTrue();
        failed!.IsQuarantined.ShouldBeTrue();
        _stateStorage.State.FailedPartitionCount.ShouldEqual(new FailedPartitionCount(1));
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        CheckDidNotStartCatchupJob();
        _logs.Warnings.Count(_ => _.Contains("Replay the whole observer", StringComparison.Ordinal)).ShouldEqual(1);
    }
}
