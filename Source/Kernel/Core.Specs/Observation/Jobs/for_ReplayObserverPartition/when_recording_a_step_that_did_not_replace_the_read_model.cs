// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

public class when_recording_a_step_that_did_not_replace_the_read_model : given.a_partition_replay_job
{
    bool _replacedAfterTheFirstResult;

    void Establish() => _stateStorage.State.Request = _request;

    async Task Because()
    {
        await Record(replaced: true);
        _replacedAfterTheFirstResult = _stateStorage.State.ReadModelReplaced;
        await Record(replaced: false);
    }

    Task Record(bool replaced) => _job.RecordStepForTesting(
        JobStepId.New(),
        JobStepResult.Succeeded(new HandleEventsForPartitionResult(42UL) { ReadModelReplaced = replaced }));

    [Fact] void should_keep_the_proof_of_the_first_result() => _replacedAfterTheFirstResult.ShouldBeTrue();
    [Fact] void should_not_keep_it_after_the_later_result() => _stateStorage.State.ReadModelReplaced.ShouldBeFalse();
}
