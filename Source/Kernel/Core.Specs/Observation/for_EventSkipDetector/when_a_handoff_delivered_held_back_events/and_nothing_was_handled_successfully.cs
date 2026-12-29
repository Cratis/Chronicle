// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_a_handoff_delivered_held_back_events;

public class and_nothing_was_handled_successfully : given.a_detector
{
    void Because()
    {
        HoldBack(_q, 11, 12);
        _detector.HandedOver(_q, 11UL, EventSequenceNumber.Unavailable);
        _detector.Evaluate(13UL);
    }

    [Fact] void should_report_once() => _reports.Count.ShouldEqual(1);
    [Fact] void should_report_the_first_event() => _reports[0].First.ShouldEqual((EventSequenceNumber)11UL);
    [Fact] void should_report_the_number_of_events() => _reports[0].Count.ShouldEqual(2);
}
