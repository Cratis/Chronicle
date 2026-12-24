// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ObserverOwnershipEpochRule;

public class when_a_partition_replay_job_appears_after_its_start_returned_unknown : for_Observer.given.an_observer_with_subscription_for_specific_event_type
{
    static readonly Key _partition = "A";
    readonly ObserverOwnershipEpochRule _rule = new();
    readonly JobId _lateJobId = JobId.New();
    ReplayObserverPartitionRequest? _lateRequest;
    ReplayObserverPartitionRequest? _newerRequest;
    bool _mayResumeWithNoClaim;
    bool _mayResumeWithNewerClaim;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 44UL, NextEventSequenceNumber = 45UL };
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                var request = call.Arg<ReplayObserverPartitionRequest>();
                if (_lateRequest is null)
                {
                    _lateRequest = request;
                    return Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown));
                }

                _newerRequest = request;
                return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
            });
    }

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        var request = _lateRequest!;
        var context = new ObserverJobAdmissionContext(new(JobKey.NotSet, _lateJobId, JobType.NotSet, request), request, _storage);
        _mayResumeWithNoClaim = await _rule.MayRun(context, CancellationToken.None);

        await _observer.ReplayPartition(_partition);
        _mayResumeWithNewerClaim = await _rule.MayRun(context, CancellationToken.None);
    }

    [Fact] void should_refuse_resume_after_the_claim_was_released() => _mayResumeWithNoClaim.ShouldBeFalse();
    [Fact] void should_refuse_resume_after_a_new_replay_claimed_the_partition() => _mayResumeWithNewerClaim.ShouldBeFalse();
    [Fact] void should_have_started_a_replacement_replay_with_a_new_epoch() => (_newerRequest!.OwnershipEpoch!.Value > _lateRequest!.OwnershipEpoch!.Value).ShouldBeTrue();
}
