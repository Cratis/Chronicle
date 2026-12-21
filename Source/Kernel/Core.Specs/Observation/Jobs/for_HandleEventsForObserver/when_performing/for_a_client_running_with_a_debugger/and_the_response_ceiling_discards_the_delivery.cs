// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// A paused handler that outlived the response ceiling has waited as long as a call can run, so the partition is parked
/// instead of retried into another wait.
/// </summary>
public class and_the_response_ceiling_discards_the_delivery : given.a_sweep_delivering_to_a_debugged_client
{
    void Establish() =>
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, new AbandonedDeliveryDiscarded().Message));

    async Task Because()
    {
        await PrepareStep();
        await _jobStep.InvokePerformStep(_performState);
    }

    [Fact]
    void should_park_the_partition() =>
        _observer.Received(1).PartitionFailed(
            (Key)PartitionMarker,
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            FailureKind.Handling,
            Arg.Any<FailedPartitionId?>(),
            Arg.Any<Guid?>(),
            WebhookDeliveryFailurePolicy.ParkPartition);
}
