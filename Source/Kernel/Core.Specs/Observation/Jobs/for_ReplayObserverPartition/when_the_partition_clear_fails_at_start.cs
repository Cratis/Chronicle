// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

public class when_the_partition_clear_fails_at_start : given.a_partition_replay_job
{
    readonly InvalidOperationException _failure = new("injected");
    Exception _error;

    void Establish()
    {
        _stateStorage.State.Request = _request;
        _replayStateServiceClient.BeginReplayPartitionFor(Arg.Any<ObserverDetails>(), _request.Key).Returns(Task.FromException(_failure));
    }

    async Task Because()
    {
        _error = await Catch.Exception(_job.StartPreparedStepsForTesting);
        await _job.CompletionNotification;
    }

    [Fact] void should_not_admit_the_prepared_steps() => _error.ShouldEqual(_failure);
    [Fact] async Task should_release_the_partition_without_claiming_progress() => await _observer.Received(1).ReleaseRefusedPartitionReplay(_request.Key, _request.HeldBackFrom);
    [Fact] void should_only_release_the_partition() => _observer.ReceivedCalls().Select(call => call.GetMethodInfo().Name).ShouldContainOnly(nameof(IObserver.ReleaseRefusedPartitionReplay));
}
