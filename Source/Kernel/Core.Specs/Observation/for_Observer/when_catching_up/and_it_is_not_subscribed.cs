// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up;

/// <summary>
/// A late catch-up trigger after the observer unsubscribed has no subscription types, and must keep the definition's filter rather than read every key.
/// </summary>
public class and_it_is_not_subscribed : given.an_observer
{
    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [new("defined-type", EventTypeGeneration.First)] };
        _jobsManager
            .GetJobs(Arg.Any<JobQuery>())
            .Returns(Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty));
    }

    async Task Because() => await _observer.CatchUp();

    [Fact] void should_keep_the_scope_of_the_definition() => _jobsManager.Received(1)
        .Start<ICatchUpObserver, CatchUpObserverRequest>(
            Arg.Is<CatchUpObserverRequest>(_ => _.ReaderScope != null && !_.ReaderScope.IsWildcard && _.ReaderScope.EventTypes.SequenceEqual(_definitionStorage.State.EventTypes)));
}
