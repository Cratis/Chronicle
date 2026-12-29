// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_an_unidentified_job_finishes_before_a_restart : given.an_observer_ending_a_replay
{
    Exception? _routingFailure;

    async Task Because()
    {
        _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new IOException("Routing was not stored"));
        _routingFailure = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL));
    }

    [Fact] void should_have_interrupted_routing() => _routingFailure.ShouldBeOfExactType<IOException>();
    [Fact] void should_not_leave_a_replaying_record_for_the_next_activation() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Initializing);
}
