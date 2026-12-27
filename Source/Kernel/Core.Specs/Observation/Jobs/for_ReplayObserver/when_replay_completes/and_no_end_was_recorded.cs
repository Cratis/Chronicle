// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// A job prepared by an earlier version has no stored end.
/// </summary>
public class and_no_end_was_recorded : given.a_two_partition_reactor_replay
{
    void Establish() => _stateStorage.State.ReplaysThrough = null;

    Task Because() => CompleteReplay(7UL);

    [Fact] void should_report_progress_through_the_highest_handled_event() => ReportedPositions.ShouldEqual([new EventSequenceNumber(7)]);
}
