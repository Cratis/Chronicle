// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_generation_initialization_refuses_the_waiting_replay : given.an_unsubscribed_projection
{
    async Task Establish()
    {
        await _observer.RequestReplay();
        _eventStoreStorage.GenerationInitialization.GetReceipts().Returns(Task.FromResult<IReadOnlyList<GenerationInitializationReceipt>>(
        [
            new(new("orders"), GenerationInitializationStep.FloorVerified, "store", "evidence", new(Guid.NewGuid()), 1, DateTimeOffset.UnixEpoch),
            new(new("orders"), GenerationInitializationStep.LegacyWorkReconciled, "store", "evidence", new(Guid.NewGuid()), 1, DateTimeOffset.UnixEpoch)
        ]));
    }

    Task Because() => Subscribe();

    [Fact] void should_keep_the_replay_waiting() => ObserverJobScope.HasRequestedReplayWaiting(_stateStorage.State).ShouldBeTrue();
    [Fact] void should_not_start_a_job() => StartedReplays.ShouldEqual(0);
}
