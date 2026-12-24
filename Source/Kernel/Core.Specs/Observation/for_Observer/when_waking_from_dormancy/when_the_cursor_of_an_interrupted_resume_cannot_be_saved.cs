// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// An observer that went on with a cursor storage does not have could skip the missed events after a restart, so the activation fails
/// and the next one starts from what storage has.
/// </summary>
public class when_the_cursor_of_an_interrupted_resume_cannot_be_saved : given.a_dormant_client_observer_whose_resume_is_interrupted
{
    readonly InvalidOperationException _failure = new("Storage is unavailable");
    Exception? _error;

    protected override void WhenInterrupted() => _faultable.FailNextWrite(_failure);

    async Task Because() => _error = await Catch.Exception(Wake);

    [Fact] void should_fail_the_activation() => _error.ShouldEqual(_failure);
    [Fact] void should_not_start_a_job() => Jobs.ShouldEqual(0);
    [Fact] void should_not_have_a_cursor_beyond_the_missed_events_in_storage() => _faultable.Persisted!.NextEventSequenceNumber.Value.ShouldEqual(1UL);
}
