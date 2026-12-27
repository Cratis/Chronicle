// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

public class and_two_client_versions_take_turns_during_a_replay : given.a_replaying_observer_with_client_subscription
{
    static readonly EventType _added = new("added-by-the-new-version", EventTypeGeneration.First);
    List<JobState> _jobs;

    async Task Establish()
    {
        _replayJob.Request = new ReplayObserverRequest(_observerKey, ObserverType.Reducer, [event_type]);
        _jobs = [_replayJob];
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult<IImmutableList<JobState>>(_jobs.ToImmutableList()));
        _jobsManager.When(_ => _.Stop(Arg.Any<JobId>()))
            .Do(call => _jobs.Single(job => job.Id == call.Arg<JobId>()).Status = JobStatus.Stopped);
        _jobsManager.When(_ => _.Delete(Arg.Any<JobId>()))
            .Do(call => _jobs.RemoveAll(job => job.Id == call.Arg<JobId>()));
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(call =>
        {
            var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = call.Arg<ReplayObserverRequest>() };
            _jobs.Add(job);
            return Task.FromResult(Result<JobId, StartJobError>.Success(job.Id));
        });
        _jobsManager.Resume(Arg.Any<JobId>()).Returns(true);
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await Connect([event_type, _added]);
        await DisconnectClient();
        await Connect([event_type]);
        await DisconnectClient();
        await Connect([event_type, _added]);
    }

    [Fact] void should_start_the_replay_again_only_once() => _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_keep_one_replay() => _jobs.Count.ShouldEqual(1);
    [Fact] void should_resume_the_replacement_for_its_own_version() => _jobsManager.Received(1).Resume(_jobs[0].Id);

    Task Connect(EventType[] eventTypes) =>
        _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reducer, eventTypes, SiloAddress.Zero, _connectedClient);
}
