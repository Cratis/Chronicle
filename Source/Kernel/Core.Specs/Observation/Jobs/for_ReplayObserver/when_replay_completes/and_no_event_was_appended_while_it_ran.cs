// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_no_event_was_appended_while_it_ran : given.a_two_partition_reactor_replay
{
    Task Because() => CompleteReplay(3UL);

    [Fact] void should_report_progress_through_the_starting_tail() => ReportedPositions.ShouldEqual([new EventSequenceNumber(5)]);
}
