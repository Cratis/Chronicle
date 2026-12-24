// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_already_recorded_as_failed_after_a_lost_catch_up : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(EventSequenceNumber.Unavailable, new(_jobId.Value), Observer.LostCatchUpReason);

    Task Because() => RouteAndRepair();

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_schedule_a_retry() => _silo.ReminderRegistry.Mock.Verify(
        registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(Failed.Single().Id), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()),
        Times.Never);
}
