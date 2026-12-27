// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

public class and_a_slice_is_deferred_with_unconfirmed_progress : given.a_client_without_page_delivery
{
    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 3 };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_confirm_before_persisting_a_deferral(bool flushFails)
    {
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), 2UL);
        _answer = (_, call) => call == 1
            ? ObserverSubscriberResult.Ok(1UL)
            : new(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = deferral };
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 3 };
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(1), EventOfSize(2), EventOfSize(3));
        var confirmations = 0;
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(_ =>
        {
            confirmations++;
            return flushFails && confirmations == 2
                ? Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(new ObserverFlushFailed())
                : Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] });
        });
        var confirmationsAtReport = 0;
        _observer.When(_ => _.PartitionDeferred((Key)"module", deferral)).Do(_ => confirmationsAtReport = confirmations);

        await _jobStep.InvokePerformStep(_performState);

        confirmationsAtReport.ShouldEqual(flushFails ? 0 : 2);
    }
}
