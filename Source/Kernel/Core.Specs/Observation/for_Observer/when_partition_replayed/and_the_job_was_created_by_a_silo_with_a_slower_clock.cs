// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_job_was_created_by_a_silo_with_a_slower_clock : given.a_reducer_partition_whose_replay_can_report_again
{
    async Task Because() => await Report(await StartLaterReplay(replacesReadModel: true, TimeSpan.FromSeconds(-30)));

    [Fact] void should_recover_the_partition() => PartitionIsFailed.ShouldBeFalse();
}
