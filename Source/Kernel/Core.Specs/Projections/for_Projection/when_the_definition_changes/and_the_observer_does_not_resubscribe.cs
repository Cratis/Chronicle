// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Replaying;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage.Recommendations;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_observer_does_not_resubscribe : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly TestKitSilo _recommendationSilo = new();
    IStorage<RecommendationState> _recommendationState;
    RecommendationsManagerKey _managerKey;
    string _recommendationNamespaceKey;
    int _dispatchesBeforeExhaustion;
    ReplayCandidateRequest StoredRequest => (ReplayCandidateRequest)_recommendationState.State.Request;

    async Task Establish()
    {
        _managerKey = new(_eventStore, _namespace);
        var storage = Substitute.For<Storage.IStorage>();
        var rows = Substitute.For<IRecommendationStorage>();
        rows.GetAll().Returns([]);
        storage.GetEventStore(_eventStore).GetNamespace(_namespace).Recommendations.Returns(rows);
        var managerSilo = new TestKitSilo();
        managerSilo.AddService(storage);
        managerSilo.AddProbe<IReplayCandidateRecommendation>(identity =>
        {
            var parts = identity.ToString().Split('+', 2);
            var id = Guid.Parse(parts[0]);
            _recommendationNamespaceKey = parts[1];
            var probe = Substitute.For<IReplayCandidateRecommendation>();
            probe.Initialize(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>()).Returns(async call =>
            {
                var recommendation = await _recommendationSilo.CreateGrainAsync<ReplayCandidateRecommendation>(id, _recommendationNamespaceKey);
                await recommendation.Initialize(call.Arg<RecommendationDescription>(), call.Arg<ReplayCandidateRequest>());
            });
            return probe;
        });
        _recommendationState = _recommendationSilo.StorageManager.GetStorage<RecommendationState>(typeof(ReplayCandidateRecommendation).FullName!);
        var manager = await managerSilo.CreateGrainAsync<RecommendationsManager>(0, _managerKey);
        _recommendations.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>())
            .Returns(call => manager.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(call.Arg<RecommendationDescription>(), call.Arg<ReplayCandidateRequest>()));
    }

    async Task Because()
    {
        await ReachTheLastSubscriptionCheck();
        _dispatchesBeforeExhaustion = _recommendations.ReceivedCalls().Count();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_dispatch_a_recommendation_before_exhaustion() => _dispatchesBeforeExhaustion.ShouldEqual(0);

    [Fact]
    void should_route_to_the_recommendations_manager_in_the_projection_namespace() =>
        _managerIdentity.ShouldEqual(GrainIdKeyExtensions.CreateIntegerKey(0, _managerKey.ToString()).ToString());

    [Fact]
    void should_write_one_active_recommendation_in_the_projection_namespace()
    {
        _recommendationNamespaceKey.ShouldEqual(new RecommendationKey(_eventStore, _namespace).ToString());
        _recommendationSilo.StorageStats<ReplayCandidateRecommendation, RecommendationState>()!.Writes.ShouldEqual(1);
        _recommendationState.State.IsIgnored.ShouldBeFalse();
    }

    [Fact]
    void should_store_the_exact_projection_observer_and_event_sequence()
    {
        StoredRequest.ObserverId.ShouldEqual((ObserverId)_definition.Identifier);
        StoredRequest.ObserverKey.ShouldEqual(new ObserverKey(_definition.Identifier, _eventStore, _namespace, _definition.EventSequenceId));
    }

    [Fact]
    void should_store_the_definition_change_and_replay_reason()
    {
        StoredRequest.ChangeId.ShouldEqual(DefinitionChangeIdentity.For(_definition));
        StoredRequest.Reasons.Single().ShouldBeOfExactType<ProjectionDefinitionChangedReplayCandidateReason>();
    }

    [Fact] async Task should_not_replay_automatically() => await _observer.DidNotReceive().Replay();
}
