// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_recording_a_deferral_fails : given.a_deferred_partition
{
    void Establish() => _observer.PartitionDeferred((Key)"module", _deferral).Returns(Task.FromException(new InvalidOperationException("The store is unavailable")));

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_fail_the_step() => _result.Match(result => result.TryGetError(out _), _ => true).ShouldBeTrue();
    [Fact] void should_not_deliver_past_the_deferred_event() => DeliveriesAsText().ShouldEqual("module:1");
    [Fact] void should_not_checkpoint_the_deferred_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
