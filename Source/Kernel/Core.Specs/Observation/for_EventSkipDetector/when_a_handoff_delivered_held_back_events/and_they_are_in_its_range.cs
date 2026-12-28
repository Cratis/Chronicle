// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_EventSkipDetector.when_a_handoff_delivered_held_back_events;

public class and_they_are_in_its_range : given.a_detector
{
    void Because()
    {
        HoldBack(_q, 11, 12);
        _detector.HandedOver(_q, 11UL, 12UL);
        _detector.Evaluate(13UL);
    }

    [Fact] void should_not_report_them() => _reports.ShouldBeEmpty();
}
