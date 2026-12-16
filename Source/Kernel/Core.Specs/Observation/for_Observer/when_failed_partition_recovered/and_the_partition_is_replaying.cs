// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_the_partition_is_replaying : given.all_dependencies
{
    FailedPartitionId _episodeId;
    EventSequenceNumber _recoveredThrough;

    void Establish()
    {
        _episodeId = _failedPartitionsStorage.State.Partitions.Single().Id;
        _recoveredThrough = _lastHandledEventSequenceNumber.Next();
        _stateStorage.State.ReplayingPartitions.Add(_partition);
        EventSequenceHasNextEvent(_recoveredThrough);
    }

    async Task Because() => await _observer.FailedPartitionRecovered(_partition, _recoveredThrough, _recoveredThrough, _episodeId);

    [Fact] void should_keep_the_failure_episode() => _failedPartitionsStorage.State.Partitions.Select(_ => _.Id).ShouldContain(_episodeId);
    [Fact] void should_not_start_catch_up() => CheckDidNotStartCatchupJob();
    [Fact] void should_schedule_another_retry() => _silo.ReminderRegistry.Mock.Verify(_ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(_episodeId), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Once);
}
