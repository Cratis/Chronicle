// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_the_job_was_resumed : given.a_two_partition_reactor_replay
{
    async Task Because()
    {
        // Events through 9 are appended while the job is away; the resumed job still ends where it started.
        _tail = 9UL;
        await ResumeWithObserverReplaying();
        await CompleteReplay(9UL);
    }

    [Fact] void should_report_progress_through_the_end_it_started_with() => ReportedPositions.ShouldEqual([new EventSequenceNumber(5)]);
}
