// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_its_job_can_not_be_read : given.an_observer_with_an_unfinished_replay
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_conclude_only_when_the_job_can_be_read_again(bool jobIsMissing)
    {
        var job = _storedJobs[_replayJob];
        if (jobIsMissing) _storedJobs.Remove(_replayJob);
        else _jobsCannotBeRead = true;
        _writes.Clear();

        var failure = await FailToReportEndOfReplay();

        (failure is null).ShouldEqual(jobIsMissing);
        _writes.Exists(_ => _.Next == _afterReplay).ShouldBeFalse();
        var state = await _observer.GetState();
        state.NextEventSequenceNumber.ShouldNotEqual(_afterReplay);
        state.RunningState.ShouldEqual(ObserverRunningState.Replaying);

        _storedJobs[_replayJob] = job;
        _jobsCannotBeRead = false;
        await EndReplayAndContinue();

        _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual(_afterReplay);
        _continued.Count.ShouldEqual(2);
    }
}
