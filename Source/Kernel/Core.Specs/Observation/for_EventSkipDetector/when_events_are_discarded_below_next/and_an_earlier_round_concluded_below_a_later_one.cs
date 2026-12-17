// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_events_are_discarded_below_next;

/// <summary>
/// Two rounds that read disjoint intervals never read the gap between them, so it is not covered.
/// </summary>
public class and_an_earlier_round_concluded_below_a_later_one : given.a_detector
{
    void Because()
    {
        _detector.Advanced(_p, 94UL, 96UL);
        _detector.RoundConcluded(100UL, 110UL);
        _detector.RoundConcluded(80UL, 90UL);
        Discard(_q, 111UL, 95);
    }

    [Fact] void should_report_the_passed_event() => _reports.ShouldContainOnly(new Report(_q, 95UL, 1, SuspectedSkipReason.PassedByPartitionJob));
}
