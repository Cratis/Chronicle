// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_repairing_an_ownerless_replay_with_more_earlier_attempts_than_are_kept : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();
    IEnumerable<JobState> _storedJobs = [];

    protected override IEnumerable<JobState> StoredJobs => _storedJobs;

    protected override void BeforeActivation()
    {
        var failures = new FailedPartitions();
        for (var attempt = 0; attempt < 51; attempt++)
        {
            failures.RegisterAttempt(_partition, 30UL, ["earlier"], string.Empty);
        }

        _failedPartitionsStorage.State = failures;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_release_the_hold_at_once_and_count_the_failure_once(bool jobIsStored)
    {
        if (jobIsStored)
        {
            // The recorded position is past the earlier failure, which starts a new retry budget.
            _storedJobs = [DispatchedReplayJob(_jobId)];
            GivenRecordedState(_jobId, 47UL);
        }
        else
        {
            // What clearing a quarantine leaves behind.
            Failed.Single().AttemptsBeforeBudgetReset = 51;
        }

        await RouteAndRepair();
        var heldAfterTheRepair = _stateStorage.State.ReplayingPartitions.Contains(_partition);
        await _observer.RunWatchdogAsync();

        Failed.Single().Attempts.Count(_ => !_.Messages.Contains("earlier")).ShouldEqual(1);
        heldAfterTheRepair.ShouldBeFalse();
    }
}
