// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_replay_cannot_persist_its_proof : given.an_observer_and_a_partition_replay_job
{
    async Task Because() => await CompleteStep(await StartReplay(wildcard: false, failProofWrite: true));

    [Fact] void should_keep_the_failure() => PartitionIsFailed.ShouldBeTrue();
    [Fact] void should_release_the_partition() => PartitionIsHeld.ShouldBeFalse();
}
