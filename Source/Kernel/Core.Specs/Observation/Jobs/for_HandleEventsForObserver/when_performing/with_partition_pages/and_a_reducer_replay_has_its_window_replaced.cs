// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_a_reducer_replay_has_its_window_replaced : given.a_reducer_page_job_step
{
    Catch<JobStepResult> _result;

    protected override void BeforeAnsweringTheLastPage() => _reducerWindows = [Guid.NewGuid()];

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_keep_the_position_of_the_last_confirmed_page() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_fail_the_step_instead_of_skipping_the_lost_writes() => _result.Match(result => result.TryGetError(out _), _ => true).ShouldBeTrue();
}
