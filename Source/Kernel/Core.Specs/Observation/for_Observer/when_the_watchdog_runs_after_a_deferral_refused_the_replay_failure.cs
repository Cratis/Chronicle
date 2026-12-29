// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_the_watchdog_runs_after_a_deferral_refused_the_replay_failure : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();
    IEnumerable<JobState> _storedJobs = [];

    protected override IEnumerable<JobState> StoredJobs => _storedJobs;

    protected override void BeforeActivation()
    {
        GivenAnEarlierFailureAt(30UL);
        var now = DateTimeOffset.UtcNow;
        Failed.Single().Deferral = new(Guid.NewGuid(), PartitionDeferralReason.RetryBackoff, now, now.AddHours(1), 30UL);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_record_the_failure_once_and_release_the_hold(bool jobIsStored)
    {
        if (jobIsStored)
        {
            _storedJobs = [DispatchedReplayJob(_jobId)];
            GivenRecordedState(_jobId, 47UL);
        }

        await RouteAndRepair();
        await _observer.RunWatchdogAsync();
        _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
        Failed.Single().Attempts.Count().ShouldEqual(1);

        Failed.Single().Deferral = null;
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();

        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        Failed.Single().Attempts.Count().ShouldEqual(2);
    }
}
