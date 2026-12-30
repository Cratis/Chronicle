// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_an_older_replay_reports_after_a_later_one_could_not_rebuild : given.a_reducer_partition_whose_replay_can_report_again
{
    async Task Because()
    {
        await Report(await StartLaterReplay(replacesReadModel: false));
        await Report(_job);
    }

    [Fact] void should_keep_the_partition_failed() => PartitionIsFailed.ShouldBeTrue();
}
