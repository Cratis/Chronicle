// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_delivering_concurrently;

public class and_the_client_stops_with_a_delivery_queued : given.a_reducer_with_gated_partitions
{
    readonly StartClock _clock = new();
    readonly ReactorDeliveryShutdown _shutdown;
    TimeSpan _waitLimit;

    public and_the_client_stops_with_a_delivery_queued()
    {
        // Stands still at the time the spec starts, so the deadline cannot pass however slowly the spec runs.
        _clock.Advance(TimeProvider.System.GetUtcNow() - DateTimeOffset.UnixEpoch);
        _shutdown = new(_clock, (_, limit) => _waitLimit = limit);
    }

    private protected override ReactorDeliveryShutdown? DeliveryShutdown => _shutdown;

    async Task Because()
    {
        Deliver("order-1", 1, 0);
        await Started("order-1");
        Deliver("order-1", 2, 0, deliverWithinMilliseconds: 1000);
        _shutdown.Dispose();
    }

    [Fact] void should_stop_waiting_before_the_deadline_of_the_queued_delivery() => _waitLimit.ShouldBeLessThan(TimeSpan.FromSeconds(5));
}
