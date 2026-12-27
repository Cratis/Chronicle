// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// The observer did not hold the partition when the step reported it, and then kept the later deferral that arrived first.
/// </summary>
public class and_another_report_defers_the_partition_from_a_later_event_first : given.a_deferred_partition
{
    void Establish()
    {
        _observerRecordsReports = false;
        _observer
            .When(_ => _.PartitionDeferred(Arg.Any<Key>(), Arg.Any<PartitionDeferral>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>()))
            .Do(_ => _storedFailedPartitions.Defer("module", _deferral with { ResumeFrom = 3UL }));
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_fail_the_step() => _result.Match(result => result.TryGetError(out var error) && !error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_not_checkpoint_the_deferred_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
