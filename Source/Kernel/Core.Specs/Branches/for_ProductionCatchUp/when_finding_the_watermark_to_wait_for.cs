// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Branches.for_ProductionCatchUp;

public class when_finding_the_watermark_to_wait_for : given.a_rehearsal_observer
{
    [Fact] void should_wait_for_the_highest_watermark_of_the_rehearsal_s_events() =>
        ProductionCatchUp.WatermarkToWaitFor(_key, [EventAt(3UL, Watermark(7UL)), EventAt(4UL, Mirror(8UL)), EventAt(5UL, Watermark(8UL))]).ShouldEqual(new EventSequenceNumber(8UL));

    [Fact] void should_not_wait_for_production_s_events() =>
        ProductionCatchUp.WatermarkToWaitFor(_key, [EventAt(4UL, Mirror(8UL))]).ShouldBeNull();

    [Fact] void should_not_wait_outside_a_rehearsal() =>
        ProductionCatchUp.WatermarkToWaitFor(new ObserverKey("orders", "store", "tenant-a", EventSequenceId.Log), [EventAt(3UL, Watermark(7UL))]).ShouldBeNull();
}
