// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reactors.for_ReactorDispatcher.when_rejecting;

public class a_page : given.a_reactor_dispatcher
{
    void Because() => _dispatcher.Reject(PageWith(("first", [1]), ("second", [2])), DeliveryRejection.Stale, Publish);

    [Fact] void should_publish_one_result_for_the_delivery() => _published.Select(_ => _.DeliveryId).ShouldEqual([42UL]);
    [Fact] void should_defer_each_partition_without_advancing_it() => _published.Single().Partitions
        .Select(_ => (_.Partition, _.State, _.RetryAfterMilliseconds, _.LastSuccessfulObservation))
        .ShouldEqual([("first", ObservationState.Deferred, 0UL, EventSequenceNumber.Unavailable.Value), ("second", ObservationState.Deferred, 0UL, EventSequenceNumber.Unavailable.Value)]);
    [Fact] void should_not_activate_the_reactor() => _artifactActivator.DidNotReceive().Activate(Arg.Any<IServiceProvider>(), Arg.Any<Type>());
}
