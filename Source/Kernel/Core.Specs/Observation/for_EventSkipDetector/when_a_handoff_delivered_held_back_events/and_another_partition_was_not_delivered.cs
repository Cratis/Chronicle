// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_a_handoff_delivered_held_back_events;

public class and_another_partition_was_not_delivered : given.a_detector
{
    void Because()
    {
        HoldBack(_q, 11);
        HoldBack(_p, 12);
        _detector.HandedOver(_q, 11UL, 13UL);
        _detector.Evaluate(14UL);
    }

    [Fact] void should_report_once() => _reports.Count.ShouldEqual(1);
    [Fact] void should_report_the_other_partition() => _reports[0].Partition.ShouldEqual(_p);
}
