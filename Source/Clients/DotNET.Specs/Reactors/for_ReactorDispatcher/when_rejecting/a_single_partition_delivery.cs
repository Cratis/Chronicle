// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reactors.for_ReactorDispatcher.when_rejecting;

public class a_single_partition_delivery : given.a_reactor_dispatcher
{
    void Because() => _dispatcher.Reject(EventsWith(1), DeliveryRejection.QueueFull, Publish);

    [Fact] void should_publish_one_failure_for_the_delivery_partition() => _published
        .Select(_ => (_.DeliveryId, _.Partition, _.State, _.LastSuccessfulObservation))
        .ShouldEqual([(42UL, "partition", ObservationState.Failed, EventSequenceNumber.Unavailable.Value)]);
    [Fact] void should_include_a_reason() => string.IsNullOrWhiteSpace(_published.Single().ExceptionMessages.Single()).ShouldBeFalse();
    [Fact] void should_not_activate_the_reactor() => _artifactActivator.DidNotReceive().Activate(Arg.Any<IServiceProvider>(), Arg.Any<Type>());
}
