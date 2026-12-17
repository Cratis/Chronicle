// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_events_are_discarded_below_next;

public class and_a_round_with_an_unknown_start_concluded : given.a_detector
{
    void Because()
    {
        _detector.Advanced(_p, 102UL, 104UL);
        _detector.RoundConcluded(null, 110UL);
        Discard(_q, 111UL, 102);
    }

    [Fact] void should_report_the_passed_event() => _reports.ShouldContainOnly(new Report(_q, 102UL, 1, SuspectedSkipReason.PassedByPartitionJob));
}
