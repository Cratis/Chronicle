// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_a_handoff_delivered_held_back_events;

public class and_a_later_event_is_held_back : given.a_detector
{
    void Because()
    {
        HoldBack(_q, 11);
        _detector.HandedOver(_q, 11UL, 12UL);
        HoldBack(_q, 14);
        _detector.Evaluate(15UL);
    }

    [Fact] void should_report_once() => _reports.Count.ShouldEqual(1);
    [Fact] void should_report_the_later_event() => _reports[0].First.ShouldEqual((EventSequenceNumber)14UL);
}
