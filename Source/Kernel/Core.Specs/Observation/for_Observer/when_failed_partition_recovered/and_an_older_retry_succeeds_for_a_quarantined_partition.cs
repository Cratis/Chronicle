// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_an_older_retry_succeeds_for_a_quarantined_partition : for_Observer.given.a_quarantined_partition
{
    int _attemptsBefore;

    void Establish() => _attemptsBefore = FailedPartition.AttemptsInCurrentBudget;

    async Task Because() => await _observer.FailedPartitionRecovered(Partition, LastFailedSequenceNumber, LastFailedSequenceNumber, retryStart: 42UL, recoveryToken: Guid.NewGuid());

    [Fact] void should_keep_the_quarantine() => _failedPartitionsStorage.State.Partitions.Single().IsQuarantined.ShouldBeTrue();
    [Fact] void should_keep_the_attempt_count() => _failedPartitionsStorage.State.Partitions.Single().AttemptsInCurrentBudget.ShouldEqual(_attemptsBefore);
    [Fact] void should_not_schedule_a_retry() => _silo.ReminderRegistry.Mock.Verify(_ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(FailedPartition.Id), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Never);
}
