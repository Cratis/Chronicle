// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_reducer_can_not_be_replayed_in_its_place : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    public enum Cause
    {
        OlderSilo = 0,
        SharedReadModel = 1,
        UnreadableClaims = 2,
        NotReplayable = 3
    }

    [Theory]
    [InlineData(Cause.OlderSilo)]
    [InlineData(Cause.SharedReadModel)]
    [InlineData(Cause.UnreadableClaims)]
    [InlineData(Cause.NotReplayable)]
    public async Task should_catch_up_from_the_waiting_event_and_warn(Cause cause)
    {
        Given(cause);
        await LoseTheCatchUpAndRestart();
        await SettleAgain();

        Replays.ShouldBeEmpty();
        PartitionsCaughtUpFromTheWaitingEvent.ShouldContain(_waitingPartition);
        DoubleCountWarnings.ShouldNotBeEmpty();
    }

    void Given(Cause cause)
    {
        switch (cause)
        {
            case Cause.OlderSilo:
                _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
                break;
            case Cause.SharedReadModel:
                _eventStoreStorage.Reducers.GetAll().Returns(_ => Task.FromResult<IEnumerable<ReducerDefinition>>([_reducer, _reducer with { Identifier = "another-reducer" }]));
                break;
            case Cause.UnreadableClaims:
                // A claim without a partition can not be restored.
                _stateStorage.State = Stored with { PartitionClaims = [new(null!, ClaimHolderKind.PartitionCatchUp, null, new(700UL), 30UL, [])], OwnershipRevision = new(700UL) };
                break;
            case Cause.NotReplayable:
                _definitionStorage.State = _definitionStorage.State with { IsReplayable = false };
                break;
        }
    }
}
