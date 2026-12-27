// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_a_partition_is_deferred : given.a_deferred_partition
{
    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_deferral() => _observer.Received(1).PartitionDeferred((Key)"module", _deferral);
    [Fact] void should_skip_its_later_events_and_deliver_the_other_partition() => DeliveriesAsText().ShouldEqual("module:1|feature:2");
    [Fact] void should_checkpoint_the_other_partition() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
}
