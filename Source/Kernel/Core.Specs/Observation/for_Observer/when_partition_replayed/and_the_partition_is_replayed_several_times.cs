// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_partition_is_replayed_several_times : given.a_reducer_partition_whose_replay_can_report_again
{
    async Task Because()
    {
        await Report(await StartLaterReplay(replacesReadModel: false));
        await Report(await StartLaterReplay(replacesReadModel: false));
    }

    [Fact] void should_record_only_the_last_start() => ReplayStartMarks.ShouldEqual(1);
    [Fact] void should_keep_what_made_the_partition_fail() => Failure.Attempts.Any(_ => _.Messages.SequenceEqual([Observer.LostCatchUpReason])).ShouldBeTrue();
    [Fact] void should_keep_the_partition_quarantined() => Failure.IsQuarantined.ShouldBeTrue();
}
