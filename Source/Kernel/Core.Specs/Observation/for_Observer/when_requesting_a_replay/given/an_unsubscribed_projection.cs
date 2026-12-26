// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.given;

public class an_unsubscribed_projection : for_Observer.given.an_observer
{
    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection, EventTypes = [EventType.Unknown] };
        await _definitionStorage.WriteStateAsync();
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _storageStats.ResetCounts();
    }

    protected int StartedReplays => _jobsManager.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == nameof(IJobsManager.Start) && call.GetArguments().OfType<ReplayObserverRequest>().Any());

    protected Task Subscribe() => _observer.Subscribe<NullObserverSubscriber>(_definitionStorage.State.Type, [EventType.Unknown], SiloAddress.Zero);
}
