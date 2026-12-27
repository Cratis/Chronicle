// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_without_a_job_of_a_reducer_that_can_be_rebuilt : given.a_reducer_with_a_missing_replay_job
{
    bool _lateJobMayRunBeforeRepair;
    bool _heldAfterRepair;
    bool _failedBeforeTheWaitEnded;
    bool _lateJobMayRun;
    DateTimeOffset? _storedEnd;
    RetryFailedPartitionRequest _retry;

    async Task Because()
    {
        _lateJobMayRunBeforeRepair = await LateJobMayRun();
        await RouteAndRepair();
        _heldAfterRepair = IsHeld;
        _lateJobMayRun = await LateJobMayRun();
        _storedEnd = _stateStorage.State.PartitionClaims?.SingleOrDefault()?.WaitsUntil;
        await AdvanceAndCheck(_wait - TimeSpan.FromSeconds(1));
        _failedBeforeTheWaitEnded = Failed.Any();
        await AdvanceAndCheck(TimeSpan.FromSeconds(1));
        await _observer.TryStartRecoverJobForFailedPartition(_partition);
        _retry = _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
    }

    [Fact] void should_keep_the_partition_held() => _heldAfterRepair.ShouldBeTrue();
    [Fact] void should_refuse_the_late_job_that_could_run_before() => (_lateJobMayRunBeforeRepair && !_lateJobMayRun).ShouldBeTrue();
    [Fact] void should_store_the_end_of_the_wait() => _storedEnd.ShouldEqual(_clock.GetUtcNow());
    [Fact] void should_not_fail_before_the_wait_ends() => _failedBeforeTheWaitEnded.ShouldBeFalse();
    [Fact] void should_retry_from_the_first_event() => _retry.FromSequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_retry_as_part_of_a_replay() => _retry.ReplayEpoch.ShouldNotBeNull();
    [Fact] void should_release_the_hold_after_the_wait() => IsHeld.ShouldBeFalse();
}
