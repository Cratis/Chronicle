// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionsManager.given;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

/// <summary>
/// The first teardown fails and the retry is refused, so the replay was never ended on every silo: neither the
/// cancellation nor the refusal may release the observer.
/// </summary>
public class and_the_retry_is_refused : given.a_replay_observer_job
{
    bool _refused;

    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        var identifier = _request.ObserverKey.ObserverId.Value;
        _eventStoreStorage.Projections.Has(identifier).Returns(_ => _refused);
        _eventStoreStorage.Projections.Get(identifier).Returns(
            a_projections_manager_grain.CreateDefinition(identifier, "read-model") with { Scope = ProjectionScope.Global });
        _replayServiceClient.AbandonReplayFor(Arg.Any<ObserverDetails>()).Returns(_ =>
        {
            _refused = true;
            return Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.Unknown));
        });
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_abandon_again() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_release_the_observer_as_refused() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_not_release_the_observer_as_cancelled() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_fail_the_removal() => _stateStorage.State.Status.ShouldEqual(JobStatus.Removing);
}
