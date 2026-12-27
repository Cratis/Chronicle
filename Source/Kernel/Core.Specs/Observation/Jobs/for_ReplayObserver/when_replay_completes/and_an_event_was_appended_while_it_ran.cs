// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_an_event_was_appended_while_it_ran : given.a_two_partition_reactor_replay
{
    Task Because() => CompleteReplay(7UL);

    [Fact] void should_not_report_progress_beyond_the_starting_tail() =>
        ReportedPositions.Where(position => position.IsActualValue && position.Value > 5UL).ShouldBeEmpty();
}
