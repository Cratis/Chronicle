// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_read_model_can_not_be_rebuilt : given.a_reducer_partition_with_a_wrong_read_model
{
    enum Reason
    {
        InactiveReducer = 0,
        BranchNamespace = 1,
        MixedReleases = 2,
        OtherReducer = 3,
        OtherProjection = 4,
        SinkWithoutReplace = 5,
        MissingEventType = 6
    }

    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
    }

    [Theory]
    [InlineData(Reason.InactiveReducer)]
    [InlineData(Reason.BranchNamespace)]
    [InlineData(Reason.MixedReleases)]
    [InlineData(Reason.OtherReducer)]
    [InlineData(Reason.OtherProjection)]
    [InlineData(Reason.SinkWithoutReplace)]
    [InlineData(Reason.MissingEventType)]
    async Task should_fold_onto_the_stored_read_model_and_warn_once(Reason reason)
    {
        Apply(reason);

        await Perform();

        StoredCount.ShouldBeGreaterThan(WrongCount);
        CountWarningsThatTheReadModelWasNotCorrected().ShouldEqual(1);
        await ReportedNoFailure();
        ReportedReadModelReplaced.ShouldBeFalse();
    }

    void Apply(Reason reason)
    {
        switch (reason)
        {
            case Reason.InactiveReducer:
                _reducer = _reducer with { IsActive = false };
                break;
            case Reason.BranchNamespace:
                _performState.ObserverKey = _performState.ObserverKey with { Namespace = BranchScope.ForRehearsal("event-store-namespace", "trial").ScopedNamespace };
                break;
            case Reason.MixedReleases:
                _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1), (new SemanticVersion(19, 1, 0), 1)], 0, 0));
                break;
            case Reason.OtherReducer:
                _otherReducers = [_reducer with { Identifier = "other" }];
                break;
            case Reason.OtherProjection:
                _projections = [ProjectionOfTheSameReadModel()];
                break;
            case Reason.SinkWithoutReplace:
                _sinkOfTheStep = Substitute.For<ISink>();
                break;
            case Reason.MissingEventType:
                _reducer = _reducer with { EventTypes = [.. _reducer.EventTypes, new EventTypeWithKeyExpression(new("another-event", EventTypeGeneration.First), "$eventSourceId")] };
                break;
        }
    }

    ProjectionDefinition ProjectionOfTheSameReadModel() => new(
        ProjectionOwner.Server,
        EventSequenceId.Log,
        "other",
        _reducer.ReadModel,
        true,
        true,
        new JsonObject(),
        new Dictionary<EventType, FromDefinition>(),
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        [],
        new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>());
}
