// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_a_handoff_delivered_held_back_events;

public class and_one_is_below_its_range : given.a_detector
{
    void Because()
    {
        HoldBack(_q, 9, 11);
        _detector.HandedOver(_q, 11UL, 12UL);
        _detector.Evaluate(13UL);
    }

    [Fact] void should_report_once() => _reports.Count.ShouldEqual(1);
    [Fact] void should_report_the_event_below_it() => _reports[0].First.ShouldEqual((EventSequenceNumber)9UL);
    [Fact] void should_report_the_number_of_events() => _reports[0].Count.ShouldEqual(1);
}
