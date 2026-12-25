// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_the_report_of_another_partition_fails : given.a_failed_write_for_another_partition
{
    // Failed through the returned task, as a grain call does.
    void Establish() => _observer.PartitionFailed(default!, default!, default!, default!, default).ReturnsForAnyArgs(Task.FromException(_failure));

    async Task Because() => _result = await Deliver(ObservationOrigin.Live, 10UL);

    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_store_its_own_write() => _stored.ShouldContain((_partition, 10UL));
    [Fact] void should_log_the_failed_report() => _logger.Errors.ShouldContain(_failure);
}
