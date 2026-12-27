// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Recommendations;
using Orleans.TestKit;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.given;

public class a_replay_candidate_recommendation : Specification
{
    protected static readonly ObserverKey _observerKey = new("some-observer", "some-event-store", "some-namespace", EventSequenceId.Log);
    protected IObserver _observer;
    protected ReplayCandidateRecommendation _recommendation;
    protected TestStorageStats _storageStats;
    protected Exception _error;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        _observer = Substitute.For<IObserver>();
        _observer.Replay().Returns(JobId.NotSet);
        _observer.IsSubscribed().Returns(true);
        ObserverIs(ObserverState.Empty with { RunningState = ObserverRunningState.Active });
        silo.AddProbe<IObserver>(_ => _observer);

        _recommendation = await silo.CreateGrainAsync<ReplayCandidateRecommendation>(
            RecommendationId.New(),
            new RecommendationKey(_observerKey.EventStore, _observerKey.Namespace));
        await _recommendation.Initialize("Some description", new ReplayCandidateRequest { ObserverId = _observerKey.ObserverId, ObserverKey = _observerKey });
        _storageStats = silo.StorageStats<ReplayCandidateRecommendation, RecommendationState>()!;
        _storageStats.ResetCounts();
    }

    protected void ObserverIs(ObserverState state) => _observer.GetState().Returns(state with { Identifier = _observerKey.ObserverId });
}
