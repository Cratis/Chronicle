// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_the_replay_replaced_the_read_model : given.a_partition_only_a_replay_recovers
{
    void Establish() => _job.ReadModelReplaced = true;

    [Theory]
    [InlineData(Observer.LostCatchUpReason)]
    [InlineData(Observer.InterruptedReplayReason)]
    public async Task should_recover_a_reducer_and_catch_up_what_was_held_back(string failure)
    {
        GivenObserver(ObserverType.Reducer, failure);

        await CompleteReplay();

        PartitionIsFailed.ShouldBeFalse();
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        CheckStartedCatchupJob(_lastHandledEventSequenceNumber);
        _logs.Warnings.ShouldNotContain(_ => _.Contains("Replay the whole observer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task should_keep_a_reducer_failed_when_a_delivery_was_not_acknowledged()
    {
        GivenObserver(ObserverType.Reducer, Observer.LostCatchUpReason);
        _job.AllReadEventsAcknowledged = false;

        await CompleteReplay();

        PartitionIsFailed.ShouldBeTrue();
    }

    [Fact]
    public async Task should_keep_a_projection_failed()
    {
        GivenObserver(ObserverType.Projection, Observer.LostCatchUpReason);

        await CompleteReplay();

        PartitionIsFailed.ShouldBeTrue();
    }
}
