// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_reports_again;

/// <summary>
/// The first report was applied, but the job did not get the answer and reports again. The round is over, so the repeat changes nothing.
/// </summary>
public class and_the_first_report_was_applied : given.an_observer_with_subscription
{
    static readonly JobId _job = JobId.New();
    static readonly Key _partition = "held-after-the-report";
    EventSequenceNumber _nextAfterFirst;
    int _writesAfterFirst;

    async Task Because()
    {
        await _observer.CaughtUp(_job, 5UL, 7UL);
        _nextAfterFirst = _stateStorage.State.NextEventSequenceNumber;

        // Held by work that started after the report, so only a repeat applied as a round of its own could release it.
        _stateStorage.State.CatchingUpPartitions.Add(_partition);
        _writesAfterFirst = _storageStats.Writes;
        await _observer.CaughtUp(_job, 5UL, 7UL);
    }

    [Fact] void should_have_moved_past_the_last_event_read() => _nextAfterFirst.ShouldEqual((EventSequenceNumber)8UL);
    [Fact] void should_not_write_state_for_the_repeat() => _storageStats.Writes.ShouldEqual(_writesAfterFirst);
    [Fact] void should_not_release_what_started_after_the_report() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_keep_the_position() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_nextAfterFirst);
}
