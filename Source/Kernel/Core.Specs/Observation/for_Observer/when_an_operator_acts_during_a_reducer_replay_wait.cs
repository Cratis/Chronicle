// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_an_operator_acts_during_a_reducer_replay_wait : given.a_reducer_with_a_missing_replay_job
{
    protected override void BeforeActivation()
    {
        GivenAnEarlierFailureAt(30UL);
        _failedPartitionsStorage.State.Quarantine(_partition);
    }

    [Fact]
    public async Task should_not_start_recovery_on_clear_quarantine_with_retry_or_on_manual_retry()
    {
        await RouteAndRepair();
        _jobsManager.ClearReceivedCalls();

        var cleared = await _observer.ClearPartitionQuarantine(_partition, retry: true);
        cleared.Outcome.ShouldEqual(ClearPartitionQuarantineOutcome.Cleared);
        await _observer.TryStartRecoverJobForFailedPartition(_partition);

        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<RetryFailedPartitionRequest>().ShouldBeEmpty();
        IsHeld.ShouldBeTrue();
    }

    [Fact]
    public async Task should_queue_a_partition_replay_until_after_the_wait()
    {
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await RouteAndRepair();
        await _observer.ReplayPartition(_partition);
        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<ReplayObserverPartitionRequest>().ShouldBeEmpty();

        await AdvanceAndCheck(_wait);

        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<ReplayObserverPartitionRequest>().Single().Key.ShouldEqual(_partition);
    }

    [Fact]
    public async Task should_still_refuse_the_old_job_after_starting_a_replay_of_the_observer()
    {
        var job = JobId.New();
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(job));
        await RouteAndRepair();

        (await _observer.Replay()).ShouldEqual(job);
        (await LateJobMayRun()).ShouldBeFalse();
    }
}
