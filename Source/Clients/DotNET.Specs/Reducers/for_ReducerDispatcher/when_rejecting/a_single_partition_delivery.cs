// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_rejecting;

public class a_single_partition_delivery : given.a_reducer_dispatcher
{
    void Because() => _dispatcher.Reject(_handler, OperationWith(1), DeliveryRejection.Stale, _published.Add);

    [Fact] void should_publish_one_failure_for_the_delivery_partition() => _published
        .Select(_ => (_.DeliveryId, _.Partition, _.State, _.LastSuccessfulObservation))
        .ShouldEqual([(42UL, "partition", ObservationState.Failed, EventSequenceNumber.Unavailable.Value)]);
}
