// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

public class when_the_partition_clear_fails_at_start : given.a_partition_replay_job
{
    readonly InvalidOperationException _failure = new("injected");

    void Establish()
    {
        _stateStorage.State.Request = _request;
        _replayStateServiceClient.BeginReplayPartitionFor(Arg.Any<ObserverDetails>(), _request.Key).Returns(Task.FromException(_failure));
    }

    [Fact]
    public async Task should_not_admit_the_prepared_steps()
    {
        var error = await Catch.Exception(_job.StartPreparedStepsForTesting);

        error.ShouldEqual(_failure);
    }
}
