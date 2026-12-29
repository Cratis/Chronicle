// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using Cratis.Chronicle.Reactors;
using Grpc.Core;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_delivering_concurrently;

public class and_the_client_stops_while_reporting_its_lost_session : given.a_reducer_with_gated_partitions
{
    readonly StartClock _clock = new();
    readonly ReactorDeliveryShutdown _shutdown;
    TimeSpan _waitLimit;

    public and_the_client_stops_while_reporting_its_lost_session()
    {
        // Stands still at the time the spec starts, so the deadline cannot pass however slowly the spec runs.
        _clock.Advance(TimeProvider.System.GetUtcNow() - DateTimeOffset.UnixEpoch);
        _shutdown = new(_clock, (_, limit) => _waitLimit = limit);
    }

    private protected override ReactorDeliveryShutdown? DeliveryShutdown => _shutdown;

    async Task Establish()
    {
        Deliver("order-1", 1, 0, deliverWithinMilliseconds: 1000);
        await Started("order-1");
        _eventStore.Connection.When(_ => _.ReportSessionLost(Arg.Any<ConnectionId>())).Do(_ => _shutdown.Dispose());
    }

    void Because() => _observations.OnError(new RpcException(new Status(StatusCode.FailedPrecondition, "ClientIsNotConnected")));

    [Fact] void should_wait_up_to_five_seconds_for_the_handler() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(5));
}
