// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_retried_partition_defers_after_progress : given.a_performing_job_step
{
    readonly Guid _token = Guid.NewGuid();
    PartitionDeferral _deferral;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _performState.RecoveryToken = _token;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), first_event_sequence_number);
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverSubscriberResult(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = _deferral });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_report_which_retry_reached_the_deferral() => _observer.Received(1).PartitionDeferred(
        "some-partition",
        _deferral,
        null,
        null,
        Arg.Is<PartitionFailureContext>(context => context.RecoveryToken == _token));
}
