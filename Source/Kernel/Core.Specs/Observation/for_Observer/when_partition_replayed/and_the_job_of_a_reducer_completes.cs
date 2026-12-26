// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_the_job_of_a_reducer_completes : given.an_observer_and_a_partition_replay_job
{
    void Establish()
    {
        Type = ObserverType.Reducer;
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer };
        _failedPartitionsStorage.State.RegisterAttempt(_partition, EventSequenceNumber.Unavailable, [Observer.LostCatchUpReason], string.Empty);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task should_only_recover_the_partition_when_the_step_replaced_the_read_model(bool replaced, bool failed)
    {
        var job = await StartReplay(wildcard: false);

        await CompleteStep(job, readModelReplaced: replaced);

        PartitionIsHeld.ShouldBeFalse();
        PartitionIsFailed.ShouldEqual(failed);
    }
}
