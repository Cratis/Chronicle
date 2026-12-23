// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// What was delivered stays delivered; the rest is caught up from the first event that was not, after the activation.
/// </summary>
public class when_the_resume_is_interrupted_by_a_batch_that_needs_a_job : given.a_dormant_client_observer_whose_resume_is_interrupted
{
    int _jobsWhileActivating;
    EventSequenceNumber? _persistedCursor;

    async Task Because()
    {
        await Wake();
        _jobsWhileActivating = Jobs;
        _persistedCursor = _faultable.Persisted?.NextEventSequenceNumber;
        await FinishWake();
    }

    [Fact] void should_not_start_a_job_inside_the_activation() => _jobsWhileActivating.ShouldEqual(0);
    [Fact] void should_deliver_only_what_came_before_the_batch() => _delivered.SelectMany(_ => _.Events).Select(_ => _.Context.SequenceNumber.Value).ShouldContainOnly(0UL);
    [Fact] void should_have_the_first_missed_event_as_the_cursor_in_storage() => _persistedCursor!.Value.ShouldEqual(1UL);
    [Fact] void should_catch_up_once() => Jobs.ShouldEqual(1);
    [Fact] void should_catch_up_observer_wide() => CatchUpsStarted.ShouldEqual(1);
}
