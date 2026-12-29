// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_saved_exclusions_cannot_be_read_after_a_restart : given.a_failing_partition_during_a_catch_up_walk
{
    JobId _jobId;
    CatchUpObserverRequest _request;
    JobId _claimAfterFailedRead;
    bool _storageFails;

    async Task Establish()
    {
        await _observer.CatchUp();
        await RetrySucceeds();
        (_jobId, _request) = _walks.Single();
        await _observer.RegisterCatchingUpPartitions(_jobId, _request.OwnershipEpoch, [], true, preparingSteps: true);
        Append(9UL, Partition);
        Append(11UL, "other");
        Append(12UL, "other");
        await Crash();
        _observer.SetSubscription(subscription);
        var job = new JobStateWithLastHandledEvent
        {
            Id = _jobId,
            Request = _request,
            Status = JobStatus.CompletedSuccessfully,
            Progress = new() { TotalSteps = 1, SuccessfulSteps = 1 },
            LastHandledEventSequenceNumber = 11UL,
            LastScannedEventSequenceNumber = 12UL,
            IncompletePartitions = [new((Key)Partition, EventSequenceNumber.Unavailable, _request.FromEventSequenceNumber)]
        };
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(_ => _storageFails
            ? Catch<JobStateWithLastHandledEvent, JobStorageError>.Failed(new TimeoutException("The job storage did not answer"))
            : Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(job));
    }

    async Task Because()
    {
        _storageFails = true;
        await Cratis.Specifications.Catch.Exception(() => _observer.CaughtUp(_jobId, 11UL, 12UL));
        _claimAfterFailedRead = PersistedObserverState.ObserverWideClaim?.Job ?? JobId.NotSet;

        _storageFails = false;
        await _observer.RecoverTerminalCatchUp();
    }

    [Fact] void should_keep_the_claim_until_the_exclusions_can_be_read() => _claimAfterFailedRead.ShouldEqual(_jobId);

    [Fact]
    void should_catch_up_the_partition_the_walk_left_out() =>
        _partitionCatchUps.Where(_ => _.Key == (Key)Partition).Select(_ => _.FromSequenceNumber)
            .ShouldEqual(new EventSequenceNumber[] { _request.FromEventSequenceNumber });

    [Fact] async Task should_continue_after_the_last_scanned_event() => (await _observer.GetState()).NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));
}
