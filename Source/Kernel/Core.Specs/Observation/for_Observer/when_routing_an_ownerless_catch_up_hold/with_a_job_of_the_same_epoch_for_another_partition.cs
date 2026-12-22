// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class with_a_job_of_the_same_epoch_for_another_partition : given.an_observer_with_a_stored_catch_up_hold
{
    Task Establish() => RestoreStoredHold(_grantPosition, "other-partition");

    Task Because() => _observer.TransitionTo<Routing>();

    [Fact] void should_record_the_held_partition_as_failed() =>
        _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
}
