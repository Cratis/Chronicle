// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_after_losing_an_unstamped_replay_start_answer_with_an_older_finished_job : given.an_observer_with_an_ownerless_partition_replay
{
    ReplayObserverPartitionRequest _request;

    protected override IEnumerable<JobState> StoredJobs
    {
        get
        {
            var older = DispatchedReplayJob(JobId.New());
            older.Request = ReplayRequest() with { OwnershipEpoch = null };
            return [older];
        }
    }

    protected override void BeforeActivation()
    {
        // An observer that could not restore its claims starts replays without an epoch.
        var unreadable = Substitute.For<IEnumerable<PartitionClaim>>();
        unreadable.GetEnumerator().Returns(_ => throw new InvalidOperationException());
        _stateStorage.State = _stateStorage.State with { ReplayingPartitions = new HashSet<Key>(), PartitionClaims = unreadable };

        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                _request = call.Arg<ReplayObserverPartitionRequest>();
                return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
            });
    }

    async Task Because()
    {
        await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));
        await RouteAndRepair();
    }

    [Fact] void should_have_started_the_replay_without_an_epoch() => _request.OwnershipEpoch.ShouldBeNull();
    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
    [Fact] void should_not_start_a_catch_up() => CheckDidNotStartCatchupJob();
}
