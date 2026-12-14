// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A report from a stale catch-up job changes nothing the newer catch-up owns, including its coverage of discarded ranges.
/// </summary>
public class and_a_catch_up_is_preparing_and_a_stale_job_reports_back : given.a_newer_catch_up_started_after_a_stale_one
{
    async Task Establish()
    {
        await StartNewerCatchUp();
        await ReportStaleCatchUp();
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_not_start_a_second_reader_for_the_discarded_range() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
