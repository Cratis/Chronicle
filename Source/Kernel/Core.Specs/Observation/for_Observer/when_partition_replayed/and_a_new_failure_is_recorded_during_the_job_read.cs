// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_new_failure_is_recorded_during_the_job_read : given.a_failure_without_a_position
{
    static readonly EventSequenceNumber _secondFailurePosition = 12UL;

    void Establish() => _jobStorage.Read<JobStateWithLastHandledEvent>(_job.Id).Returns(async _ =>
    {
        await _observer.PartitionFailed(_partition, _secondFailurePosition, [], string.Empty);
        return Catch<JobStateWithLastHandledEvent, JobError>.Success(_job);
    });

    Task Because() => CompleteReplay();

    [Fact]
    void should_keep_the_new_failure()
    {
        _failedPartitionsStorage.State.TryGet(_partition, out var failure).ShouldBeTrue();
        failure!.LastAttempt.SequenceNumber.ShouldEqual(_secondFailurePosition);
    }
    [Fact] void should_release_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
