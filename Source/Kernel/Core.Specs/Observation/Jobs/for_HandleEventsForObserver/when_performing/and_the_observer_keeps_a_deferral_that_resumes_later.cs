// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// An observer on a silo with an earlier version turns the report away and keeps the deferral it has, so the step stops in front of the event.
/// </summary>
public class and_the_observer_keeps_a_deferral_that_resumes_later : given.a_deferred_partition
{
    void Establish()
    {
        _deferredPartitions.Add("module");
        _storedFailedPartitions.Defer("module", _deferral with { ResumeFrom = 3UL });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_fail_the_step() => _result.Match(result => result.TryGetError(out var error) && !error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_not_deliver_past_the_deferred_event() => DeliveriesAsText().ShouldEqual("module:1");
    [Fact] void should_not_checkpoint_the_deferred_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
