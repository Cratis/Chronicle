// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up;

/// <summary>
/// The key enumeration of a catch-up must agree with the types its steps filter by, which are the subscription's.
/// </summary>
public class and_the_definition_differs_from_the_subscription : given.an_observer_with_subscription
{
    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [new("stale-type", EventTypeGeneration.First)] };
        _jobsManager
            .GetJobs(Arg.Any<JobQuery>())
            .Returns(Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty));
    }

    async Task Because() => await _observer.CatchUp();

    [Fact] void should_scope_the_request_to_the_subscription_types() => _jobsManager.Received(1)
        .Start<ICatchUpObserver, CatchUpObserverRequest>(
            Arg.Is<CatchUpObserverRequest>(_ => _.ReaderScope != null && !_.ReaderScope.IsWildcard && _.ReaderScope.EventTypes.SequenceEqual(subscription.EventTypes) && _.EventTypes.SequenceEqual(subscription.EventTypes)));
}
