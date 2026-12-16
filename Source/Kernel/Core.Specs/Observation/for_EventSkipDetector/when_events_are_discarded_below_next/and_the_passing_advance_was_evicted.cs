// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_events_are_discarded_below_next;

/// <summary>
/// A queued live event that a partition job's completion passed must still be reported when many later partition jobs have completed since.
/// </summary>
public class and_the_passing_advance_was_evicted : given.a_detector
{
    void Establish()
    {
        _detector.Advanced(_p, 102UL, 104UL);
        for (var i = 0; i < EventSkipDetector.MaxAdvances; i++)
        {
            _detector.Advanced($"r-{i}", (ulong)(104 + i), (ulong)(105 + i));
        }
    }

    void Because() => Discard(_q, 105UL + EventSkipDetector.MaxAdvances, 102);

    [Fact] void should_report_the_missed_event() => _reports.Single().First.ShouldEqual((EventSequenceNumber)102UL);
}
