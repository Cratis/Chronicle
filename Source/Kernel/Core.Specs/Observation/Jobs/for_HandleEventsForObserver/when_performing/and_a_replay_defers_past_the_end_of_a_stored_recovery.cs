// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// The stored recovery covers events 4 to 5. The observer keeps that start for a report without a job, and moves it
/// for a report from the replay that covers the partition. Moved to 10 with the end still at 5, it would read nothing.
/// </summary>
public class and_a_replay_defers_past_the_end_of_a_stored_recovery : given.a_deferred_partition
{
    FailedPartition _recovery;

    void Establish()
    {
        _observerRecordsReports = false;
        _deferral = _deferral with { ResumeFrom = 10UL };
        _recovery = _storedFailedPartitions.Defer("module", _deferral with { ResumeFrom = 4UL });
        _recovery.RetryStart = new(4UL, Guid.NewGuid());
        _recovery.ReplayUpTo = 5UL;
        _performState.ReplayJobId = JobId.New();
        _eventCursor.Current.Returns([CreateEvent(10UL, "module")]);
        _observer
            .When(_ => _.PartitionDeferred(Arg.Any<Key>(), Arg.Any<PartitionDeferral>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>(), Arg.Any<PartitionFailureContext>()))
            .Do(call =>
            {
                var deferral = call.ArgAt<PartitionDeferral>(1);
                _recovery.Deferral = deferral;
                _recovery.RetryStart = new(deferral.ResumeFrom, Guid.NewGuid());
            });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_offer_the_event_to_the_subscriber() => DeliveriesAsText().ShouldEqual("module:10");
    [Fact] void should_report_the_deferral() => _observer.Received(1).PartitionDeferred((Key)"module", Arg.Any<PartitionDeferral>());
    [Fact] void should_leave_the_start_of_the_recovery() => _recovery.EffectiveRetryStart.ShouldEqual((EventSequenceNumber)4UL);
}
