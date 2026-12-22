// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class with_a_job_proving_the_grant : given.an_observer_with_a_stored_catch_up_hold
{
    Task Establish() => RestoreStoredHold(_grantPosition, _partition);

    Task Because() => _observer.TransitionTo<Routing>();

    [Fact] void should_start_catch_up_from_the_position_in_the_job_request() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ =>
                _.ObserverKey == _observerKey && _.Key == _partition && _.FromSequenceNumber == _jobPosition));
}
